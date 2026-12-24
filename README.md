# Employee Visa Management System

Employee Visa Management System (VMS) is an internal HR application for maintaining employee permit records, monitoring expiry dates, reviewing Google Sheets changes, and keeping an audit trail. It provides a React web client and a .NET API backed by PostgreSQL.

## Contents

- [Capabilities](#capabilities)
- [Technology](#technology)
- [Architecture](#architecture)
- [Database and migrations](#database-and-migrations)
- [Authentication and security](#authentication-and-security)
- [Business workflows](#business-workflows)
- [Frontend](#frontend)
- [Repository layout](#repository-layout)
- [Local development](#local-development)
- [Testing](#testing)
- [Deployment](#deployment)
- [Troubleshooting](#troubleshooting)
- [Important dependencies](#important-dependencies)

## Capabilities

- Create, search, update, archive, restore, and export employee permit records.
- Show dashboard counts for permits expiring in 1–14, 15–30, and 31–60 days.
- Compare Google Sheets rows with employee records and stage changes for review.
- Preview and apply selected initial import rows from the configured sheet.
- Send consolidated permit-expiry email reminders and in-app notifications.
- Track delivery attempts, failures, leases, and sent notification history.
- Review audit history for employee and sheet-proposal decisions.
- Manage user account status and roles (Admin HR users only).

## Technology

| Area | Technology | Use in this project |
|---|---|---|
| Backend | .NET 9, ASP.NET Core, C# | Web API, hosted services, dependency injection, and HTTP pipeline. |
| Application | MediatR and CQRS-style requests | Commands and queries are dispatched to handlers in the Application project. |
| Persistence | Entity Framework Core 9 and Npgsql | Maps the model and migrations to PostgreSQL. |
| Identity | ASP.NET Core Identity, JWT bearer authentication | User/password and role management, short-lived access tokens, refresh-token workflow. |
| Frontend | React 19, TypeScript, Vite | Single-page application built into static assets. |
| Integrations | Google Sheets API, MailKit, ClosedXML | Read/write configured worksheet, send SMTP mail, and create Excel exports. |
| Hosting | Docker, Railway, PostgreSQL/Supabase | Dockerfile builds and hosts the API and frontend assets together. Hosting values are deployment configuration, not hard-coded application dependencies. |

The backend targets `net9.0`. The frontend does not use a component framework; its shared UI is implemented in `frontend/src/App.tsx`, `App.css`, and `index.css`.

## Architecture

The solution is divided into five projects:

- **API** — ASP.NET Core controllers, authentication setup, middleware, dependency registrations, hosting, static-file serving, and health endpoint.
- **Application** — MediatR request/handler pairs, DTOs, interfaces, and application workflows.
- **Domain** — employee, notification, audit, refresh-token and sheet-sync entities plus domain enums and expiry resolvers.
- **Infrastructure** — EF Core context/configuration/migrations, repositories, Identity integration, Google Sheets and SMTP adapters, export service, and hosted services.
- **Shared** — `Result<T>`, `ApiResponse<T>`, and shared pagination response types.

### Request flow and CQRS

CQRS means Command Query Responsibility Segregation: commands request a state change; queries retrieve data. In this codebase, MediatR dispatches both kinds of request to handlers. For example, `CreateEmployeeCommand` is handled by `CreateEmployeeCommandHandler`, while `GetEmployeeDashboardSummaryQuery` is handled by `GetEmployeeDashboardSummaryQueryHandler`. Handlers use application interfaces such as `IEmployeeRepository`; Infrastructure supplies their implementations.

```mermaid
flowchart LR
  UI[React client] --> C[API controller]
  C --> M[MediatR]
  M --> H[Application handler]
  H --> I[Repository or service interface]
  I --> R[Infrastructure implementation]
  R --> EF[ApplicationDbContext / EF Core]
  EF --> DB[(PostgreSQL)]
```

The API registers MediatR handlers from the Application assembly and registers repositories and services as scoped dependencies in `src/EmployeeVisaManagement.Api/Program.cs`. `OperationLoggingBehavior<TRequest,TResponse>` is registered as a MediatR pipeline behavior.

Application handlers return `Result<T>` (`IsSuccess`, `Value`, and `Errors`). Controllers map those outcomes to HTTP status codes and the shared `ApiResponse<T>` shape (`IsSuccess`, `Message`, `Data`, and `Errors`). Some endpoints, such as notification read-state changes and file exports, return `NoContent` or file responses as appropriate.

Paged endpoints use `PaginatedResponse<T>`, which contains `Data`, `Page`, `PageSize`, `TotalCount`, and calculated `TotalPages`/previous-next flags.

## Database and migrations

`ApplicationDbContext` inherits from `IdentityDbContext<ApplicationUser, IdentityRole, string>`. It configures Identity under the `identity` schema and application tables under `public`; entity configuration classes are applied from the Infrastructure assembly. Important sets include:

- `Employees` — permit details, employee identifier, audit metadata, and archive fields. An EF query filter excludes archived records by default.
- Identity user, role, and refresh-token tables — user accounts and authentication state.
- `Notifications` — in-app message, deduplication key, read state, and persisted email delivery state.
- `EmployeeSheetProposals` and `EmployeeSheetSyncRuns` — staged sheet changes and run history.
- `AuditLogs` — actor, action, entity, timestamp, and optional JSON change data.

Notifications and refresh tokens reference Identity users and cascade when a user is deleted. Sync runs, proposals, audit actors, and proposal reviewers use user foreign keys with restrictive delete behavior where configured. A proposal may also reference an employee record with restrictive delete behavior. Audit entity IDs are stored as strings rather than a polymorphic foreign key.

Employee IDs are generated by the PostgreSQL `public.EmployeeIdSequence` as `HGL` followed by a number when no ID is supplied. The employee repository serializes generation/sequence repair with a PostgreSQL advisory lock and checks the unique employee ID constraint.

EF migrations are compiled into the Infrastructure assembly. The EF CLI discovers all 14 migrations in this assembly, including the two older migrations in `Data/Migrations` (`AddApplicationUserFullName` and `MakePermitExpiryDateNullable`). Later migrations are in `Migrations`. `Data/Migrations` is not a second migration system; those two migrations remain part of the same assembly migration history and must not be deleted. The CLI listing shows available migrations, not which ones are applied to a particular database. **Create future migrations in `Migrations`** to keep new work in the current folder.

The API calls `Database.MigrateAsync()` during startup before role seeding. This means the API database identity must have permission to create/alter schema objects when migrations are pending. The configured deployment uses this startup behavior; use a deliberate release and database permission policy, and do not assume the application has a separate migration job. Do not reset or recreate a shared database to apply migrations.

The installed EF Core and EF Core Design packages resolve to **9.0.23** (the project files request `9.*`). Install the matching EF CLI if needed. Before running EF commands, provide your own local database connection privately. The design-time context factory loads the API JSON settings and process environment variables; it does not load User Secrets. Run commands from the **repository root**:

```powershell
# Optional, if dotnet-ef is not already installed:
dotnet tool install --global dotnet-ef --version 9.0.23

dotnet ef migrations add DescribeChange --project .\src\EmployeeVisaManagement.Infrastructure\EmployeeVisaManagement.Infrastructure.csproj --startup-project .\src\EmployeeVisaManagement.Api\EmployeeVisaManagement.Api.csproj --output-dir Migrations
dotnet ef database update --project .\src\EmployeeVisaManagement.Infrastructure\EmployeeVisaManagement.Infrastructure.csproj --startup-project .\src\EmployeeVisaManagement.Api\EmployeeVisaManagement.Api.csproj
dotnet ef migrations list --project .\src\EmployeeVisaManagement.Infrastructure\EmployeeVisaManagement.Infrastructure.csproj --startup-project .\src\EmployeeVisaManagement.Api\EmployeeVisaManagement.Api.csproj --no-connect
```

The CLI command above generates new migration files under `src/EmployeeVisaManagement.Infrastructure/Migrations`. Prefer applying migrations to a local development database. The API also applies pending migrations on startup, so starting the API is sufficient for a configured local database.

## Authentication and security

- ASP.NET Core Identity stores users and roles. The role names are `Admin HR`, `HR`, and `Pending Approval`.
- Registration is rate limited by a per-client-IP sliding window (five requests per 15 minutes) and new accounts await Admin HR approval.
- An administrator bootstrap setting can identify the initial Admin HR user; when no primary Admin HR exists, the configured first user is made primary. Keep user IDs and sensitive environment-specific values in developer- or host-specific private configuration.
- Login returns a JWT access token and sets a refresh token in an HTTP-only cookie. The refresh token is stored hashed in the database; logout revokes the refresh-token record and removes the cookie.
- Refresh hashes and looks up the cookie token, checks its expiry/revocation and the user's approved/active state, then rotates it and issues another access token. Refresh tokens last seven days; access-token lifetime is controlled by private application settings.
- Access tokens carry the user security stamp. The bearer validation checks it against the current Identity user, allowing security-stamp changes to invalidate access tokens. Token validation checks issuer, audience, signature, and lifetime with zero clock skew.
- Refresh-token cookie security and SameSite behavior vary between Development and non-Development environments. CORS origins are configured explicitly outside Development.
- Password-reset tokens use ASP.NET Core Data Protection and expire after 15 minutes. Outside Development, startup requires a configured persistent key-ring directory; use protected persistent storage for deployments.
- The API’s exception handler returns a generic error and trace ID rather than an exception payload. HTTPS redirection, forwarded-header handling, structured request logs, and a database health endpoint are configured in the API pipeline.

### Configuration reference

The API needs these settings for database access and authentication. Values below are placeholders; replace them with settings for your own local database and token issuer. The JWT secret must be a long, random value, and the expiry is a positive number of minutes.

```json
{
  "ConnectionStrings": {
    "DefaultConnection": "Host=localhost;Port=5432;Database=<your_database>;Username=<your_user>;Password=<your_password>"
  },
  "Jwt": {
    "Secret": "<long-random-private-signing-secret>",
    "Issuer": "<your-api-issuer>",
    "Audience": "<your-client-audience>",
    "ExpiryMinutes": 60
  }
}
```

Optional settings and their behavior:

| Exact key | Required when | Purpose / default |
|---|---|---|
| `AdminHr:UserIds` | Optional bootstrap only | Array of existing Identity user IDs to grant Admin HR during seeding if no primary Admin HR already exists. |
| `Cors:AllowedOrigins` | Required for browser access outside Development | Array of exact frontend origins; Development defaults to `http://localhost:5173` when omitted. |
| `GoogleSheets:SpreadsheetId` | Using Google Sheets features | Spreadsheet ID. Required when the gateway is constructed. |
| `GoogleSheets:WorksheetName` | Optional | Worksheet tab name; defaults to `Sheet1`. |
| `EmailSettings:SmtpServer` | Sending email | SMTP host. Without it, delivery reports email as unconfigured. |
| `EmailSettings:Port` | Sending email | SMTP port; defaults to `587`. |
| `EmailSettings:UseSsl` | Optional | `true` selects implicit TLS; `false` selects STARTTLS (default). |
| `EmailSettings:UserName` | SMTP authentication only | SMTP account name. |
| `EmailSettings:Password` | SMTP authentication only | SMTP account password. |
| `EmailSettings:SenderEmail` | Sending email | Sender address; required for delivery. |
| `EmailSettings:SenderName` | Optional | Display name; defaults to `Employee Visa Management`. |
| `EmailSettings:WebsiteUrl` | Email links | Absolute HTTP or HTTPS frontend URL used in reminder and sheet email links; code currently has a default, but configure it for your own deployment. |
| `DataProtection:KeyRingPath` | Required outside Development | Writable persistent directory for Data Protection keys. |
| `ForwardedHeaders:KnownProxies` | Optional behind a proxy | Array of trusted proxy IP addresses; omitted values leave framework defaults. |

In local Development, the API project already has a User Secrets ID. Store private API values with `dotnet user-secrets` from the repository root (for example, `dotnet user-secrets set "ConnectionStrings:DefaultConnection" "<your-local-connection-string>" --project .\\src\\EmployeeVisaManagement.Api\\EmployeeVisaManagement.Api.csproj`). ASP.NET Core loads those secrets for the API in Development. Never commit passwords, signing secrets, service-account credentials, or personal user IDs. EF design-time commands are an exception: the current context factory does not load User Secrets, so provide the connection string to that command through a private process setting or another local configuration source it loads.

The Google Sheets gateway reads the service-account JSON document from the process environment variable `GOOGLE_SERVICE_ACCOUNT_JSON`; it does not read a credential file or use Application Default Credentials. For local use, set it privately in your process environment, and configure the spreadsheet ID and (optionally) worksheet name in API settings. The gateway requests the Sheets read/write scope, so share the spreadsheet with the service-account identity. The existing [Google Sheets setup guide](docs/google-sheets-setup.md) describes credential-file ADC setup and is outdated for the current gateway; follow the implementation described here. Deployment key-ring guidance is in [docs/password-reset-setup.md](docs/password-reset-setup.md).

For Railway, set API configuration in the service's private variables, using double underscores for nested keys (for example, `ConnectionStrings__DefaultConnection` and `Jwt__Secret`). Required settings are the database connection and all four JWT values. Add `Cors__AllowedOrigins__0` for the deployed frontend origin, SMTP settings if sending email, and `GoogleSheets__SpreadsheetId` plus `GOOGLE_SERVICE_ACCOUNT_JSON` if using Sheets. Add `EmailSettings__WebsiteUrl` for links in emails. Mount a persistent writable volume and set `DataProtection__KeyRingPath` to a directory on it; this is required outside Development. Do not copy local credentials into Railway or bake secrets into the image.

## Business workflows

### Employee management

HR and Admin HR users can create and update employee records, change renewal decisions, export the register, and archive or restore employees. The default query filter hides archived employees from normal register and dashboard queries. Archive operations retain records and record who/when; they are not hard deletes. Employee creation stores an audit record. When the request omits an employee ID, the repository uses the shared sequence and generated `HGL…` format.

### Permit status and expiry reminders

`PermitStatusResolver` treats a missing expiry date as **NotSet**. A permit is **Active** through its expiry date; only dates earlier than today are **Expired**. Dashboard upcoming ranges are inclusive: 1–14, 15–30, and 31–60 days. Notification events also include `expired-today` for day zero; negative day counts do not create further expiry reminders.

`VisaExpiryNotificationBackgroundService` performs an initial scan and then scans every 24 hours using the UTC date. For eligible employees, the notification service creates per-employee/per-recipient/per-expiry/per-event deduplication keys, then groups delivery by recipient and event. Existing sent history is retained. Pending and failed records can be claimed; a claim has a lease for crash recovery. Claiming is protected with a PostgreSQL advisory transaction lock. SMTP is performed outside the short claim transaction. Failures update status and count for retry; stale expiry records are superseded and excluded from future claims. SMTP acceptance cannot provide exactly-once delivery if the process stops before recording success.

Delivery status transitions are persisted on each notification: `Pending` is queued work, `Processing` is actively claimed under a lease, `Sent` records successful email delivery, `Failed` records a retryable delivery failure, and `Superseded` marks obsolete unsent expiry work that must not be retried. A changed expiry date may create a new deduplication key/cycle; previously sent records remain historical sent records.

Email configuration is under `EmailSettings`. The Admin HR-only `POST /api/v1/notifications/visa-expiry/scan-now` endpoint can trigger a scan manually. In-app notifications are user-scoped and support read/unread state.

### Google Sheets import and synchronization

The Google Sheets gateway constructs a service-account credential from `GOOGLE_SERVICE_ACCOUNT_JSON` and requests the Sheets API read/write scope. It reads configured worksheet values and writes generated employee IDs back to sheet cells. The service-account identity needs access to the configured spreadsheet. Keep the credential document outside tracked files and supply it through the API process environment. The checked-in [Google Sheets setup guide](docs/google-sheets-setup.md) describes a credential-file ADC setup that differs from the current gateway code path.

Initial import uses preview and apply endpoints. The preview exposes candidate rows and a snapshot hash; apply accepts selected rows or all rows and checks the snapshot to avoid applying a changed sheet unnoticed.

The sync workflow compares sheet rows with employees keyed by employee ID. Import preview detects duplicate sheet IDs (or duplicate identity keys for rows without an ID), invalid rows, existing IDs, and possible matches where an ID is absent. For an ID-less row, the import analyzer compares normalized name and permit type; a unique candidate is marked possible-existing, and multiple candidates are marked ambiguous. Applying selected/all rows requires the preview snapshot hash to still match the current sheet.

Scheduled sync stages modified employees, new candidates, unmatched IDs, invalid/duplicate rows, and employees missing from the sheet as proposals or run counts. Proposal keys and snapshot fingerprints support repeat detection and re-review when sheet/database data changes. Admin HR approves or rejects proposals; approval of a missing-employee proposal archives that record and writes an audit event. Admin HR or HR can resolve unmatched employee identities where allowed. Scheduled checking runs every 30 minutes after its initial timer wait; a manual check is also available.

### Audit history

Employee create/update/renewal-decision/archive/restore and sheet proposal decision/resolution handlers persist `AuditLog` rows. The audit API pages records and can filter by employee ID; Admin HR access is required. Change payloads are JSON where available and the UI formats before/after field differences for review.

## Frontend

The frontend is a React 19 and TypeScript single-page application. Route selection is handled in `App.tsx` using the browser History API for `/overview`, `/employees`, `/sheet`, `/notifications`, `/audit`, and `/users`, plus auth/reset paths. There is no separate routing package. API calls are centralized in `frontend/src/api.ts`; `VITE_API_BASE_URL` sets the API base URL and defaults to the relative path `api/v1` when unset. For local development, create `frontend/.env.local` (ignored by Git) with a URL including the API prefix, for example `VITE_API_BASE_URL=http://localhost:5170/api/v1`. The checked-in `.env.example` contains this local example. The access token is held in memory; refresh uses the API’s HTTP-only cookie.

Main screens include the overview/dashboard, employee register, sheet import/sync and proposal review, notifications, Admin HR audit history, and Admin HR user administration. Reusable view-level components and shared styles currently live in `App.tsx`, `App.css`, and `index.css`. Vite builds `frontend/dist`; the Dockerfile copies those assets into the API publish directory, where ASP.NET Core serves them.

## Repository layout

```text
.
├── EmployeeVisaManagement.sln
├── Dockerfile
├── docs/
│   ├── google-sheets-setup.md
│   └── password-reset-setup.md
├── frontend/
│   ├── src/                 # React app, API client, types and CSS
│   ├── public/              # Static public assets
│   ├── package.json
│   └── .env.example
├── src/
│   ├── EmployeeVisaManagement.Api/            # Controllers, host and middleware
│   ├── EmployeeVisaManagement.Application/    # CQRS handlers, DTOs, interfaces
│   ├── EmployeeVisaManagement.Domain/         # Entities, enums and resolvers
│   ├── EmployeeVisaManagement.Infrastructure/ # EF, repositories and integrations
│   └── EmployeeVisaManagement.Shared/         # Result and API response types
└── tests/
    └── EmployeeVisaManagement.Tests/          # xUnit unit and PostgreSQL tests
```

## Local development

### Prerequisites

- .NET 9 SDK.
- Node.js 22 and npm (the Docker build uses Node 22 and `npm ci`).
- PostgreSQL compatible with the Npgsql EF Core provider. The repository does not pin a PostgreSQL server major version. Use a dedicated local database for development and a separate disposable database for tests.
- Optional: a Google service-account JSON secret and test spreadsheet for sheet workflows; SMTP credentials for actual email delivery.

Clone the repository and restore backend dependencies:

```powershell
git clone <repository-url> EmployeeVisaManagement
Set-Location .\EmployeeVisaManagement
dotnet restore .\EmployeeVisaManagement.sln
```

Install PostgreSQL locally, create a database and database user for this project, and configure the API to connect to that database using your machine's private configuration or secret store. Use your own database name, credentials, and token-signing settings; do not copy settings from another developer or commit private values. The repository does not provide a shared development database.

The API launch profiles use `http://localhost:5170` (and HTTPS `https://localhost:7001`). If your API uses a different local address, update the frontend's private local API endpoint setting. The checked-in frontend example contains only public defaults.

Start the API and frontend in separate terminals. API startup applies pending migrations to the configured database:

```powershell
dotnet run --project .\src\EmployeeVisaManagement.Api\EmployeeVisaManagement.Api.csproj --launch-profile http
```

SMTP configuration is optional for ordinary local API startup. To send email, configure your own SMTP host, port, TLS mode, sender identity, and any required credentials in private local settings. The sender uses implicit TLS for the secure SMTP mode and STARTTLS otherwise. Google Sheets workflows similarly require your own service-account credential and spreadsheet access, kept outside tracked files.

```powershell
Set-Location .\frontend
npm ci
npm run dev
```

Open the Vite URL shown in the terminal (normally `http://localhost:5173`). To build production frontend assets:

```powershell
Set-Location .\frontend
npm run build
Set-Location ..
```

The API exposes `GET /health` for API/database connectivity. In Development, OpenAPI/Swagger and Scalar are configured by the API host.

## Testing

Tests use xUnit. Unit tests cover domain resolvers, handlers, authentication token lifetime, and audit formatting. PostgreSQL integration tests exercise transaction-sensitive employee ID generation, migration-backed notification flows, concurrency, retries, and range queries.

Configure the test process privately to use a **dedicated disposable local PostgreSQL database whose name ends in `_test`**. The `PostgreSqlFact` attribute skips these tests if a valid test database setting is absent. Integration setup applies EF migrations and deletes test rows from relevant application and Identity tables. Never point tests at staging, production, or a database containing data to retain.

The PostgreSQL fixture deletes rows from `AuditLogs`, `Notifications`, `EmployeeSheetProposals`, `EmployeeSheetSyncRuns`, `RefreshToken`, `Employees`, and `AspNetUsers` before each database test setup. The `_test` suffix check is only a guardrail; it does not prove a database is disposable. **Never use a staging or production database** for integration tests.

Run the backend test project from the repository root after configuring that disposable database privately:

```powershell
dotnet test .\tests\EmployeeVisaManagement.Tests\EmployeeVisaManagement.Tests.csproj --no-restore
```

To include build/restore as part of test execution, omit `--no-restore`. A passing test command that reports skipped PostgreSQL tests has not exercised database integration behavior.

There is no separate frontend test script or browser-test framework in `frontend/package.json`. `npm run build` type-checks and bundles the application; `npm run lint` runs Oxlint.

## Deployment

The repository's `Dockerfile` is a multi-stage build: Node 22 runs `npm ci` and `npm run build`; .NET 9 publishes the API; frontend `dist` is copied into API `wwwroot`; and the ASP.NET Core runtime listens on port 8080. Build locally from the repository root:

```powershell
docker build -t employee-visa-management .
```

Railway can build the repository's root Dockerfile as a single API-plus-frontend service. The project deployment documentation describes Railway hosting and a persistent volume for Data Protection keys, with PostgreSQL hosted through Supabase. Configure the service with its own database connection, token-signing settings, optional SMTP and Google Sheets credentials, allowed frontend origins, administrator bootstrap settings, and a writable persistent key-ring directory. Mount persistent storage (for example `/data`). The key ring is persisted but not encrypted at rest by the current configuration; restrict volume access and preserve backups. Do not bake private settings into the image.

There is no GitHub Actions workflow in this repository, so automated GitHub CI/CD is not documented as configured. The repository does not include a Railway service manifest; platform build/deploy settings and database provisioning are external deployment configuration. API startup applies EF migrations before role seeding, so deployment must use a database identity with the required schema migration permissions and a deliberate release procedure.

## Troubleshooting

- **API fails because database settings are missing:** configure the API privately to connect to your own reachable PostgreSQL database.
- **API exits outside Development before serving requests:** configure a persistent writable Data Protection key-ring directory; this is required at startup outside Development.
- **Migrations fail during startup:** the database identity needs migration DDL permissions and the configured database must be reachable. Review migration errors before restarting against a shared deployment database.
- **Google Sheets gateway reports missing spreadsheet or credentials:** check the spreadsheet settings and privately supplied service-account credential; ensure the service-account identity has access to the spreadsheet. The linked older setup guide's ADC credential-file instructions differ from the current code.
- **Google reports permission denied:** share the configured spreadsheet with the service-account identity and grant the access required by the read/write workflow.
- **Email attempts fail:** check the private SMTP host, port, TLS mode, sender, and provider credentials. Failures are recorded by notification delivery tracking and may be retried by later scans.
- **PostgreSQL tests are skipped:** privately configure a dedicated disposable local database whose name ends in `_test`; do not point it at shared staging or production.
- **Frontend calls the wrong API:** check the frontend's private local API endpoint setting; the API development profile defaults to port 5170.

## Important dependencies

### Backend NuGet packages

| Package | Project | Purpose |
|---|---|---|
| `MediatR` 12.4.1 | Application | Request/handler dispatch and pipeline behaviors. |
| `Microsoft.EntityFrameworkCore.Design` 9.* | API and Infrastructure | Design-time EF tooling support; private assets are configured. |
| `Npgsql.EntityFrameworkCore.PostgreSQL` 9.* | Infrastructure | PostgreSQL EF Core provider. |
| `Microsoft.AspNetCore.Identity.EntityFrameworkCore` 9.* | Infrastructure | Identity persistence through EF Core. |
| `Microsoft.AspNetCore.Authentication.JwtBearer` 9.0.23 | API | Bearer-token authentication. |
| `System.IdentityModel.Tokens.Jwt` 8.23.0 | Infrastructure | JWT creation and token handling. |
| `Google.Apis.Sheets.v4` 1.78.0.4309 | Infrastructure | Google Sheets API client. |
| `MailKit` 5.0.0 | Infrastructure | SMTP email delivery. |
| `ClosedXML` 0.105.1 | Infrastructure | Excel workbook generation. |
| `Serilog.AspNetCore` 9.0.0, `Serilog.Sinks.Console` 6.0.0 | API | Structured application/request logging to console. |
| `Swashbuckle.AspNetCore` 6.9.0, `Scalar.AspNetCore` 2.18.7, `Microsoft.AspNetCore.OpenApi` 9.0.23 | API | Development API description/documentation. |

### Frontend npm packages

| Package | Purpose |
|---|---|
| `react` ^19.3.1, `react-dom` ^19.3.1 | UI rendering and component runtime. |
| `typescript` ~7.0.2 | Static type checking; `npm run build` runs `tsc -b` before Vite. |
| `vite` ^8.4.0, `@vitejs/plugin-react` ^6.3.0 | Development server and production bundling. |
| `oxlint` ^1.94.0 | Available frontend lint command (`npm run lint`). |

Versions shown are the ranges declared in the project files (including wildcard major-version declarations), not a promise that a particular floating version is locked. `@types/node` ^26.6.6, `@types/react` ^19.3.0, and `@types/react-dom` ^19.3.0 provide TypeScript declarations. There is no frontend component-library dependency in `package.json`.
