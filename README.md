# XYZ Events – Event Management System

Full-stack capstone project for **XYZ Events Pvt Ltd**: a platform that replaces Excel sheets, emails and Teams messages for managing conferences, trainings, workshops, webinars, hackathons and cultural events.

| Layer | Technology |
|---|---|
| Backend | ASP.NET Core Web API (.NET 8), Clean Architecture, Repository + Unit of Work |
| Data | Entity Framework Core 8 – SQL Server / Azure SQL (SQLite for zero-setup local dev) |
| Auth | ASP.NET Core Identity + JWT Bearer, role-based access (SuperAdmin, EventOrganiser, Participant) |
| Frontend | React 18 + Vite + Tailwind CSS, role-based routing & dashboards |
| Tests | xUnit + Moq (booking capacity, duplicate prevention, waitlist promotion, reports) |
| CI/CD | GitHub Actions – `ci.yml` (every push/PR) and `cd.yml` (deploy on `main`) |
| Cloud | Azure App Service F1 (API), Azure SQL Database free offer, Azure Static Web Apps Free (SPA) |

---

## Features

**User management** – register, login (JWT + role), profile update, change password, forgot/reset password, SuperAdmin seeded from configuration, SuperAdmin can list users, assign `EventOrganiser` / `Participant`, and activate/deactivate accounts.

**Event management** – create / edit / delete (drafts) / publish / cancel / complete events with title, description, category, start/end date, location and capacity. Status lifecycle `Draft → Published → Completed`, or `Cancelled`. Participants browse, search and filter published events by category and date.

**Booking & capacity**
- One active booking per participant per event (service check **and** unique DB index).
- No overbooking: seat counter on the event + optimistic concurrency token + DB transaction + automatic retry.
- Full event ⇒ participant joins a **FIFO waitlist** and sees their position.
- Cancelling a confirmed booking (or increasing capacity) **automatically promotes** the next waitlisted participant.
- Cancelling an event cancels every booking and notifies participants.

**Notifications & reporting** – `INotificationService` stores every notification (welcome, booking confirmed, waitlisted, promoted, cancelled, event cancelled, reminder, password reset, role change) in the database and logs it; SMTP is used when configured. A background job sends **event reminders** 24 h before start and auto-completes finished events. Dashboard API with total events, registrations, waitlist, cancellations, attendance and **capacity utilisation %**, plus per-event attendance lists (CSV export in the UI).

**Production readiness** – `/health` endpoint (includes DB check), CORS restricted to the frontend URL, ProblemDetails error responses, Swagger with JWT support, Application Insights when configured, all secrets via environment variables / Azure App Settings.

---

## Repository structure

```
EventManagementSystem/
├── EventManagement.sln
├── src/
│   ├── Backend/
│   │   ├── EventManagement.Domain/          # Entities, enums, business rules (no dependencies)
│   │   ├── EventManagement.Application/     # Use-case services, DTOs, interfaces
│   │   ├── EventManagement.Infrastructure/  # EF Core, Identity, JWT, repositories, notifications
│   │   └── EventManagement.API/             # Controllers, middleware, Program.cs
│   └── Frontend/                            # React + Vite + Tailwind SPA
├── tests/
│   └── Backend.UnitTests/                   # xUnit + Moq
├── docs/
│   ├── architecture.md
│   ├── api.md
│   ├── azure-deploy.md
│   └── git-workflow.md
└── .github/workflows/  ci.yml  cd.yml
```

---

## Run locally

### Prerequisites
- [.NET 8 SDK](https://dotnet.microsoft.com/download/dotnet/8.0)
- [Node.js 20+](https://nodejs.org/)
- (optional) SQL Server LocalDB / SQL Server Express if you prefer SQL Server over SQLite locally
- (optional) `dotnet tool install --global dotnet-ef`

### 1. API

```bash
cd src/Backend/EventManagement.API
dotnet run --launch-profile http
```

The Development profile uses **SQLite** (`eventmanagement-dev.db`, created automatically) and seeds demo data, so nothing else needs installing.

- Swagger: http://localhost:5080/swagger
- Health: http://localhost:5080/health

Demo accounts (Development only – defined in `appsettings.Development.json`):

| Role | Email | Password |
|---|---|---|
| SuperAdmin | admin@xyzevents.local | Admin@12345 |
| EventOrganiser | organiser@xyzevents.local | Demo@12345 |
| Participant | participant@xyzevents.local | Demo@12345 |
| Participant | participant2@xyzevents.local | Demo@12345 |

> The "React + Tailwind Workshop" demo event has only 2 seats, so you can demo the waitlist: book it with both participants, register a third user, book → waitlisted, then cancel one booking → the waitlisted user is promoted automatically.

**Using SQL Server locally instead of SQLite** – in `appsettings.Development.json` set:

```json
"Database": { "Provider": "SqlServer" },
"ConnectionStrings": { "DefaultConnection": "Server=(localdb)\\MSSQLLocalDB;Database=EventManagementDb;Trusted_Connection=True;MultipleActiveResultSets=true;TrustServerCertificate=True" }
```

### 2. Frontend

```bash
cd src/Frontend
npm install
npm run dev
```

Open http://localhost:5173. The API URL comes from `src/Frontend/.env.development` (`VITE_API_BASE_URL=http://localhost:5080`).

### 3. Tests

```bash
dotnet test
```

---

## EF Core migrations

Migrations target SQL Server (the production provider) via `DesignTimeDbContextFactory`. Generate the initial migration **once** and commit it:

```bash
dotnet tool install --global dotnet-ef        # if not installed
dotnet ef migrations add InitialCreate \
  --project src/Backend/EventManagement.Infrastructure \
  --startup-project src/Backend/EventManagement.API \
  --output-dir Persistence/Migrations
```

On startup the API applies pending migrations automatically (`DbInitializer`). With SQLite (local dev) the schema is created directly from the model. If no migration exists yet, the API falls back to `EnsureCreated` and logs a warning – generate the migration before your first Azure deployment.

---

## Configuration

All settings can be overridden with environment variables (`Section__Key`). **No real secret is committed** – production values live in Azure App Settings / GitHub Secrets.

| Setting | Env variable | Purpose |
|---|---|---|
| `ConnectionStrings:DefaultConnection` | `ConnectionStrings__DefaultConnection` | Azure SQL connection string |
| `Database:Provider` | `Database__Provider` | `SqlServer` (default) or `Sqlite` |
| `Jwt:Key` | `Jwt__Key` | ≥ 32-char signing key |
| `Jwt:Issuer` / `Jwt:Audience` | `Jwt__Issuer` / `Jwt__Audience` | Token issuer/audience |
| `FrontendUrl` | `FrontendUrl` | Allowed CORS origin(s), comma separated |
| `SeedAdmin:Email` / `SeedAdmin:Password` | `SeedAdmin__Email` / `SeedAdmin__Password` | SuperAdmin created at startup |
| `Smtp:*` | `Smtp__Enabled`, `Smtp__Host`, … | Optional real e-mail delivery |
| `APPLICATIONINSIGHTS_CONNECTION_STRING` | same | Enables Application Insights |

---

## Deployment

See **[docs/azure-deploy.md](docs/azure-deploy.md)** for step-by-step Azure Portal + CLI instructions (resource group, Azure SQL free database, App Service F1, Static Web App, App Settings, GitHub secrets, Application Insights and `/health` verification).

## More documentation

- [Architecture notes](docs/architecture.md)
- [API reference](docs/api.md)
- [Azure deployment guide](docs/azure-deploy.md)
- [Git workflow & phase plan](docs/git-workflow.md)
- [Full A–Z project report (PDF)](docs/XYZ-Events-Project-Report.pdf)
