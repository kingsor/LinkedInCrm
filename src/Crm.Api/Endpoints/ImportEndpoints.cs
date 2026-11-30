using System.IO.Compression;
using System.Text;
using Crm.Contracts;
using Crm.Infrastructure.Import;
using Crm.Infrastructure.Persistence;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.EntityFrameworkCore;

namespace Crm.Api.Endpoints;

public static class ImportEndpoints
{
    public static void MapImportEndpoints(this IEndpointRouteBuilder app)
    {
        var g = app.MapGroup("/api/import").WithTags("Import");

        // Accetta lo ZIP completo dell'export LinkedIn oppure un singolo CSV
        // (Connections.csv, messages.csv, Invitations.csv). Reimportare è sicuro: niente duplicati.
        g.MapPost("/linkedin", async Task<Results<Ok<ImportResultDto>, BadRequest<string>>> (
            IFormFile file, LinkedInImportService importer, IConfiguration config, CancellationToken ct) =>
        {
            if (file.Length == 0) return TypedResults.BadRequest("Il file è vuoto");

            var files = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            await using var stream = file.OpenReadStream();

            if (file.FileName.EndsWith(".zip", StringComparison.OrdinalIgnoreCase))
            {
                using var zip = new ZipArchive(stream, ZipArchiveMode.Read);
                foreach (var entry in zip.Entries.Where(e => LinkedInImportService.IsSupportedFile(e.Name)))
                {
                    using var reader = new StreamReader(entry.Open(), Encoding.UTF8, detectEncodingFromByteOrderMarks: true);
                    files[entry.FullName] = await reader.ReadToEndAsync(ct);
                }
            }
            else if (LinkedInImportService.IsSupportedFile(file.FileName))
            {
                using var reader = new StreamReader(stream, Encoding.UTF8, detectEncodingFromByteOrderMarks: true);
                files[file.FileName] = await reader.ReadToEndAsync(ct);
            }
            else
            {
                return TypedResults.BadRequest("Carica lo ZIP dell'export oppure Connections.csv, messages.csv o Invitations.csv");
            }

            if (files.Count == 0)
                return TypedResults.BadRequest("Nessun file riconosciuto nell'archivio");

            var result = await importer.ImportAsync(files, file.FileName, config["LinkedIn:OwnerProfileUrl"], ct);
            return TypedResults.Ok(result);
        }).DisableAntiforgery();

        g.MapGet("/runs", async (CrmDbContext db, CancellationToken ct) =>
            TypedResults.Ok(await db.ImportRuns.AsNoTracking()
                .OrderByDescending(r => r.StartedAt)
                .Take(50)
                .Select(r => new ImportRunDto(r.Id, r.StartedAt, r.Source, r.ContactsCreated, r.ContactsUpdated, r.InteractionsCreated))
                .ToListAsync(ct)));
    }
}
