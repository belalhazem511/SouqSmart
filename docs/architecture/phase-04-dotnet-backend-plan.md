# Phase 04 — .NET Backend Migration Plan

Status: proposed (awaiting approval) · Branch: `refactor/dotnet-backend` (from `main` `d1f310a`)
Reference: `D:\Nasij_Grad_Project\src` (ASP.NET Core 10, Clean Architecture, CQRS)
Supersedes: phase 03 (NestJS restructuring), which stays on `refactor-backend-structure` as reference only.

## 1. Authority and scope

The user has overridden the phase-03 direction: the API is rebuilt in **ASP.NET Core 10 / C#**,
mirroring the reference's structure and cross-cutting patterns. AGENTS.md must be amended first
(edits A–D, pending approval) because it currently mandates NestJS paths and forbids CQRS.

Non-negotiable: `apps/storefront`, `apps/admin`, `apps/company`, `packages/*` are untouched, and the
`/api/v1` contract is byte-identical.

## 2. Step 0 verification result

| Item | Value |
| --- | --- |
| SDK pin (`global.json`) | 10.0.112, `rollForward: latestMajor` |
| Installed SDK | 10.0.404 (satisfies pin, no downgrade) |
| TargetFramework | `net10.0` in `Directory.Build.props` and every `.csproj` |
| Runtime available | Microsoft.AspNetCore.App 10.0.15 |
| NuGet | nuget.org reachable (HTTP 200) |
| Reference packages | see §7 |

## 3. Location

Solution lives at **`apps/api`**, same path as the NestJS backend today, so the repository keeps one
API directory and no docs/scripts change their root.

```
apps/api/
  SouqSmart.slnx
  Directory.Build.props
  global.json
  Dockerfile
  .dockerignore
  .env.example
  src/
    Core/
      SouqSmart.Domain/
        SouqSmart.Domain.csproj
        Exceptions/AppException.cs
        Exceptions/BadRequestException.cs
        Exceptions/NotFoundException.cs
        Exceptions/ConflictException.cs
        Exceptions/UnAuthorizedException.cs
        Exceptions/ForbiddenException.cs
        Localization/ErrorCodes.cs
        Localization/ErrorMessages.cs
      SouqSmart.Application/
        SouqSmart.Application.csproj
        DependencyInjection.cs
        Common/Behaviors/LoggingBehavior.cs
        Common/Behaviors/ValidationBehavior.cs
        Common/Models/ErrorResponse.cs
        Common/Models/ValidationErrorResponse.cs
        Common/Models/PaginatedResponse.cs
        Features/.gitkeep
    Infrastructure/
      SouqSmart.Infrastructure/
        SouqSmart.Infrastructure.csproj
        DependencyInjection.cs
        Persistence/SouqSmartDbContext.cs
        Persistence/Configurations/.gitkeep
        Persistence/Write/Migrations/.gitkeep
    Presentation/
      SouqSmart.API/
        SouqSmart.API.csproj
        Program.cs
        appsettings.json
        appsettings.Development.json
        Extensions/Extensions.cs
        HealthChecks/DatabaseHealthCheck.cs
        HealthChecks/HealthResponseWriter.cs
        Middlewares/GlobalExceptionHandlingMiddleware.cs
        Middlewares/RequestLoggingMiddleware.cs
        Logging/LoggingExtensions.cs
        Routing/LowercaseRouteConvention.cs
  tests/
    SouqSmart.Tests/
      SouqSmart.Tests.csproj
      GlobalUsings.cs
      HealthEndpointsTests.cs
      GlobalExceptionHandlingMiddlewareTests.cs
```

Project prefix `SouqSmart`; namespaces follow the folder path (`SouqSmart.Domain`, …).

## 4. Reference patterns ported (structure only)

| Reference | SouqSmart port |
| --- | --- |
| `Application/Common/Behaviors/{Logging,Validation}Behavior` | same two MediatR pipeline behaviors |
| `Common/Models/{ErrorResponse,ValidationErrorResponse,PaginatedResponse}` | same shapes |
| `Domain/Exceptions/AppException` + subclasses | same hierarchy, same status mapping |
| `Domain/Localization/ErrorMessages` (en/ar) | same dictionary approach, same `Accept-Language`/`x-locale` resolution |
| `Presentation/Middlewares/GlobalErrorHandlingMiddleware` | same semantics, but `HttpException`-free: unknown → 500 envelope |
| `Presentation/Extensions/Extensions.cs` + `Program.cs` | same composition-root split |
| Serilog + `RequestLoggingMiddleware` + correlation id | same, correlation id returned as `x-correlation-id` |
| health checks (`/healthz`, `/readyz`) | same mechanism mounted at `/api/v1/health` and `/api/v1/health/ready` |
| `Directory.Build.props`, `global.json`, multi-stage non-root Dockerfile | same |
| EF Core + Npgsql, migrations under `Persistence/Write/Migrations` | same |

Explicitly **not** ported: JWT/OTP/Google auth, Identity, AI proxy, SMTP/MailKit, Hangfire, Seq,
AutoMapper, Specifications, generic repository/unit of work, and every Nasij business feature
(designs, designers, creations, customer home).

## 5. API contract (unchanged)

| Request | Expected |
| --- | --- |
| `GET /api/v1/health` | 200 `{"status":"ok"}` |
| `GET /api/v1/health/ready` | 200 `{"status":"ready","checks":{"database":"connected"}}` or 503 `{"status":"not_ready","checks":{"database":"disconnected"}}` |
| unknown route | 404, `application/json` |
| OpenAPI UI | `/api/docs` |
| Port | 4000 |

Baseline artefacts used for comparison: `…\default-workspace\.tools\baseline\{health,health_ready,nope}.*`.
Allowed header differences: `x-correlation-id` and `Date`. Body/status must match exactly.

## 6. Fate of every existing backend file

| Path | Action |
| --- | --- |
| `apps/api/package.json` | DELETE (no longer a pnpm workspace member) |
| `apps/api/nest-cli.json`, `tsconfig.json`, `tsconfig.build.json`, `eslint.config.mjs` | DELETE |
| `apps/api/prisma.config.ts`, `apps/api/prisma/**` | DELETE (Prisma retired) |
| `apps/api/src/**` (14 TS files incl. `common/`, `modules/health/`, `generated/`) | DELETE |
| `apps/api/test/**` | DELETE |
| `apps/api/Dockerfile` | CREATE (.NET multi-stage) |
| `apps/api/.dockerignore` | CREATE (context is `apps/api`) |
| `apps/api/.env.example` | MODIFY → `ASPNETCORE_ENVIRONMENT`, `PORT=4000`, `DATABASE_URL=postgresql://…` |
| root `package.json` | MODIFY → `dev:api`, `db:*` become `dotnet`/`dotnet ef`; `format:check` drops `apps/api/**/*.ts` globs |
| `pnpm-lock.yaml` | regenerate; `@souq-smart/api` importer disappears |
| `pnpm-workspace.yaml` | NO CHANGE (`apps/*` glob skips a folder without `package.json`) |
| `docker-compose.yml` | NO CHANGE (postgres service stays; API runs via `dotnet run` or the image). Optional `api` service — ask |
| root `.env.example` | NO CHANGE |
| `.gitignore` | MODIFY → add `bin/`, `obj/`, `*.user`, `.vs/` (needed, or build output gets committed) |
| `.github/workflows/*` | none exist. Optional new `api.yml` (restore/build/test) — ask |
| `README.md`, `AGENTS.md` (until approved) | NO CHANGE |
| `packages/*`, `apps/storefront`, `apps/admin`, `apps/company` | NO CHANGE |

NestJS code is deleted on this branch only; it remains recoverable from `main` and
`refactor-backend-structure`, plus tag `pre-backend-refactor`.

## 7. Dependencies (pinned to the reference where it uses them)

Domain: `MediatR 12.4.1`.
Application: `MediatR 12.4.1`, `FluentValidation 11.11.0`, `FluentValidation.DependencyInjectionExtensions 11.11.0`.
Infrastructure: `Npgsql.EntityFrameworkCore.PostgreSQL 10.0.0`, `Microsoft.EntityFrameworkCore.Design 10.0.9`, `Microsoft.EntityFrameworkCore.Tools 10.0.9`.
API: `DotNetEnv 3.2.0`, `Microsoft.AspNetCore.OpenApi 10.0.12`, `Microsoft.OpenApi 2.12.0`, `Scalar.AspNetCore 2.16.7`, `Serilog.AspNetCore 9.0.0`, `Serilog.Settings.Configuration 9.0.0`, `Serilog.Sinks.Console 6.1.1`, `Serilog.Sinks.File 7.0.0`, `Serilog.Enrichers.Environment 3.0.1`, `Serilog.Formatting.Compact 3.0.0`.
Tests: `xunit 2.9.2`, `xunit.runner.visualstudio 2.8.2`, `Microsoft.NET.Test.Sdk 17.14.1`, `FluentAssertions 6.12.2`, `NSubstitute 5.3.0`, `Microsoft.AspNetCore.Mvc.Testing 10.0.15`.

## 8. Database

PostgreSQL from the existing `docker-compose.yml`, via **EF Core + Npgsql**. `SouqSmartDbContext`
starts with no `DbSet`s (no domain models exist yet) and no initial migration — readiness uses
`Database.CanConnectAsync`.

`DATABASE_URL` keeps the current `postgresql://user:pass@host:port/db` form (so `.env.example` and
compose stay valid); a small parser converts it to an Npgsql connection string.

**Prisma has zero models today** (`schema.prisma` contains only `generator` and `datasource`), so no
data migration or schema translation is required. Confirmed by inspection.

## 9. Execution sequence (after "go")

1. Apply AGENTS.md edits A–D.
2. `SouqSmart.slnx`, `Directory.Build.props`, `global.json`.
3. Domain; 4. Application; 5. Infrastructure; 6. API; 7. Tests; 8. Dockerfile/.dockerignore/.env.example;
   9. root scripts + `.gitignore` + lockfile; 10. docs.
Each step is its own commit; `dotnet build` must pass at the end of every step.

## 10. Verification

- `dotnet restore`, `dotnet build -c Release`, `dotnet test` (warnings as errors: the reference sets
  `TreatWarningsAsErrors=false`, so warnings are reported, not fatal).
- Run the API on port 4000 with an unreachable `DATABASE_URL`; capture the three baseline requests
  and diff status/body/headers against `.tools\baseline`.
- `git diff --stat main...HEAD` proving zero changes under the four protected directories.
- Health 200 readiness and the Docker image build remain **unverifiable** here (no PostgreSQL/Docker).

## 11. Risks / open questions

1. "Don't delete the NestJS backend until I confirm, so move it" was cut off — delete on this branch
   (recoverable from `main`/`refactor-backend-structure`), or also copy to `apps/api_nest/`?
2. `/api/docs` UI: Scalar (reference tooling) vs Swashbuckle UI. Plan uses Scalar.
3. CI workflow: add `.github/workflows/api.yml` or leave CI absent?
4. `dotnet new sln` may emit `.sln` instead of `.slnx`; `.slnx` requires SDK 10 CLI support. Fallback is
   a hand-written `.slnx` (reference format).
5. Scalar 2.16.7 targets older ASP.NET; if `MapScalarApiReference("/api/docs")` lacks a prefix overload,
   fall back to Swashbuckle.

## 12. Out of scope

Frontend, `packages/*`, auth/session, domain features, EF migrations for real entities, CI, push/PR/merge.
