using System.Diagnostics;
using Crm.Contracts;
using Crm.Domain;
using Crm.Infrastructure.Persistence;

namespace Crm.Infrastructure.Import;

public sealed class LinkedInImportService(CrmDbContext db)
{
    private enum FileKind { Connections, Messages, Invitations }

    public static bool IsSupportedFile(string fileName) => Detect(fileName) is not null;

    private static FileKind? Detect(string fileName)
    {
        var name = Path.GetFileName(fileName);
        if (!name.EndsWith(".csv", StringComparison.OrdinalIgnoreCase)) return null;
        if (name.StartsWith("Connections", StringComparison.OrdinalIgnoreCase)) return FileKind.Connections;
        if (name.StartsWith("messages", StringComparison.OrdinalIgnoreCase)) return FileKind.Messages;
        if (name.StartsWith("Invitations", StringComparison.OrdinalIgnoreCase)) return FileKind.Invitations;
        return null;
    }

    /// <param name="files">Nome file → contenuto CSV.</param>
    /// <param name="ownerProfileUrl">Il tuo profilo; se null viene dedotto da messages.csv.</param>
    public async Task<ImportResultDto> ImportAsync(
        IReadOnlyDictionary<string, string> files,
        string source,
        string? ownerProfileUrl,
        CancellationToken ct = default)
    {
        var sw = Stopwatch.StartNew();
        var warnings = new List<string>();
        var processed = new List<string>();
        var connections = new List<LinkedInConnection>();
        var messages = new List<LinkedInMessage>();
        var invitations = new List<LinkedInInvitation>();

        foreach (var (name, text) in files)
        {
            switch (Detect(name))
            {
                case FileKind.Connections:
                    connections.AddRange(LinkedInCsvParser.ParseConnections(text, warnings));
                    processed.Add(name);
                    break;
                case FileKind.Messages:
                    messages.AddRange(LinkedInCsvParser.ParseMessages(text, warnings));
                    processed.Add(name);
                    break;
                case FileKind.Invitations:
                    invitations.AddRange(LinkedInCsvParser.ParseInvitations(text, warnings));
                    processed.Add(name);
                    break;
            }
        }

        var session = await ImportSession.LoadAsync(db, warnings, ct);
        session.OwnerKey = LinkedInUrl.Normalize(ownerProfileUrl)?.Key ?? DetectOwner(messages);
        session.OwnerNameKey = messages
            .Where(m => session.OwnerKey is not null && LinkedInUrl.Normalize(m.SenderUrl)?.Key == session.OwnerKey)
            .Select(m => PersonName.Key(m.FromName))
            .FirstOrDefault(k => k.Length > 0);

        // Ordine importante: prima i collegamenti (URL "vanity" affidabili),
        // poi messaggi e inviti che vi si agganciano.
        foreach (var c in connections) session.UpsertConnection(c);
        foreach (var m in messages) session.AddMessage(m);
        foreach (var i in invitations) session.AddInvitation(i);

        if (session.SkippedWithoutDate > 0)
            warnings.Add($"{session.SkippedWithoutDate} righe ignorate perché senza data valida");

        db.ImportRuns.Add(new ImportRun
        {
            Source = source,
            FinishedAt = DateTimeOffset.UtcNow,
            ContactsCreated = session.ContactsCreated,
            ContactsUpdated = session.ContactsUpdated,
            InteractionsCreated = session.InteractionsCreated
        });

        await db.SaveChangesAsync(ct);

        return new ImportResultDto(
            source, processed,
            connections.Count, messages.Count, invitations.Count,
            session.ContactsCreated, session.ContactsUpdated, session.CompaniesCreated,
            session.InteractionsCreated, session.InteractionsSkipped, session.JobChangesDetected,
            session.OwnerKey,
            warnings.Take(200).ToList(),
            Math.Round(sw.Elapsed.TotalSeconds, 2));
    }

    /// <summary>
    /// Il proprietario dell'export compare in tutte le conversazioni:
    /// è l'URL presente nel maggior numero di conversazioni distinte.
    /// </summary>
    private static string? DetectOwner(List<LinkedInMessage> messages)
    {
        var counts = new Dictionary<string, int>();
        foreach (var conversation in messages.GroupBy(m => m.ConversationId ?? m.ConversationTitle ?? ""))
        {
            var keys = new HashSet<string>();
            foreach (var m in conversation)
            {
                if (LinkedInUrl.Normalize(m.SenderUrl) is { } s) keys.Add(s.Key);
                foreach (var r in m.RecipientUrls)
                    if (LinkedInUrl.Normalize(r) is { } rk) keys.Add(rk.Key);
            }
            foreach (var k in keys) counts[k] = counts.GetValueOrDefault(k) + 1;
        }
        return counts.Count == 0 ? null : counts.MaxBy(kv => kv.Value).Key;
    }
}
