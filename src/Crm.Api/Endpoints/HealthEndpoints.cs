using Crm.Contracts;
using Crm.Infrastructure.Persistence;

namespace Crm.Api.Endpoints;

public static class HealthEndpoints
{
    public static void MapHealthEndpoints(this IEndpointRouteBuilder app)
    {
        app.MapGet("/health", async (CrmDbContext db, CancellationToken ct) =>
        {
            var dbOk = await db.Database.CanConnectAsync(ct);
            var version = typeof(HealthEndpoints).Assembly.GetName().Version?.ToString() ?? "0.0.0";
            return TypedResults.Ok(new HealthDto(dbOk ? "ok" : "degraded", dbOk, version));
        }).WithTags("Sistema");
    }
}
