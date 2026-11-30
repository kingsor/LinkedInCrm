using System.Security.Cryptography;
using System.Text;

namespace Crm.Api.Security;

/// <summary>
/// Se Security:ApiKey è valorizzata, tutte le rotte /api/* richiedono l'header X-Api-Key.
/// /health, /openapi e /scalar restano pubbliche.
/// </summary>
public sealed class ApiKeyMiddleware(RequestDelegate next, IConfiguration config)
{
    public const string HeaderName = "X-Api-Key";

    public async Task InvokeAsync(HttpContext context)
    {
        var expected = config["Security:ApiKey"];
        if (string.IsNullOrEmpty(expected) || !context.Request.Path.StartsWithSegments("/api"))
        {
            await next(context);
            return;
        }

        var provided = context.Request.Headers[HeaderName].ToString();
        if (!CryptographicOperations.FixedTimeEquals(Encoding.UTF8.GetBytes(provided), Encoding.UTF8.GetBytes(expected)))
        {
            context.Response.StatusCode = StatusCodes.Status401Unauthorized;
            await context.Response.WriteAsJsonAsync(new { title = "API key mancante o non valida", status = 401 });
            return;
        }

        await next(context);
    }
}
