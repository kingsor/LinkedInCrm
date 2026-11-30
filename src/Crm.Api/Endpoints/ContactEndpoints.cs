using System.Net.Mail;
using Crm.Contracts;
using Crm.Domain;
using Crm.Infrastructure.Import;
using Crm.Infrastructure.Persistence;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.EntityFrameworkCore;

namespace Crm.Api.Endpoints;

public static class ContactEndpoints
{
    public static void MapContactEndpoints(this IEndpointRouteBuilder app)
    {
        var g = app.MapGroup("/api/contacts").WithTags("Contatti");

        g.MapGet("/", ListAsync);
        g.MapGet("/{id:guid}", GetAsync);
        g.MapPost("/", CreateAsync);
        g.MapPut("/{id:guid}", UpdateAsync);
        g.MapDelete("/{id:guid}", DeleteAsync);
        g.MapGet("/{id:guid}/interactions", ListInteractionsAsync);
        g.MapPost("/{id:guid}/interactions", AddInteractionAsync);
        g.MapPut("/{id:guid}/tags", SetTagsAsync);
    }

    /// <param name="sort">name (default) | lastInteraction | connectedOn | company</param>
    private static async Task<Ok<PagedResult<ContactListItemDto>>> ListAsync(
        CrmDbContext db,
        string? search,
        Guid? tagId,
        Guid? companyId,
        bool? isConnection,
        string? sort,
        int page = 1,
        int pageSize = 50,
        CancellationToken ct = default)
    {
        page = Math.Max(1, page);
        pageSize = Math.Clamp(pageSize, 1, 500);

        IQueryable<Contact> q = db.Contacts.AsNoTracking();

        if (!string.IsNullOrWhiteSpace(search))
        {
            var p = $"%{search.Trim()}%";
            q = q.Where(c =>
                EF.Functions.ILike(c.FirstName + " " + c.LastName, p) ||
                (c.Email != null && EF.Functions.ILike(c.Email, p)) ||
                (c.Position != null && EF.Functions.ILike(c.Position, p)) ||
                (c.Company != null && EF.Functions.ILike(c.Company.Name, p)));
        }
        if (tagId is { } t) q = q.Where(c => c.Tags.Any(x => x.Id == t));
        if (companyId is { } cid) q = q.Where(c => c.CompanyId == cid);
        if (isConnection is { } ic) q = q.Where(c => c.IsConnection == ic);

        var total = await q.CountAsync(ct);

        q = sort switch
        {
            "lastInteraction" => q
                .OrderBy(c => c.Interactions.Any() ? 0 : 1)
                .ThenByDescending(c => c.Interactions.Max(i => (DateTimeOffset?)i.OccurredAt)),
            "connectedOn" => q
                .OrderBy(c => c.ConnectedOn == null ? 1 : 0)
                .ThenByDescending(c => c.ConnectedOn),
            "company" => q
                .OrderBy(c => c.Company == null ? 1 : 0)
                .ThenBy(c => c.Company!.Name)
                .ThenBy(c => c.LastName),
            _ => q.OrderBy(c => c.LastName).ThenBy(c => c.FirstName)
        };

        var items = await q
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .Select(c => new ContactListItemDto(
                c.Id,
                c.FirstName + " " + c.LastName,
                c.Company != null ? c.Company.Name : null,
                c.Position,
                c.Email,
                c.LinkedInUrl,
                c.IsConnection,
                c.ConnectedOn,
                c.Interactions.Max(i => (DateTimeOffset?)i.OccurredAt),
                c.Interactions.Count(),
                c.Tags.OrderBy(x => x.Name).Select(x => x.Name).ToList()))
            .ToListAsync(ct);

        return TypedResults.Ok(new PagedResult<ContactListItemDto>(items, page, pageSize, total));
    }

    private static async Task<Results<Ok<ContactDetailDto>, NotFound>> GetAsync(Guid id, CrmDbContext db, CancellationToken ct)
    {
        var dto = await LoadDetailAsync(db, id, ct);
        return dto is null ? TypedResults.NotFound() : TypedResults.Ok(dto);
    }

    private static async Task<Results<Created<ContactDetailDto>, ValidationProblem, Conflict<string>>> CreateAsync(
        ContactUpsertDto dto, CrmDbContext db, CancellationToken ct)
    {
        if (Validate(dto) is { } errors) return TypedResults.ValidationProblem(errors);

        var contact = new Contact();
        if (await ApplyAsync(contact, dto, db, ct) is { } conflict) return TypedResults.Conflict(conflict);

        db.Contacts.Add(contact);
        await db.SaveChangesAsync(ct);

        var detail = (await LoadDetailAsync(db, contact.Id, ct))!;
        return TypedResults.Created($"/api/contacts/{contact.Id}", detail);
    }

    private static async Task<Results<Ok<ContactDetailDto>, NotFound, ValidationProblem, Conflict<string>>> UpdateAsync(
        Guid id, ContactUpsertDto dto, CrmDbContext db, CancellationToken ct)
    {
        if (Validate(dto) is { } errors) return TypedResults.ValidationProblem(errors);

        var contact = await db.Contacts.FirstOrDefaultAsync(c => c.Id == id, ct);
        if (contact is null) return TypedResults.NotFound();

        if (await ApplyAsync(contact, dto, db, ct) is { } conflict) return TypedResults.Conflict(conflict);
        await db.SaveChangesAsync(ct);

        return TypedResults.Ok((await LoadDetailAsync(db, id, ct))!);
    }

    private static async Task<Results<NoContent, NotFound>> DeleteAsync(Guid id, CrmDbContext db, CancellationToken ct)
    {
        var deleted = await db.Contacts.Where(c => c.Id == id).ExecuteDeleteAsync(ct);
        return deleted == 0 ? TypedResults.NotFound() : TypedResults.NoContent();
    }

    private static async Task<Results<Ok<List<InteractionDto>>, NotFound>> ListInteractionsAsync(
        Guid id, CrmDbContext db, int take = 200, CancellationToken ct = default)
    {
        if (!await db.Contacts.AnyAsync(c => c.Id == id, ct)) return TypedResults.NotFound();

        var list = await db.Interactions.AsNoTracking()
            .Where(i => i.ContactId == id)
            .OrderByDescending(i => i.OccurredAt)
            .Take(Math.Clamp(take, 1, 2000))
            .ToListAsync(ct);

        return TypedResults.Ok(list.Select(i => i.ToDto()).ToList());
    }

    private static async Task<Results<Created<InteractionDto>, NotFound, ValidationProblem>> AddInteractionAsync(
        Guid id, CreateInteractionDto dto, CrmDbContext db, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(dto.Content) && string.IsNullOrWhiteSpace(dto.Subject))
            return TypedResults.ValidationProblem(new Dictionary<string, string[]>
            {
                ["content"] = ["Inserisci almeno un oggetto o un testo"]
            });

        if (!await db.Contacts.AnyAsync(c => c.Id == id, ct)) return TypedResults.NotFound();

        var interaction = new Interaction
        {
            ContactId = id,
            Kind = dto.Type.ToDomain(),
            Direction = dto.Direction.ToDomain(),
            OccurredAt = (dto.OccurredAt ?? DateTimeOffset.UtcNow).ToUniversalTime(),
            Subject = dto.Subject.Clean(),
            Content = dto.Content.Clean()
        };
        db.Interactions.Add(interaction);
        await db.SaveChangesAsync(ct);

        return TypedResults.Created($"/api/contacts/{id}/interactions/{interaction.Id}", interaction.ToDto());
    }

    private static async Task<Results<NoContent, NotFound>> SetTagsAsync(
        Guid id, [Microsoft.AspNetCore.Mvc.FromBody] List<Guid> tagIds, CrmDbContext db, CancellationToken ct)
    {
        var contact = await db.Contacts.Include(c => c.Tags).FirstOrDefaultAsync(c => c.Id == id, ct);
        if (contact is null) return TypedResults.NotFound();

        var tags = await db.Tags.Where(t => tagIds.Contains(t.Id)).ToListAsync(ct);
        contact.Tags.Clear();
        contact.Tags.AddRange(tags);
        contact.UpdatedAt = DateTimeOffset.UtcNow;
        await db.SaveChangesAsync(ct);

        return TypedResults.NoContent();
    }

    // ---------- helper ----------

    private static Task<ContactDetailDto?> LoadDetailAsync(CrmDbContext db, Guid id, CancellationToken ct) =>
        db.Contacts.AsNoTracking()
            .Where(c => c.Id == id)
            .Select(c => new ContactDetailDto(
                c.Id,
                c.FirstName,
                c.LastName,
                c.FirstName + " " + c.LastName,
                c.Email,
                c.Position,
                c.CompanyId,
                c.Company != null ? c.Company.Name : null,
                c.LinkedInUrl,
                c.IsConnection,
                c.ConnectedOn,
                c.Notes,
                c.CreatedAt,
                c.UpdatedAt,
                c.Tags.OrderBy(t => t.Name).Select(t => new TagDto(t.Id, t.Name, t.Color, 0)).ToList(),
                new InteractionStatsDto(
                    c.Interactions.Count(i => i.Kind == InteractionKind.Message),
                    c.Interactions.Count(i => i.Kind == InteractionKind.Message && i.Direction == MessageDirection.Inbound),
                    c.Interactions.Count(i => i.Kind == InteractionKind.Message && i.Direction == MessageDirection.Outbound),
                    c.Interactions.Min(i => (DateTimeOffset?)i.OccurredAt),
                    c.Interactions.Max(i => (DateTimeOffset?)i.OccurredAt))))
            .FirstOrDefaultAsync(ct);

    private static Dictionary<string, string[]>? Validate(ContactUpsertDto dto)
    {
        var errors = new Dictionary<string, string[]>();
        if (string.IsNullOrWhiteSpace(dto.FirstName) && string.IsNullOrWhiteSpace(dto.LastName))
            errors["name"] = ["Nome o cognome obbligatorio"];
        if (!string.IsNullOrWhiteSpace(dto.Email) && !MailAddress.TryCreate(dto.Email.Trim(), out _))
            errors["email"] = ["Email non valida"];
        if (!string.IsNullOrWhiteSpace(dto.LinkedInUrl) && LinkedInUrl.Normalize(dto.LinkedInUrl) is null)
            errors["linkedInUrl"] = ["URL LinkedIn non valido"];
        return errors.Count == 0 ? null : errors;
    }

    /// <returns>Messaggio di conflitto, oppure null se tutto ok.</returns>
    private static async Task<string?> ApplyAsync(Contact contact, ContactUpsertDto dto, CrmDbContext db, CancellationToken ct)
    {
        var norm = LinkedInUrl.Normalize(dto.LinkedInUrl);
        if (norm is { } n && n.Key != contact.LinkedInKey &&
            await db.Contacts.AnyAsync(c => c.LinkedInKey == n.Key && c.Id != contact.Id, ct))
            return "Esiste già un contatto con questo profilo LinkedIn";

        contact.FirstName = (dto.FirstName ?? "").Trim();
        contact.LastName = (dto.LastName ?? "").Trim();
        contact.Email = dto.Email.Clean();
        contact.Position = dto.Position.Clean();
        contact.Notes = dto.Notes.Clean();
        contact.LinkedInUrl = norm?.Url;
        contact.LinkedInKey = norm?.Key;

        if (dto.CompanyName.Clean() is { } companyName)
        {
            var company = await db.GetOrCreateCompanyAsync(companyName, ct);
            contact.Company = company;
            contact.CompanyId = company.Id;
        }
        else
        {
            contact.Company = null;
            contact.CompanyId = null;
        }

        contact.UpdatedAt = DateTimeOffset.UtcNow;
        return null;
    }
}
