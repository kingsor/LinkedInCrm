using Crm.Contracts;
using Crm.Domain;
using Crm.Infrastructure.Persistence;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.EntityFrameworkCore;

namespace Crm.Api.Endpoints;

public static class TagEndpoints
{
    public static void MapTagEndpoints(this IEndpointRouteBuilder app)
    {
        var g = app.MapGroup("/api/tags").WithTags("Tag");

        g.MapGet("/", async (CrmDbContext db, CancellationToken ct) =>
            TypedResults.Ok(await db.Tags.AsNoTracking()
                .OrderBy(t => t.Name)
                .Select(t => new TagDto(t.Id, t.Name, t.Color, t.Contacts.Count))
                .ToListAsync(ct)));

        g.MapPost("/", async Task<Results<Created<TagDto>, ValidationProblem, Conflict<string>>> (
            TagCreateDto dto, CrmDbContext db, CancellationToken ct) =>
        {
            var name = dto.Name?.Trim();
            if (string.IsNullOrEmpty(name) || name.Length > 100)
                return TypedResults.ValidationProblem(new Dictionary<string, string[]>
                {
                    ["name"] = ["Nome del tag obbligatorio (max 100 caratteri)"]
                });

            if (await db.Tags.AnyAsync(t => t.Name.ToLower() == name.ToLower(), ct))
                return TypedResults.Conflict("Esiste già un tag con questo nome");

            var tag = new Tag { Name = name, Color = dto.Color?.Trim() };
            db.Tags.Add(tag);
            await db.SaveChangesAsync(ct);
            return TypedResults.Created($"/api/tags/{tag.Id}", new TagDto(tag.Id, tag.Name, tag.Color, 0));
        });

        g.MapDelete("/{id:guid}", async Task<Results<NoContent, NotFound>> (Guid id, CrmDbContext db, CancellationToken ct) =>
        {
            var deleted = await db.Tags.Where(t => t.Id == id).ExecuteDeleteAsync(ct);
            return deleted == 0 ? TypedResults.NotFound() : TypedResults.NoContent();
        });
    }
}
