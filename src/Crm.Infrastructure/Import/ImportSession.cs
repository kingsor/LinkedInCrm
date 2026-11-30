using System.Security.Cryptography;
using System.Text;
using Crm.Domain;
using Crm.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Crm.Infrastructure.Import;

/// <summary>
/// Stato in memoria di un import: indici per URL, nome e azienda,
/// più l'insieme delle interazioni già presenti per evitare duplicati.
/// </summary>
internal sealed class ImportSession
{
    private readonly CrmDbContext _db;
    private readonly List<string> _warnings;
    private readonly Dictionary<string, Contact> _byKey = new();
    private readonly Dictionary<string, List<Contact>> _byName = new();
    private readonly Dictionary<string, Company> _companies = new();
    private readonly HashSet<(Guid ContactId, string ExternalId)> _interactionKeys = new();
    private readonly DateTimeOffset _now = DateTimeOffset.UtcNow;

    public string? OwnerKey { get; set; }
    public string? OwnerNameKey { get; set; }

    public int ContactsCreated { get; private set; }
    public int ContactsUpdated { get; private set; }
    public int CompaniesCreated { get; private set; }
    public int InteractionsCreated { get; private set; }
    public int InteractionsSkipped { get; private set; }
    public int JobChangesDetected { get; private set; }
    public int SkippedWithoutDate { get; private set; }

    private ImportSession(CrmDbContext db, List<string> warnings)
    {
        _db = db;
        _warnings = warnings;
    }

    public static async Task<ImportSession> LoadAsync(CrmDbContext db, List<string> warnings, CancellationToken ct)
    {
        var s = new ImportSession(db, warnings);

        foreach (var company in await db.Companies.ToListAsync(ct))
            s._companies[company.NormalizedName] = company;

        // Le aziende sono già tracciate: EF collega automaticamente contact.Company.
        foreach (var contact in await db.Contacts.ToListAsync(ct))
            s.Register(contact);

        var keys = await db.Interactions
            .Where(i => i.ExternalId != null)
            .Select(i => new { i.ContactId, i.ExternalId })
            .ToListAsync(ct);
        foreach (var k in keys) s._interactionKeys.Add((k.ContactId, k.ExternalId!));

        return s;
    }

    // ---------- Collegamenti ----------

    public void UpsertConnection(LinkedInConnection row)
    {
        var norm = LinkedInUrl.Normalize(row.Url);
        Contact? contact = null;
        if (norm is { } n) _byKey.TryGetValue(n.Key, out contact);

        if (contact is null)
            contact = CreateContact(row.FirstName, row.LastName, norm);
        else
            ContactsUpdated++;

        if (!string.IsNullOrWhiteSpace(row.FirstName)) contact.FirstName = row.FirstName;
        if (!string.IsNullOrWhiteSpace(row.LastName)) contact.LastName = row.LastName;
        if (norm is { } nn)
        {
            contact.LinkedInUrl = nn.Url;
            contact.LinkedInKey = nn.Key;
        }
        if (row.Email is not null) contact.Email = row.Email;
        if (row.Position is not null) contact.Position = row.Position;

        if (row.Company is not null)
        {
            var company = GetOrCreateCompany(row.Company);
            if (contact.CompanyId is { } previousId && previousId != company.Id)
            {
                var previousName = contact.Company?.Name ?? "?";
                AddInteraction(contact, InteractionKind.JobChange, MessageDirection.None, _now,
                    "Cambio azienda", $"{previousName} → {company.Name}", null,
                    Hash("job", contact.Id.ToString(), company.NormalizedName));
                JobChangesDetected++;
            }
            contact.Company = company;
            contact.CompanyId = company.Id;
        }

        contact.IsConnection = true;
        contact.ConnectedOn = row.ConnectedOn ?? contact.ConnectedOn;
        contact.UpdatedAt = _now;
    }

    // ---------- Messaggi ----------

    public void AddMessage(LinkedInMessage m)
    {
        if (m.Date is not { } date)
        {
            SkippedWithoutDate++;
            return;
        }

        var senderKey = LinkedInUrl.Normalize(m.SenderUrl)?.Key;
        var outbound = OwnerKey is not null && senderKey == OwnerKey;
        var subject = m.Subject ?? m.ConversationTitle;
        var externalId = Hash("msg", m.ConversationId, date.ToUnixTimeSeconds().ToString(),
            senderKey ?? m.FromName, m.Content);

        if (!outbound)
        {
            var contact = Resolve(m.SenderUrl, m.FromName, create: true);
            if (contact is not null)
                AddInteraction(contact, InteractionKind.Message, MessageDirection.Inbound, date,
                    subject, m.Content, m.ConversationId, externalId);
            return;
        }

        // Messaggio inviato da te: una interazione per ogni destinatario.
        if (m.RecipientUrls.Count > 0)
        {
            var singleName = m.RecipientUrls.Count == 1 ? m.ToNames : null;
            foreach (var url in m.RecipientUrls)
            {
                var contact = Resolve(url, singleName, create: true);
                if (contact is not null)
                    AddInteraction(contact, InteractionKind.Message, MessageDirection.Outbound, date,
                        subject, m.Content, m.ConversationId, externalId);
            }
        }
        else if (m.ToNames is not null)
        {
            foreach (var name in m.ToNames.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
            {
                var contact = Resolve(null, name, create: true);
                if (contact is not null)
                    AddInteraction(contact, InteractionKind.Message, MessageDirection.Outbound, date,
                        subject, m.Content, m.ConversationId, externalId);
            }
        }
    }

    // ---------- Inviti ----------

    public void AddInvitation(LinkedInInvitation inv)
    {
        if (inv.SentAt is not { } sentAt)
        {
            SkippedWithoutDate++;
            return;
        }

        var outbound = inv.Direction is not null
            ? string.Equals(inv.Direction, "OUTGOING", StringComparison.OrdinalIgnoreCase)
            : OwnerKey is not null && LinkedInUrl.Normalize(inv.InviterUrl)?.Key == OwnerKey;

        var (url, name) = outbound ? (inv.InviteeUrl, inv.ToName) : (inv.InviterUrl, inv.FromName);
        var contact = Resolve(url, name, create: true);
        if (contact is null) return;

        var kind = outbound ? InteractionKind.InvitationSent : InteractionKind.InvitationReceived;
        AddInteraction(contact, kind,
            outbound ? MessageDirection.Outbound : MessageDirection.Inbound,
            sentAt,
            outbound ? "Invito inviato" : "Invito ricevuto",
            inv.Message, null,
            Hash("inv", kind.ToString(), LinkedInUrl.Normalize(url)?.Key ?? PersonName.Key(name),
                sentAt.ToUnixTimeSeconds().ToString()));
    }

    // ---------- Risoluzione contatti ----------

    private Contact? Resolve(string? rawUrl, string? fullName, bool create)
    {
        var norm = LinkedInUrl.Normalize(rawUrl);
        if (norm is { } n)
        {
            if (n.Key == OwnerKey) return null;
            if (_byKey.TryGetValue(n.Key, out var existing)) return existing;
        }

        var nameKey = PersonName.Key(fullName);
        if (nameKey.Length > 0 && nameKey == OwnerNameKey) return null;

        // Fallback per nome solo se l'URL manca o è un ID opaco, e il nome è univoco.
        if (nameKey.Length > 0
            && (norm is null || LinkedInUrl.IsOpaque(norm.Value.Key))
            && _byName.TryGetValue(nameKey, out var candidates)
            && candidates.Count == 1)
        {
            var match = candidates[0];
            if (norm is { } alias) _byKey.TryAdd(alias.Key, match);
            return match;
        }

        if (!create || (norm is null && nameKey.Length == 0)) return null;

        var (first, last) = PersonName.Split(fullName);
        if (first.Length == 0 && last.Length == 0) first = "(sconosciuto)";
        return CreateContact(first, last, norm);
    }

    private Contact CreateContact(string firstName, string lastName, (string Url, string Key)? norm)
    {
        var contact = new Contact
        {
            FirstName = firstName.Trim(),
            LastName = lastName.Trim(),
            LinkedInUrl = norm?.Url,
            LinkedInKey = norm?.Key,
            CreatedAt = _now,
            UpdatedAt = _now
        };
        _db.Contacts.Add(contact);
        Register(contact);
        ContactsCreated++;
        return contact;
    }

    private void Register(Contact contact)
    {
        if (contact.LinkedInKey is not null) _byKey[contact.LinkedInKey] = contact;
        var nameKey = PersonName.Key($"{contact.FirstName} {contact.LastName}");
        if (nameKey.Length == 0) return;
        if (!_byName.TryGetValue(nameKey, out var list)) _byName[nameKey] = list = [];
        list.Add(contact);
    }

    private Company GetOrCreateCompany(string name)
    {
        var key = CompanyName.Normalize(name);
        if (!_companies.TryGetValue(key, out var company))
        {
            company = new Company { Name = name.Trim(), NormalizedName = key };
            _db.Companies.Add(company);
            _companies[key] = company;
            CompaniesCreated++;
        }
        return company;
    }

    private void AddInteraction(Contact contact, InteractionKind kind, MessageDirection direction,
        DateTimeOffset occurredAt, string? subject, string? content, string? conversationId, string externalId)
    {
        if (!_interactionKeys.Add((contact.Id, externalId)))
        {
            InteractionsSkipped++;
            return;
        }

        _db.Interactions.Add(new Interaction
        {
            ContactId = contact.Id,
            Contact = contact,
            Kind = kind,
            Direction = direction,
            OccurredAt = occurredAt.ToUniversalTime(),
            Subject = subject is { Length: > 500 } ? subject[..500] : subject,
            Content = content,
            ConversationId = conversationId is { Length: > 200 } ? conversationId[..200] : conversationId,
            ExternalId = externalId,
            CreatedAt = _now
        });
        InteractionsCreated++;
    }

    private static string Hash(params string?[] parts) =>
        Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(string.Join('|', parts))));
}
