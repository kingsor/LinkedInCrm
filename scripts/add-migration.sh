#!/usr/bin/env bash
# Uso: ./scripts/add-migration.sh NomeMigrazione
set -euo pipefail
NAME="${1:-InitialCreate}"
cd "$(dirname "$0")/.."
dotnet tool restore
dotnet ef migrations add "$NAME" \
  --project src/Crm.Infrastructure \
  --startup-project src/Crm.Api \
  --output-dir Persistence/Migrations
