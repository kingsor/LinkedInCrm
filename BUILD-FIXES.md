# Correzioni alla build (30/11/2026)

Problemi della prima `dotnet build LinkedInCrm.slnx` e dei primi test di API e app desktop, con le
soluzioni adottate (sezioni 1–4). Seguono le sistemazioni del repository: `.gitignore`, cartella
delle migrazioni, `dotnet-ef` e documentazione (sezioni 5–7).

## Situazione iniziale

La build falliva con **2 errori**, entrambi dovuti ai pacchetti in `Directory.Packages.props`:
Refit 17.0.0 e CsvHelper 34.1.0 hanno API diverse da quelle usate nel codice.

```
LinkedInCsvParser.cs(3,17): error CS0234: The type or namespace name 'Configuration'
    does not exist in the namespace 'CsvHelper'
CrmApiProvider.cs(42,28): error CS0117: 'RestService' does not contain a definition for 'For'
```

Una volta corretti gli errori sono comparsi anche **10 avvisi** di Avalonia (`AVLN5001`).

Le nuove API sono state ricavate dalla documentazione XML dei pacchetti nella cache NuGet
(`~/.nuget/packages/refit/17.0.0` e `~/.nuget/packages/csvhelper/34.1.0`).

## 1. Refit 17: `RestService.For` rimosso

**File:** `src/Crm.Desktop/Services/CrmApiProvider.cs`

In Refit 17 il client si crea dall'implementazione generata in fase di compilazione, senza
reflection.

```diff
-        return RestService.For<ICrmApi>(http, new RefitSettings
+        // Refit 17: il client è generato a compile time (RestService.For non esiste più).
+        return RestService.ForGenerated<ICrmApi>(http, new RefitSettings
```

Il resto della configurazione non cambia: `SystemTextJsonContentSerializer` con
`JsonStringEnumConverter` e `ApiKeyHandler` per l'header `X-Api-Key`.

**Verifica:** `ForGenerated` lancia `InvalidOperationException` a runtime se manca
l'implementazione generata. Compilando con `-p:EmitCompilerGeneratedFiles=true` si vede che il
generatore crea davvero
`obj/Debug/net10.0/generated/InterfaceStubGeneratorV2/.../ICrmApi.g.cs`.

## 2. CsvHelper 34: riscrittura dell'API

**File:** `src/Crm.Infrastructure/Import/LinkedInCsvParser.cs`

CsvHelper 34 è una riscrittura: legge l'input come UTF-8 con istruzioni SIMD. `CsvConfiguration`,
`HeaderRecord`, `Parser.Count` e `GetField` non esistono più.

| Prima (CsvHelper ≤ 33) | Ora (CsvHelper 34) |
|---|---|
| `new CsvConfiguration(CultureInfo.InvariantCulture) { ... }` | `new CsvReaderOptions { ... }` |
| `new CsvReader(new StringReader(text), config)` | `CsvReader.FromText(text, options)` |
| `csv.Read(); csv.ReadHeader();` | intestazione letta automaticamente al primo `Read()` |
| `MissingFieldFound = null` | default `MissingField = ReturnEmpty` |
| `BadDataFound = null` | default `MalformedData = Recover` |
| `DetectColumnCountChanges = false` | default `FieldCountMismatch = Allow` |
| `HeaderValidated = null` | non più necessario |
| `TrimOptions = TrimOptions.Trim` | `TrimWhitespace = true` |
| ricerca manuale in `HeaderRecord` (senza distinzione maiuscole, con trim) | `csv.TryGetFieldIndex(name, out idx)`: prima il confronto esatto, poi ignorando maiuscole e spazi |
| `csv.GetField(idx)` | `csv.GetString(idx)` |

Il nuovo codice degli helper:

```csharp
// CsvHelper 34: i default sono già tolleranti (MalformedData = Recover,
// FieldCountMismatch = Allow, MissingField = ReturnEmpty). L'intestazione
// viene letta automaticamente al primo Read().
private static readonly CsvReaderOptions Options = new()
{
    HasHeader = true,
    TrimWhitespace = true
};

private static CsvReader Open(string text) => CsvReader.FromText(text, Options);

private static string? Get(CsvReader csv, params string[] names)
{
    foreach (var name in names)
    {
        // Confronto esatto, poi senza distinzione maiuscole/spazi.
        if (csv.TryGetFieldIndex(name, out var idx))
        {
            var value = csv.GetString(idx);
            return string.IsNullOrWhiteSpace(value) ? null : value.Trim();
        }
    }
    return null;
}
```

È stata rimossa anche la `using CsvHelper.Configuration;`. I metodi `ParseConnections`,
`ParseMessages`, `ParseInvitations` e `SkipToHeader` non cambiano.

## 3. Avalonia 12: `Watermark` obsoleto

**File:** `src/Crm.Desktop/Views/CompaniesView.axaml`, `ContactsView.axaml`, `SettingsView.axaml`

Le 10 occorrenze di `TextBox.Watermark` sono diventate `PlaceholderText`, come richiede l'avviso
`AVLN5001`.

## Risultato della build

```
dotnet build LinkedInCrm.slnx
Build succeeded.
    0 Warning(s)
    0 Error(s)
```

## 4. Refit 17: "Errore API 200" su tutte le chiamate del desktop (runtime)

**Sintomo.** Con API e app desktop avviate, nessuna pagina mostrava dati. Al loro posto compariva
un messaggio come questo, nella pagina "Import LinkedIn":

```
Errore API 200: [{"id":"01a22d63-...","startedAt":"2026-11-30T16:56:32.634408+00:00",
"source":"Complete_LinkedInDataExport_07-28-2026.zip.zip","contactsCreated":2179,...}]
```

L'API rispondeva correttamente: i dati erano visibili anche dal database e da Scalar.

**Causa.** Refit 17 non usa più la serializzazione JSON via reflection, che ora sta nel pacchetto
separato `Refit.Reflection` (non referenziato). Il client era stato creato con
`new SystemTextJsonContentSerializer(JsonOptions)`, cioè con opzioni senza metadati generati, e ogni
deserializzazione lanciava `NotSupportedException`. Refit la trasformava in un'`ApiException` con lo
stato HTTP della risposta (200). `ViewModelBase.RunSafeAsync` la mostrava come "Errore API 200"
seguita dal corpo della risposta. Il problema colpiva tutte le chiamate che restituiscono dati.

**Correzione.** I metadati JSON vengono generati in fase di compilazione con un `JsonSerializerContext`.

Nuovo file `src/Crm.Desktop/Services/CrmJsonContext.cs`:

```csharp
[JsonSourceGenerationOptions(JsonSerializerDefaults.Web, UseStringEnumConverter = true)]
// Risposte
[JsonSerializable(typeof(HealthDto))]
[JsonSerializable(typeof(PagedResult<ContactListItemDto>))]
[JsonSerializable(typeof(ContactDetailDto))]
[JsonSerializable(typeof(List<InteractionDto>))]
// ... tutti gli altri tipi di ritorno di ICrmApi ...
// Body delle richieste
[JsonSerializable(typeof(ContactUpsertDto))]
[JsonSerializable(typeof(CreateInteractionDto))]
[JsonSerializable(typeof(TagCreateDto))]
[JsonSerializable(typeof(List<Guid>))]
internal sealed partial class CrmJsonContext : JsonSerializerContext;
```

Le convenzioni restano quelle di prima: camelCase (default Web) ed enum come stringhe. I tipi
annidati (es. `InteractionStatsDto`, `YearCountDto`) sono inclusi automaticamente.

In `src/Crm.Desktop/Services/CrmApiProvider.cs`:

```diff
-    public static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web)
-    {
-        Converters = { new JsonStringEnumConverter() }
-    };
 ...
-        return RestService.ForGenerated<ICrmApi>(http, new RefitSettings
-        {
-            ContentSerializer = new SystemTextJsonContentSerializer(JsonOptions)
-        });
+        // Refit 17: client e metadati JSON sono generati a compile time (niente reflection).
+        // Le opzioni (camelCase, enum come stringhe) vengono da CrmJsonContext.
+        return RestService.ForGenerated<ICrmApi>(http, CrmJsonContext.Default);
```

**Regola da qui in avanti** (riportata anche in `CLAUDE.md`): ogni nuovo tipo di ritorno o
`[Body]` aggiunto a `ICrmApi` va registrato con `[JsonSerializable(...)]` in `CrmJsonContext`.
Altrimenti la chiamata fallisce di nuovo con "Errore API 200".

**Verifica.** Un piccolo programma di prova ha usato lo stesso `CrmApiProvider` dell'app contro
l'API in esecuzione. Queste chiamate deserializzano correttamente:

| Chiamata | Esito |
|---|---|
| `GetImportRunsAsync` | 1 import (`Complete_LinkedInDataExport_07-28-2026.zip.zip`) |
| `GetContactsAsync` | 2179 contatti |
| `GetSummaryAsync` | totali e collegamenti per anno |
| `GetCompaniesAsync` | 1477 aziende |
| `GetInteractionsAsync` | interazioni con enum `Message` letto correttamente |
| `HealthAsync` | `ok`, database raggiungibile |

**Nota:** se la build del desktop fallisce con `MSB3027` ("file is locked by LinkedInCrm"), l'app è
ancora aperta. Chiudila prima di ricompilare.

## 5. `.gitignore` per Visual Studio, VS Code e Rider

**File:** `.gitignore`

Il file aveva solo `bin/`, `obj/`, `.vs/`, `.idea/`, `*.user` e `.env`. È stato riscritto in sezioni,
mantenendo quelle righe e aggiungendo le seguenti:

| Sezione | Righe aggiunte (principali) |
|---|---|
| Build .NET | `[Dd]ebug/`, `[Rr]elease/`, `x64/`, `x86/`, `[Aa]rm64/`, `artifacts/`, `publish/`, `*.nupkg`, `*.snupkg` |
| Visual Studio 2022/2026 | `*.suo`, `*.rsuser`, `*.userosscache`, `*.sln.docstates`, `*.userprefs`, `*.pdb`, `*.tlog`, `ipch/`, report di upgrade |
| JetBrains Rider | `*.sln.iml`, `*.DotSettings.user`, `_ReSharper*/` |
| VS Code | `.vscode/*` (ma `settings.json`, `tasks.json`, `launch.json`, `extensions.json` restano versionabili), `*.code-workspace`, `.history/` |
| Test e copertura | `[Tt]est[Rr]esult*/`, `*.trx`, file di coverage |
| Log e temporanei | `*.log`, `*.tmp`, `*.swp`, `*~` |
| Sistema operativo | `.DS_Store`, `Thumbs.db`, `Desktop.ini`, `$RECYCLE.BIN/` |
| Segreti | `.env.*` con eccezione `!.env.example`, `appsettings.*.local.json`, `.claude/settings.local.json` |
| Backup | `backup-*.sql` (i dump creati con il comando `pg_dump` del README) |

**Verifica:** è stato usato un repository git temporaneo, fuori dalla cartella del progetto. Tutti i
sorgenti, la configurazione e le migrazioni risultano versionati. Fuori da `bin/`, `obj/` e `.vs/`
vengono ignorati solo i file utente di Visual Studio: `LinkedInCrm.slnLaunch.user` (profili di avvio
multiplo della `.slnx`) e i due `*.csproj.user`.

## 6. Migrazione spostata in `Persistence/Migrations`

**Problema.** La migrazione `InitialCreate` era stata creata in `src/Crm.Infrastructure/Migrations`
(namespace `Crm.Infrastructure.Migrations`), probabilmente da Visual Studio senza `--output-dir`.
Lo script `add-migration`, il README e `CLAUDE.md` indicano invece
`src/Crm.Infrastructure/Persistence/Migrations`. La migrazione successiva creata con lo script
sarebbe finita in una cartella diversa, separata dallo snapshot del modello.

**Correzione:**
- `20261130142131_InitialCreate.cs`, `20261130142131_InitialCreate.Designer.cs` e
  `CrmDbContextModelSnapshot.cs` sono stati spostati in `src/Crm.Infrastructure/Persistence/Migrations`.
  La vecchia cartella, rimasta vuota, è stata eliminata.
- Il namespace è passato da `Crm.Infrastructure.Migrations` a
  `Crm.Infrastructure.Persistence.Migrations`, lo stesso che genera lo script.

Cambiare il namespace non ha effetti sul database. EF riconosce le migrazioni già applicate dall'ID
nell'attributo `[Migration("20261130142131_InitialCreate")]`, salvato in `__EFMigrationsHistory`,
non dal namespace della classe.

**Verifica:**
- `dotnet ef migrations list` mostra `20261130142131_InitialCreate` senza "(Pending)", quindi la
  migrazione risulta ancora applicata.
- `dotnet ef migrations has-pending-model-changes` risponde "No changes have been made to the model
  since the last migration".

## 7. `dotnet-ef` aggiornato e documentazione allineata

**`dotnet-ef`** (`.config/dotnet-tools.json`): la versione è passata da `10.0.0` a `10.0.15`, la
stessa di EF Core in `Directory.Packages.props`. Prima ogni comando `dotnet ef` stampava:

```
The Entity Framework tools version '10.0.0' is older than that of the runtime '10.0.15'.
```

Dopo `dotnet tool restore`, `dotnet ef migrations list` gira senza avvisi.

**`README.md`:**
- La sezione "1. Primo avvio: crea la migrazione iniziale" è diventata **"1. Database e migrazioni"**.
  Ora spiega che `InitialCreate` è già nel repository e viene applicata all'avvio dell'API. Gli esempi
  dello script usano `NomeMigrazione`. C'è anche l'avviso di creare le migrazioni sempre con lo script.
- Dalle **Note** sono state tolte due frasi superate ("codice mai compilato" e "pacchetti da
  allineare"). Al loro posto c'è un link a questo file, più la regola su `CrmJsonContext` per i nuovi
  tipi di `ICrmApi`.

**`CLAUDE.md`:**
- Le migrazioni vanno create sempre con lo script, nel namespace `Crm.Infrastructure.Persistence.Migrations`.
- La nota sul "codice mai compilato" è stata sostituita da un rimando a questo file.
- Aggiunta la regola su `CrmJsonContext` (vedi sezione 4).

## Cose ancora da verificare

- **Le chiamate che inviano dati non sono state provate**: creare e modificare contatti, tag,
  interazioni e l'upload dell'import. Il body passa dallo stesso `CrmJsonContext`, quindi
  dovrebbero funzionare.
- **L'import con CsvHelper 34** resta il punto più a rischio, perché la libreria legge i file in un
  modo nuovo. Il primo import ha prodotto 2179 contatti e 4172 interazioni: controlla che i conteggi
  (collegamenti, messaggi, inviti) e gli eventuali avvisi siano plausibili rispetto al tuo export.
