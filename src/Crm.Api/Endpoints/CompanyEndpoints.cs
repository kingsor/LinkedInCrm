using Crm.Contracts;
using Crm.Infrastructure.Persistence;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.EntityFrameworkCore;

namespace Crm.Api.Endpoints;

public static class CompanyEndpoints
{
    public static void MapCompanyEndpoints(this IEndpointRouteBuilder app)
    {
        var g = app.MapGroup("/api/companies").WithTags("Aziende");

        // I contatti di un'azienda si ottengono con GET /api/contacts?companyId=...
        g.MapGet("/", async Task<Ok<PagedResult<CompanyDto>>> (
            CrmDbContext db, string? search, int page = 1, int pageSize = 50, CancellationToken ct = default) =>
        {
            page = Math.Max(1, page);
            pageSize = Math.Clamp(pageSize, 1, 500);

            var q = db.Companies.AsNoTracking();
            if (!string.IsNullOrWhiteSpace(search))
                q = q.Where(c => EF.Functions.ILike(c.Name, $"%{search.Trim()}%"));

            var total = await q.CountAsync(ct);
            var items = await q
                .OrderByDescending(c => c.Contacts.Count)
                .ThenBy(c => c.Name)
                .Skip((page - 1) * pageSize)
                .Take(pageSize)
                .Select(c => new CompanyDto(
                    c.Id,
                    c.Name,
                    c.Contacts.Count,
                    c.Contacts.SelectMany(x => x.Interactions).Max(i => (DateTimeOffset?)i.OccurredAt)))
                .ToListAsync(ct);

            return TypedResults.Ok(new PagedResult<CompanyDto>(items, page, pageSize, total));
        });
    }
}
