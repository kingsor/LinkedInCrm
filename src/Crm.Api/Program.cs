using System.Text.Json.Serialization;
using Crm.Api.Endpoints;
using Crm.Api.Security;
using Crm.Infrastructure.Import;
using Crm.Infrastructure.Persistence;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.EntityFrameworkCore;
using Scalar.AspNetCore;

var builder = WebApplication.CreateBuilder(args);

// Gli export LinkedIn con molti messaggi possono superare il limite di default (30 MB).
var maxUploadBytes = builder.Configuration.GetValue("Import:MaxUploadMegabytes", 512) * 1024L * 1024L;
builder.WebHost.ConfigureKestrel(o => o.Limits.MaxRequestBodySize = maxUploadBytes);
builder.Services.Configure<FormOptions>(o => o.MultipartBodyLengthLimit = maxUploadBytes);

builder.Services.AddDbContext<CrmDbContext>(o =>
    o.UseNpgsql(builder.Configuration.GetConnectionString("DbConnectionString"),
        npgsql => npgsql.EnableRetryOnFailure()));

builder.Services.AddScoped<LinkedInImportService>();

builder.Services.ConfigureHttpJsonOptions(o =>
    o.SerializerOptions.Converters.Add(new JsonStringEnumConverter()));

builder.Services.AddOpenApi();
builder.Services.AddProblemDetails();

var app = builder.Build();

app.UseExceptionHandler();
app.UseStatusCodePages();
app.UseMiddleware<ApiKeyMiddleware>();

app.MapOpenApi();                 // /openapi/v1.json
app.MapScalarApiReference();      // /scalar

app.MapHealthEndpoints();
app.MapContactEndpoints();
app.MapCompanyEndpoints();
app.MapTagEndpoints();
app.MapImportEndpoints();
app.MapInsightEndpoints();

if (app.Configuration.GetValue("Database:ApplyMigrationsOnStartup", true))
{
    using var scope = app.Services.CreateScope();
    var db = scope.ServiceProvider.GetRequiredService<CrmDbContext>();
    await db.Database.MigrateAsync();
}

app.Run();
