# Uso: .\scripts\add-migration.ps1 NomeMigrazione
param([string]$Name = "InitialCreate")
Set-Location (Join-Path $PSScriptRoot "..")
dotnet tool restore
dotnet ef migrations add $Name `
  --project src/Crm.Infrastructure `
  --startup-project src/Crm.Api `
  --output-dir Persistence/Migrations
