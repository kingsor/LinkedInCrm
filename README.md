# LinkedIn CRM

CRM personale costruito sui dati esportati da LinkedIn.

- **Crm.Api** – ASP.NET Core 10 Minimal API + EF Core + PostgreSQL (gira in locale, in Docker o su VPS)
- **Crm.Desktop** – client Avalonia (Windows / macOS / Linux) che parla con l'API via HTTP
- **Crm.Contracts** – DTO condivisi tra API e desktop
- **Crm.Domain** / **Crm.Infrastructure** – entità, DbContext, import dei CSV

```
LinkedInCrm.slnx
├─ src/Crm.Contracts       DTO ed enum condivisi
├─ src/Crm.Domain          Contact, Company, Interaction, Tag, ImportRun
├─ src/Crm.Infrastructure  CrmDbContext, parser CSV, logica di import
├─ src/Crm.Api             endpoint REST, API key, Dockerfile
└─ src/Crm.Desktop         app Avalonia (MVVM, Refit)
```

## Prerequisiti

- .NET 10 SDK
- Docker (consigliato, almeno per PostgreSQL)

## 1. Database e migrazioni

Le migrazioni EF Core sono in `src/Crm.Infrastructure/Persistence/Migrations` (la prima è
`InitialCreate`) e vengono applicate automaticamente all'avvio dell'API
(`Database:ApplyMigrationsOnStartup`): al primo avvio basta che PostgreSQL sia raggiungibile.

Ogni volta che modifichi le entità, crea una nuova migrazione dalla root:

```bash
./scripts/add-migration.sh NomeMigrazione          # Linux/macOS
.\scripts\add-migration.ps1 NomeMigrazione         # Windows
```

Usa sempre lo script (che passa `--output-dir Persistence/Migrations`): se crei la migrazione da
Visual Studio o con `dotnet ef` senza quell'opzione, finisce in un'altra cartella e in un altro namespace.

## 2. Avvio

### Opzione A – API in locale, PostgreSQL in Docker (ideale per sviluppare)

```bash
docker compose up -d db
dotnet run --project src/Crm.Api
```

### Opzione B – tutto in Docker

```bash
cp .env.example .env     # imposta almeno POSTGRES_PASSWORD
docker compose up -d --build
```

In entrambi i casi l'API risponde su **http://localhost:5080**:

- documentazione interattiva: http://localhost:5080/scalar
- OpenAPI: http://localhost:5080/openapi/v1.json
- stato: http://localhost:5080/health

### Client desktop

```bash
dotnet run --project src/Crm.Desktop
```

Al primo avvio vai su **Impostazioni**, verifica l'URL dell'API e premi "Salva e prova connessione".
Poi **Import LinkedIn** → scegli lo ZIP dell'export → Avvia import.

## Come ottenere i dati da LinkedIn

Impostazioni → Privacy dei dati → Ottieni una copia dei tuoi dati. L'archivio completo include i messaggi.
L'import legge `Connections.csv`, `messages.csv` e `Invitations.csv` (dallo ZIP o caricati singolarmente).

- La chiave di incrocio è l'URL del profilo; se manca o è un ID opaco (`/in/ACoA…`) si prova il nome, solo se univoco.
- Reimportare è sicuro: ogni interazione ha un hash, quindi niente duplicati.
- Confrontando export successivi vengono registrati i **cambi di azienda**.
- Il tuo profilo viene dedotto dai messaggi (è presente in tutte le conversazioni). Se la deduzione sbaglia,
  imposta `LinkedIn:OwnerProfileUrl` (o `LINKEDIN_OWNER_URL` nel `.env`).

## Endpoint principali

| Metodo | Rotta | Descrizione |
|---|---|---|
| GET | `/api/contacts?search=&tagId=&companyId=&isConnection=&sort=&page=&pageSize=` | lista paginata (`sort`: name, lastInteraction, connectedOn, company) |
| GET/POST/PUT/DELETE | `/api/contacts/{id}` | dettaglio e modifica |
| GET/POST | `/api/contacts/{id}/interactions` | cronologia e nuove note/chiamate/incontri |
| PUT | `/api/contacts/{id}/tags` | imposta i tag (body: array di id) |
| GET/POST/DELETE | `/api/tags` | gestione tag |
| GET | `/api/companies` | aziende con numero contatti |
| POST | `/api/import/linkedin` | upload multipart (campo `file`): ZIP o CSV |
| GET | `/api/import/runs` | storico import |
| GET | `/api/insights/summary` | totali e collegamenti per anno |
| GET | `/api/insights/dormant?months=6` | contatti con cui non scrivi da N mesi |
| GET | `/api/insights/never-contacted` | collegamenti mai contattati |
| GET | `/api/insights/top-companies` | aziende con più contatti |
| GET | `/api/insights/pending-invitations` | inviti inviati non ancora accettati |
| GET | `/api/insights/job-changes?days=365` | cambi di azienda rilevati |

## Deploy su VPS

1. Copia il repository sulla VPS, crea `.env` con `POSTGRES_PASSWORD` robusta e **`CRM_API_KEY` obbligatoria**
   (es. `openssl rand -hex 32`). Con la chiave impostata, tutte le rotte `/api/*` richiedono l'header `X-Api-Key`.
2. `docker compose up -d --build`
3. Metti davanti un reverse proxy con HTTPS. Esempio con Caddy (certificato automatico):
   ```
   crm.tuodominio.it {
       reverse_proxy localhost:5080
   }
   ```
4. **Non esporre la porta 5432**: rimuovi la sezione `ports` del servizio `db` dal `docker-compose.yml`
   e chiudi 5080 sul firewall, lasciando aperte solo 80/443.
5. Nel client desktop imposta URL `https://crm.tuodominio.it` e la stessa API key.

Backup del database:

```bash
docker compose exec db pg_dump -U crm crm > backup-$(date +%F).sql
```

## Note

- Le versioni dei pacchetti sono gestite centralmente in `Directory.Packages.props` (Central Package Management).
  Gli adattamenti fatti per Refit 17, CsvHelper 34 e Avalonia 12 sono descritti in [BUILD-FIXES.md](BUILD-FIXES.md).
- Il client desktop usa Refit 17 senza reflection: ogni nuovo tipo di ritorno o `[Body]` aggiunto a `ICrmApi`
  va registrato in `src/Crm.Desktop/Services/CrmJsonContext.cs`, altrimenti la chiamata fallisce con "Errore API 200".
- L'API key nel client desktop è salvata in chiaro in `settings.json` nella cartella dati dell'utente.
- Le date degli inviti non indicano il fuso orario e vengono trattate come UTC.
- Sono dati personali di terzi (GDPR): tienili per uso personale/professionale, proteggi server e backup.
