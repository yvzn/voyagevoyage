# VoyageVoyage

A travel and expense management assistant for recurring professional trips. It streamlines the full workflow from trip planning and calendar visibility to receipt collection, expense declaration, and fiscal calculations.

## Stack

| Layer | Technology |
|---|---|
| Front end | Angular 22, Tailwind CSS, Flowbite, NgRx, ngx-translate |
| Backend | ASP.NET Core Web API (.NET 10) |
| Background jobs | Azure Functions isolated worker (.NET 10, Functions v4) |
| Receipt OCR | Azure Functions isolated worker + Tesseract (local OCR, Windows only) |
| Storage | PostgreSQL (metadata) + Azure Storage (files/receipts) |

## Project structure

```
front/      Angular application
server/     ASP.NET Core Web API
batch/      Azure Functions (scheduled jobs)
sync/       Azure Functions (calendar ICS subscription feed)
ocr/        Azure Functions (meal receipt OCR with Tesseract, Windows only, opt-in)
docs/       Functional and technical documentation
db/         Scripts and data for local database emulator / storage emulator
```

## Prerequisites

- [Node.js](https://nodejs.org/) 24 or later
- [.NET SDK](https://dotnet.microsoft.com/download) 10 or later
- A development PostgreSQL database (locally installed or provided by Docker via Aspire)
- Azure Functions Core Tools (for running `batch/` and `sync/src/` locally)
- Azure Storage emulator (locally installed or provided by Docker via Aspire) configured with `UseDevelopmentStorage=true`

### Aspire AppHost

Install the [Aspire CLI](https://aspire.dev/get-started/install-cli/), prepare the
Functions local settings below, and run from `apphost/`:

```bash
cd apphost
aspire run
```

By default, Aspire runs the locally installed PostgreSQL and the npm-based Azurite
emulator from `db/`. PostgreSQL commands (`pg_ctl` and `postgres`) must be on
`PATH`; the PostgreSQL data directory is initialized on first run.

Alternatively, start Docker and opt in to Aspire-managed containers:

```bash
cd apphost
VOYAGEVOYAGE_INFRA=docker aspire run
```

In PowerShell, set `$env:VOYAGEVOYAGE_INFRA = "docker"` before running `aspire run`;
remove it or set it to `local` to return to the default. Both modes use ports 5432
and 10000–10002, so stop any existing PostgreSQL or Azurite services using those
ports first. Docker mode uses the development settings from the example files
(`postgres` / `changeme`, database `postgres`, and `UseDevelopmentStorage=true`).
If your local settings differ, adjust them for Docker mode. These are development-only
credentials; do not expose the container ports to untrusted networks.

Both AppHost modes use `db/storage/pgdata` and `db/storage/data`. Stop one mode
before starting the other; never access the same data directory
from two running instances. Docker mode requires a non-root AppHost user on Unix and
runs the containers with that user's UID and GID to preserve file ownership. Existing
directories must be writable by that user.

The Docker PostgreSQL image uses version 17 and glibc. A local PostgreSQL installation
must use the same major version, a compatible locale (`en_US.UTF-8` for a newly
initialized directory), and compatible platform libraries to share its data directory.
Different OS or libc versions can change collation behavior; back up the database
before switching and follow PostgreSQL's collation-version guidance if it reports a
mismatch. Docker environment variables only initialize an empty PostgreSQL directory;
existing users and passwords are not changed. The previous AppHost Docker named volumes
are not migrated automatically.

The separate Docker Compose setup also mounts these paths, but uses an Alpine
PostgreSQL image and different container user handling; it is not guaranteed to be
compatible with the shared AppHost data.

### Receipt OCR (opt-in)

The `ocr/` function app is **not** started by default. It uses Tesseract native
libraries shipped for Windows (`win-x64`) only, so it cannot run on Linux or macOS
(including AppHost Docker mode on those hosts). To start it with the AppHost on
Windows, copy `ocr/src/VoyageOcr.Functions/local.settings.sample.json` to
`local.settings.json` in the same folder, then set `VOYAGEVOYAGE_OCR` to `1`
(or `true`):

```powershell
$env:VOYAGEVOYAGE_OCR = "1"
aspire run
```

When the OCR is started this way, the AppHost also sets `Ocr__BaseUrl`
(`http://localhost:7138/api`) on the server, which turns on the receipt cross-checks; the
server adds each endpoint path (`receipts/meal`, `receipts/train`, `receipts/hotel`) to it. Meal: after a PNG/JPEG receipt is added to
a meal expense, the server reads it and, if the date or amount read with high confidence
(per-user "Reading confidence" on the settings page, default 80%) differs from the expense, the expense page shows
the difference and asks the user to check. The receipt is always saved; OCR errors or
timeouts (`Ocr:TimeoutSeconds`) are ignored.

Train: the same for a PDF receipt added to a train expense (SNCF Connect "Justificatif d'achat", read from the PDF text layer, so no confidence
threshold). A receipt can hold several journeys: the expense matches if its date is the
outbound or return date of one journey and its amount is that journey's price, or if its
date is any journey date and its amount is the order total. Otherwise the warning shows
the closest journey. Journey prices are ignored when the receipt needs review (prices that
cannot be attributed or do not add up to the total).

Hotel: the same for a PDF receipt added to a hotel expense (hotel invoice or booking site
receipt such as Expedia or Hotels.com, read from the PDF text layer, so no confidence
threshold). The expense date matches any day from check-in to check-out (both included),
and its amount is compared with the receipt total incl. taxes (tourist tax paid on site
included). Otherwise the warning shows the check-in date and the total.

To use a deployed OCR function instead (any OS, no local Tesseract), leave
`VOYAGEVOYAGE_OCR` unset and point the AppHost at it:

```powershell
$env:VOYAGEVOYAGE_OCR_URL = "https://<ocr-app>.azurewebsites.net/api"
$env:VOYAGEVOYAGE_OCR_KEY = "<function key>"
aspire run
```

In Azure, `azure-pipelines.yml` sets `Ocr__BaseUrl` and `Ocr__FunctionKey` on the server
App Service from the `ocrBaseUrl` and `ocrFunctionKey` variables of the
`voyagevoyage-deployment` group (mark the key as secret). An empty or undefined base URL
turns every OCR check off.

The function listens on port 7138 (`POST /api/receipts/meal`, `POST /api/receipts/train`, `POST /api/receipts/hotel`). Setting the
variable on a non-Windows host makes the AppHost fail with an explicit error.
Standalone: `dotnet test ocr/VoyageOcr.slnx`, or `func start` from
`ocr/src/VoyageOcr.Functions/` (use `func start --port 7138` to match the `.http` file; plain `func start` uses 7071). The deployment
pipeline is `azure-pipelines-ocr.yml` (Windows Function App, `ocrFunctionAppName`
in the `voyagevoyage-deployment` variable group).

## Build & run

**Frontend**

```bash
cd front
npm ci
npm run build   # production build
npm start       # dev server on http://localhost:4200
```

**Backend**

Ensure the Azure Storage emulator and the PostgreSQL database are running before starting the server, as it depends on them for data storage.

```bash
cd server/VoyageVoyage.Server
dotnet restore
dotnet build -c Release
dotnet run
```

**Azure Functions local settings (`batch/` and `sync/src/`)**

Both function apps need a git-ignored `local.settings.json` to start locally (otherwise the
Functions host fails with "Worker runtime cannot be 'None'", including under the Aspire apphost).
Copy the example next to each project and adjust it if needed:

```bash
cp batch/local.settings.json.example batch/local.settings.json
cp sync/src/local.settings.json.example sync/src/local.settings.json
```

The sync function needs Azure Storage but no PostgreSQL connection. The server still
uses PostgreSQL to manage subscription tokens and calendar exports.

Build and test the sync solution with `dotnet build sync/sync.slnx` and
`dotnet test sync/sync.slnx`. Run the function locally with `func start` from `sync/src/`.

**Calendar feed deployment:** Existing subscription URLs use the same tokens, but
their blobs must be moved manually from the SHA-256 hash of the user ID to the
SHA-256 hash of the token (lowercase hexadecimal, UTF-8 input, with `.ics` appended)
in the private `calendars` container. Pause calendar writes and token regeneration
while migrating and deploying the server and sync function together; otherwise old
and new deployments use incompatible blob names. Remove old user-keyed blobs once
the migration is complete. Treat tokens as secrets during the migration.
Calendar writes and token regeneration are serialized per user through PostgreSQL.
Storage and database operations cannot commit atomically: after a failed or
interrupted regeneration, retry regeneration if the existing feed is unavailable.
Calendar clients may retain previously downloaded data in their caches.

The PostgreSQL calendar-lock integration test is opt-in. Set `CALENDAR_TEST_POSTGRES`
to a test PostgreSQL connection string before running `dotnet test` in `server/`.

**Batch (Azure Functions)**

Ensure the Azure Storage emulator and the PostgreSQL database are running before starting the server, as it depends on them for data storage.

```bash
cd batch
dotnet restore
dotnet build -c Release
func start
```

The batch jobs are HTTP POST endpoints protected by Azure Functions keys:
`/api/DetectTripAnomalies`, `/api/ImportPublicHolidays`, and `/api/ImportSchoolHolidays`.
They no longer run automatically when the local host starts. Azure Functions Core Tools
disables key authorization locally by default.

Create an Azure DevOps pipeline from `azure-pipelines-batch-schedule.yml` on `main` and
authorize the `voyagevoyage-deployment` variable group. Set `functionAppUrl` to the
HTTPS base URL of the deployed function app and `functionAppKey` to a **secret** host
key that can invoke all three functions. Rotate the pipeline secret when the host key
changes. The pipeline invokes all three jobs at 00:00 UTC on the first of each month.
A manual run also invokes all three.
Scheduled runs must be enabled in Azure DevOps; deploying the function app alone does
not create the pipeline. Remove any UI-defined schedules, which override YAML schedules.
Coordinate enabling the pipeline with deployment to avoid missed or duplicate runs
during the transition. HTTP invocations do not have the timer trigger's singleton
lock, so avoid overlapping manual and scheduled runs.

Calls wait for completion and fail the pipeline on an HTTP error or timeout. Azure
Functions HTTP responses are subject to the platform's approximately 230-second
load-balancer timeout; a timed-out job may still be running, so check function logs
before manually retrying.

## Documentation

- [Functional documentation](docs/FUNCTIONAL_DOCUMENTATION.md)
- [Tech stack & developer onboarding](docs/TECH_STACK.md)
- [UX guidelines & accessibility](docs/UX_GUIDELINES.md)
