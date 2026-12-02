# Git workflow & phase plan

The capstone is assessed on **your own** GitHub history, so create the repository under your account and commit phase by phase using the branches below. Each phase lists the files it introduces, so you can stage them in order.

## Branching strategy

```
main      ← production; protected; only merged from develop via PR; triggers CD
develop   ← integration branch; PRs from feature branches; CI runs on every PR
feature/* ← one branch per piece of work, e.g. feature/booking-waitlist
```

Recommended GitHub settings: protect `main` and `develop` (require PR + passing **CI** checks), and enable *Automatically delete head branches*.

## One-time setup

```bash
cd EventManagementSystem
git init -b main
git add .gitignore .editorconfig README.md
git commit -m "chore: initial repository setup"
git remote add origin https://github.com/Shourya-2511/Event-Management-System--Wipro-Capstone-.git
git push -u origin main
git checkout -b develop && git push -u origin develop
```

## How the solution was scaffolded (Phase 1 CLI)

These are the commands that create the same structure from scratch (already done in this repo – shown for your report/viva):

```bash
dotnet new sln -n EventManagement

dotnet new classlib -n EventManagement.Domain         -o src/Backend/EventManagement.Domain         -f net8.0
dotnet new classlib -n EventManagement.Application    -o src/Backend/EventManagement.Application    -f net8.0
dotnet new classlib -n EventManagement.Infrastructure -o src/Backend/EventManagement.Infrastructure -f net8.0
dotnet new webapi   -n EventManagement.API            -o src/Backend/EventManagement.API            -f net8.0 --use-controllers
dotnet new xunit    -n Backend.UnitTests              -o tests/Backend.UnitTests                    -f net8.0

dotnet sln add src/Backend/EventManagement.Domain src/Backend/EventManagement.Application \
  src/Backend/EventManagement.Infrastructure src/Backend/EventManagement.API tests/Backend.UnitTests

# Layer references (dependencies point inwards)
dotnet add src/Backend/EventManagement.Application    reference src/Backend/EventManagement.Domain
dotnet add src/Backend/EventManagement.Infrastructure reference src/Backend/EventManagement.Application
dotnet add src/Backend/EventManagement.API            reference src/Backend/EventManagement.Application src/Backend/EventManagement.Infrastructure
dotnet add tests/Backend.UnitTests                    reference src/Backend/EventManagement.Application src/Backend/EventManagement.Domain

# Packages
dotnet add src/Backend/EventManagement.Infrastructure package Microsoft.EntityFrameworkCore.SqlServer --version 8.0.11
dotnet add src/Backend/EventManagement.Infrastructure package Microsoft.EntityFrameworkCore.Sqlite --version 8.0.11
dotnet add src/Backend/EventManagement.Infrastructure package Microsoft.EntityFrameworkCore.Tools --version 8.0.11
dotnet add src/Backend/EventManagement.Infrastructure package Microsoft.AspNetCore.Identity.EntityFrameworkCore --version 8.0.11
dotnet add src/Backend/EventManagement.Infrastructure package Microsoft.AspNetCore.Authentication.JwtBearer --version 8.0.11
dotnet add src/Backend/EventManagement.API package Microsoft.EntityFrameworkCore.Design --version 8.0.11
dotnet add src/Backend/EventManagement.API package Microsoft.Extensions.Diagnostics.HealthChecks.EntityFrameworkCore --version 8.0.11
dotnet add src/Backend/EventManagement.API package Microsoft.ApplicationInsights.AspNetCore --version 2.22.0
dotnet add src/Backend/EventManagement.API package Swashbuckle.AspNetCore --version 6.6.2
dotnet add tests/Backend.UnitTests package Moq --version 4.20.72

# Frontend
npm create vite@latest src/Frontend -- --template react
cd src/Frontend && npm install react-router-dom axios && npm install -D tailwindcss@3 postcss autoprefixer && npx tailwindcss init -p
```

## Phase-by-phase commits

### Phase 1 – Foundation (`feature/foundation`)

```bash
git checkout develop && git checkout -b feature/foundation
git add EventManagement.sln Directory.Build.props global.json \
        src/Backend/EventManagement.Domain \
        src/Backend/EventManagement.Application/EventManagement.Application.csproj \
        src/Backend/EventManagement.Application/Common \
        src/Backend/EventManagement.Application/DTOs/AuthDtos.cs \
        src/Backend/EventManagement.Infrastructure \
        src/Backend/EventManagement.API
git commit -m "feat: clean architecture solution, domain model, EF Core DbContext, Identity + JWT auth"

# generate the migration and commit it
dotnet ef migrations add InitialCreate --project src/Backend/EventManagement.Infrastructure \
  --startup-project src/Backend/EventManagement.API --output-dir Persistence/Migrations
git add src/Backend/EventManagement.Infrastructure/Persistence/Migrations
git commit -m "feat(db): initial EF Core migration"
git push -u origin feature/foundation      # open PR feature/foundation -> develop
```

> Tip: if you prefer smaller commits, split Phase 1 into `domain`, `persistence`, `auth` commits.

### Phase 2 – Core features (`feature/events-bookings`)

```bash
git add src/Backend/EventManagement.Application/Services src/Backend/EventManagement.Application/DTOs \
        src/Backend/EventManagement.Application/DependencyInjection.cs \
        src/Backend/EventManagement.API/Controllers
git commit -m "feat: event CRUD, booking with capacity control and waitlist, dashboard & attendance reports"
git add tests/
git commit -m "test: xUnit + Moq tests for booking capacity, duplicates, waitlist promotion and reports"
```

### Phase 3 – Frontend (`feature/frontend`)

```bash
git add src/Frontend
git commit -m "feat(ui): React + Tailwind SPA with auth pages and role-based dashboards"
```

### Phase 4 – CI/CD & docs (`feature/cicd-azure`)

```bash
git add .github docs README.md
git commit -m "ci: GitHub Actions CI and CD to Azure App Service + Static Web Apps; docs"
```

Then open PR `develop → main`. Merging it triggers **CD**.

## Commit message convention

[Conventional Commits](https://www.conventionalcommits.org/): `feat:`, `fix:`, `test:`, `docs:`, `ci:`, `refactor:`, `chore:` – one logical change per commit.

## Never commit

`bin/`, `obj/`, `node_modules/`, `dist/`, `*.db`, `.env` / `.env.local`, publish profiles, real connection strings or JWT keys (all covered by `.gitignore`).
