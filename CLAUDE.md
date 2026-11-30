# CLAUDE.md

This file provides guidance to Claude Code (claude.ai/code) when working with code in this repository.

## Overview

Personal CRM built on LinkedIn data exports. A .NET 10 solution (`LinkedInCrm.slnx`) with an ASP.NET Core Minimal API backed by PostgreSQL/EF Core, and an Avalonia desktop client that talks to the API over HTTP. The README, code comments, UI strings and API error messages are in **Italian**: keep new user-facing text and comments in Italian for consistency.

## Commands

```bash
dotnet build LinkedInCrm.slnx

# Dev: Postgres in Docker, API locally (http://localhost:5080, docs at /scalar, OpenAPI at /openapi/v1.json, /health)
docker compose up -d db
dotnet run --project src/Crm.Api

# Everything in Docker (copy .env.example to .env first)
docker compose up -d --build

# Desktop client
dotnet run --project src/Crm.Desktop

# Add an EF Core migration after changing entities (runs `dotnet tool restore` + `dotnet ef migrations add`)
./scripts/add-migration.sh <Name>        # bash
.\scripts\add-migration.ps1 <Name>       # PowerShell
```

- Migrations go to `src/Crm.Infrastructure/Persistence/Migrations` (startup project `Crm.Api`) and are applied automatically on API startup when `Database:ApplyMigrationsOnStartup` is true. `InitialCreate` already exists there; always create new migrations with the script (not from Visual Studio without `--output-dir`) so they land in the same folder and namespace (`Crm.Infrastructure.Persistence.Migrations`).
- There is no test project in the solution.
- Package versions are managed centrally in `Directory.Packages.props` (Central Package Management): `PackageReference`s in csproj files carry no `Version`. Shared build settings (net10.0, nullable, implicit usings) are in `Directory.Build.props`.

## Architecture

Project dependencies:

```
Crm.Contracts   ← DTOs and enums shared over the wire (no dependencies)
Crm.Domain      ← EF entities: Contact, Company, Interaction, Tag, ImportRun
Crm.Infrastructure → Domain, Contracts   (CrmDbContext, LinkedIn CSV import)
Crm.Api            → Infrastructure, Contracts
Crm.Desktop        → Contracts only      (never references Domain/Infrastructure)
```

**Enum duplication:** `Crm.Contracts` (`InteractionType`, `InteractionDirection`) and `Crm.Domain` (`InteractionKind`, `MessageDirection`) define parallel enums whose numeric values must stay aligned. `Crm.Api/Endpoints/Mapping.cs` converts between them by int cast. In the DB they are stored as strings; over JSON they serialize as strings (`JsonStringEnumConverter` on both API and Refit client).

**API (`Crm.Api`)**: `Program.cs` wires everything; each area has a static `Map*Endpoints()` extension in `Endpoints/`. `ApiKeyMiddleware` enforces the `X-Api-Key` header on `/api/*` only when `Security:ApiKey` is set (empty locally); `/health`, `/openapi`, `/scalar` stay public. Upload size limit comes from `Import:MaxUploadMegabytes` (default 512). Config keys map to env vars in `docker-compose.yml` (`ConnectionStrings__DbConnectionString`, `Security__ApiKey`, `LinkedIn__OwnerProfileUrl`).

**LinkedIn import (`Crm.Infrastructure/Import`)**: `POST /api/import/linkedin` accepts a ZIP or individual CSVs. `LinkedInImportService` detects files by name prefix (`Connections*.csv`, `messages*.csv`, `Invitations*.csv`), parses them with `LinkedInCsvParser`, then feeds an in-memory `ImportSession` that preloads all companies, contacts and existing interaction keys, and saves everything in a single `SaveChangesAsync`. Key behaviors:
- Order matters: connections first (reliable vanity profile URLs), then messages and invitations attach to them.
- Contact matching key is the normalized profile URL (`LinkedInUrl.Normalize` → `Contact.LinkedInKey`, unique index); opaque `/in/ACoA…` IDs or missing URLs fall back to name matching only when the name is unique. Normalization helpers live in `Normalization.cs`.
- Re-imports are idempotent: interactions carry a hashed `ExternalId`, deduplicated per contact.
- Company changes between successive exports are recorded as `JobChange` interactions.
- The export owner is inferred from `messages.csv` (the URL present in the most conversations) unless `LinkedIn:OwnerProfileUrl` is configured.
- Invitation dates lack a timezone and are treated as UTC.

**Desktop (`Crm.Desktop`)**: Avalonia + CommunityToolkit.Mvvm with compiled bindings on by default. `App.axaml.cs` builds a `ServiceCollection`; all services and view models are singletons. `MainWindowViewModel` holds the nav list; each page derives from `PageViewModel` and `ActivateAsync()` is called every time it is shown. API calls go through `ViewModelBase.RunSafeAsync`, which handles busy state and translates Refit/HTTP errors into `ErrorMessage`. The HTTP client is the Refit interface `Services/ICrmApi.cs` (must mirror the API endpoints: update it when adding/changing routes), created by `CrmApiProvider` via `RestService.ForGenerated` (Refit 17, no reflection). JSON uses the source-generated `Services/CrmJsonContext.cs`: every return or `[Body]` type in `ICrmApi` must be listed there with `[JsonSerializable]`, otherwise the call fails at runtime with an `ApiException` carrying status 200. `CrmApiProvider` injects the API key and must be `Rebuild()`-ed after settings change. Settings (base URL, API key in plain text) persist to `%APPDATA%/LinkedInCrm/settings.json`.

## Notes

- `BUILD-FIXES.md` (in Italian) documents the adaptations to the current major versions of Refit (17), CsvHelper (34, a full API rewrite: `CsvReaderOptions`, `CsvReader.FromText`, `TryGetFieldIndex`) and Avalonia (12). Check it before touching those integrations: APIs from older versions of these libraries no longer exist.
- The data is third-party personal data (GDPR); in production `CRM_API_KEY` is mandatory and Postgres port 5432 should not be exposed.
