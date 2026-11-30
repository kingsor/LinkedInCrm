using Crm.Contracts;
using Crm.Domain;
using Crm.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Crm.Api.Endpoints;

/// <summary>Query che incrociano contatti, aziende e interazioni.</summary>
public static class InsightEndpoints
{
    public static void MapInsightEndpoints(this IEndpointRouteBuilder app)
    {
        var g = app.MapGroup("/api/insights").WithTags("Insight");

        g.MapGet("/summary", async (CrmDbContext db, CancellationToken ct) =>
        {
            var since = DateTimeOffset.UtcNow.AddDays(-30);

            var contacts = await db.Contacts.CountAsync(ct);
            var connections = await db.Contacts.CountAsync(c => c.IsConnection, ct);
            var companies = await db.Companies.CountAsync(ct);
            var messages = await db.Interactions.CountAsync(i => i.Kind == InteractionKind.Message, ct);
            var recent = await db.Interactions.CountAsync(i => i.OccurredAt >= since, ct);
            var pending = await db.Interactions.CountAsync(i => i.Kind == InteractionKind.InvitationSent && !i.Contact.IsConnection, ct);

            var byYear = await db.Contacts
                .Where(c => c.ConnectedOn != null)
                .GroupBy(c => c.ConnectedOn!.Value.Year)
                .OrderBy(grp => grp.Key)
                .Select(grp => new YearCountDto(grp.Key, grp.Count()))
                .ToListAsync(ct);

            return TypedResults.Ok(new SummaryDto(contacts, connections, companies, messages, recent, pending, byYear));
        });

        // Persone con cui hai scambiato messaggi ma non senti da N mesi.
        g.MapGet("/dormant", async (CrmDbContext db, int months = 6, int limit = 200, CancellationToken ct = default) =>
        {
            var cutoff = DateTimeOffset.UtcNow.AddMonths(-Math.Clamp(months, 1, 120));

            var result = await (
                from c in db.Contacts.AsNoTracking()
                let last = c.Interactions
                    .Where(i => i.Kind == InteractionKind.Message)
                    .Max(i => (DateTimeOffset?)i.OccurredAt)
                where last != null && last < cutoff
                orderby last descending
                select new DormantContactDto(
                    c.Id,
                    c.FirstName + " " + c.LastName,
                    c.Company != null ? c.Company.Name : null,
                    c.Position,
                    last!.Value,
                    c.Interactions.Count(i => i.Kind == InteractionKind.Message)))
                .Take(Math.Clamp(limit, 1, 1000))
                .ToListAsync(ct);

            return TypedResults.Ok(result);
        });

        // Collegamenti con cui non hai mai scambiato un messaggio.
        g.MapGet("/never-contacted", async (CrmDbContext db, int limit = 200, CancellationToken ct = default) =>
            TypedResults.Ok(await db.Contacts.AsNoTracking()
                .Where(c => c.IsConnection && !c.Interactions.Any(i => i.Kind == InteractionKind.Message))
                .OrderBy(c => c.ConnectedOn == null ? 1 : 0)
                .ThenByDescending(c => c.ConnectedOn)
                .Take(Math.Clamp(limit, 1, 1000))
                .Select(c => new ContactBriefDto(
                    c.Id,
                    c.FirstName + " " + c.LastName,
                    c.Company != null ? c.Company.Name : null,
                    c.Position,
                    c.ConnectedOn))
                .ToListAsync(ct)));

        // Aziende in cui hai più contatti.
        g.MapGet("/top-companies", async (CrmDbContext db, int limit = 25, CancellationToken ct = default) =>
            TypedResults.Ok(await db.Companies.AsNoTracking()
                .OrderByDescending(c => c.Contacts.Count)
                .Take(Math.Clamp(limit, 1, 500))
                .Select(c => new CompanyDto(
                    c.Id,
                    c.Name,
                    c.Contacts.Count,
                    c.Contacts.SelectMany(x => x.Interactions).Max(i => (DateTimeOffset?)i.OccurredAt)))
                .ToListAsync(ct)));

        // Inviti inviati a persone che non risultano (ancora) collegamenti.
        g.MapGet("/pending-invitations", async (CrmDbContext db, CancellationToken ct) =>
            TypedResults.Ok(await db.Interactions.AsNoTracking()
                .Where(i => i.Kind == InteractionKind.InvitationSent && !i.Contact.IsConnection)
                .OrderByDescending(i => i.OccurredAt)
                .Select(i => new PendingInvitationDto(
                    i.ContactId,
                    i.Contact.FirstName + " " + i.Contact.LastName,
                    i.OccurredAt,
                    i.Content))
                .ToListAsync(ct)));

        // Cambi di azienda rilevati confrontando export successivi.
        g.MapGet("/job-changes", async (CrmDbContext db, int days = 365, CancellationToken ct = default) =>
        {
            var since = DateTimeOffset.UtcNow.AddDays(-Math.Clamp(days, 1, 3650));
            return TypedResults.Ok(await db.Interactions.AsNoTracking()
                .Where(i => i.Kind == InteractionKind.JobChange && i.OccurredAt >= since)
                .OrderByDescending(i => i.OccurredAt)
                .Select(i => new JobChangeDto(
                    i.ContactId,
                    i.Contact.FirstName + " " + i.Contact.LastName,
                    i.OccurredAt,
                    i.Content))
                .ToListAsync(ct));
        });
    }
}
