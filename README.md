## Overview
This repository contains a .NET 10 minimal API and a Vue 3 UI for a skill extraction tool. The API manages users and a shared skill catalog, and extracts a candidate's email, name and skills from a PDF CV with OpenAI. The UI provides a paged, filterable users table, create/update/delete flows, skills editing, and CV upload that pre-fills the create form.

Highlights:
- **Security:** Entra ID (Azure AD) bearer-token authentication on every endpoint except health checks; a Development-only bypass for local work.
- **CV extraction:** the PDF is sent inline to the OpenAI Responses API with a strict JSON schema, so no copy is stored at OpenAI. Calls have timeouts, retries and a circuit breaker, and are rate-limited per user.
- **Skill catalog:** skills are shared across users (case- and whitespace-insensitive), and each user's skill records its source (manual or CV) and the extraction confidence.
- **Scalability:** cursor-based paging with search and skill filters; optimistic concurrency with ETag / If-Match.
- **Errors:** every error is an RFC 9457 `application/problem+json` response; internal details are logged, never returned.
- **Operations:** health checks, OpenAPI document (Development), OpenTelemetry traces and metrics, including OpenAI token usage.

## Project Structure
```
src/
  skill.extraction.tool.sln
  skill.extraction.tool.api/     .NET 10 minimal API
    Common/                      error types + exception handler, paging cursor
    Data/, Migrations/           EF Core (SQL Server) context, records, migrations
    Endpoints/                   one file per endpoint
    Entities/                    domain model (User, UserSkill)
    Extensions/                  service registration (auth, CORS, persistence, resilience, rate limiting, telemetry)
    Interfaces/                  service and repository interfaces
    Models/                      request/response contracts
    Repositories/, Services/     data access, user and CV extraction logic
  skill.extraction.tool.tests/   MSTest suite (unit + HTTP-level tests)
  skill.extraction.tool.ui/      Vue 3 + TypeScript (Vite)
examples/                        fictional sample CVs for trying the CV upload
.github/instructions/            Copilot instructions used to build the project
```

## API

| Method | Route | Notes |
|---|---|---|
| `GET` | `/users?pageSize=&cursor=&search=&skill=` | Returns `{ items, nextCursor }`, oldest first. `pageSize` 1–100 (default 25). `search` matches email/first/last name; `skill` matches a skill name exactly (case-insensitive). |
| `GET` | `/users/{id}` | Returns the user and an `ETag` header. |
| `POST` | `/users` | Skills are objects: `{ name, source?, confidence? }`. Duplicate email → 409. |
| `PUT` | `/users/{id}` | Requires `If-Match` with the user's ETag: missing → 428, stale → 412. |
| `DELETE` | `/users/{id}` | 204, or 404 if it doesn't exist. |
| `POST` | `/cv-extractions` | Multipart `file` (PDF, max 5 MB). Returns extracted data without saving anything. 413 too large, 422 data not found in CV, 429 rate-limited, 502/503/504 OpenAI problems. |
| `GET` | `/health/live`, `/health/ready` | Anonymous. `ready` also checks the database. |
| `GET` | `/openapi/v1.json` | Development only. |

`source` is `"Manual"` or `"CvExtraction"`; `confidence` is 0–1 or null.

## How To Run

### Prerequisites
- .NET 10 SDK
- Node.js 20+ and npm
- SQL Server LocalDB (or another SQL Server; set the connection string)
- EF Core tools: `dotnet tool install --global dotnet-ef`
- An OpenAI API key, for CV extraction

### Database
Apply the migrations (also needed after pulling new migrations):
```sh
dotnet ef database update --project src/skill.extraction.tool.api
```
The app does not migrate the database on startup; run this step (or an EF migration bundle) as part of deployment.

### API
The OpenAI key is required: the API refuses to start without it. Set it as an environment variable, never in a config file.
```powershell
$env:OpenAI__ApiKey = "<your-openai-key>"
dotnet run --project src/skill.extraction.tool.api
```
The API listens on http://localhost:5001. In Development, `Auth:DisableInDevelopment` is `true` in `appsettings.Development.json`, so no token is needed locally. That flag stops the app from starting in any other environment.

### UI
```sh
cd src/skill.extraction.tool.ui
cp .env.example .env   # then set VITE_API_BASE_URL (and sign-in values, if used)
npm install
npm run dev
```
Leave the three sign-in variables empty to call the API without a token (works only while the API runs with the Development auth bypass).

### Tests
```sh
dotnet test src/skill.extraction.tool.sln
```
The tests need no database or OpenAI key: they use in-memory SQLite and a fake CV parser, and run the real HTTP pipeline (authentication, rate limiting, error handling) through `WebApplicationFactory`.

## Configuration

API (`appsettings*.json` or environment variables, using `__` for nesting, e.g. `OpenAI__ApiKey`):

| Setting | Purpose |
|---|---|
| `ConnectionStrings:SkillExtractionDb` | SQL Server connection string. |
| `OpenAI:ApiKey` | Required. |
| `OpenAI:Model`, `OpenAI:BaseUrl`, `OpenAI:Temperature` | Model settings; `Temperature` is optional and omitted when unset. |
| `OpenAI:Resilience:*` | `AttemptTimeoutSeconds` (60), `TotalTimeoutSeconds` (150), `MaxRetryAttempts` (2). |
| `AzureAd:Instance`, `TenantId`, `ClientId`, `Audience` | Entra ID app registration of the API. |
| `Auth:DisableInDevelopment` | Skip authentication locally; Development environment only. |
| `Cors:AllowedOrigins` | Origins allowed to call the API from a browser. |
| `RateLimiting:CvExtraction:PermitLimit`, `WindowSeconds` | CV extractions per user per window (10 per 60 s). |
| `OTEL_EXPORTER_OTLP_ENDPOINT` | Optional; enables OpenTelemetry export when set. |

UI (`.env`, see `.env.example`):

| Variable | Purpose |
|---|---|
| `VITE_API_BASE_URL` | API origin, e.g. `http://localhost:5001`. |
| `VITE_AZURE_CLIENT_ID`, `VITE_AZURE_TENANT_ID`, `VITE_API_SCOPE` | Entra ID sign-in. Set all three or none. |

To turn on sign-in: register the UI as a single-page application in Entra ID (redirect URI = the UI's origin), expose a scope on the API's app registration, and fill in both the API's `AzureAd` section and the UI's variables.
