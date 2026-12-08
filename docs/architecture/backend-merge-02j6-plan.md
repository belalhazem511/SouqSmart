# Backend-only merge onto Phase 02J6

Task: replace the retired NestJS/Prisma foundation with the submitted ASP.NET Core 10 foundation.
Owner: apps/api; root tooling and backend documentation only.
Acceptance: exact frontend preservation; old backend not co-located; new API source unchanged; no live database mutation.

## Exact file placement

- DELETE from active repository (backup first): `apps/api/nest-cli.json` — retired NestJS/Prisma file; replaced by the new solution.
- DELETE from active repository (backup first): `apps/api/package.json` — retired NestJS/Prisma file; replaced by the new solution.
- DELETE from active repository (backup first): `apps/api/prisma.config.ts` — retired NestJS/Prisma file; replaced by the new solution.
- DELETE from active repository (backup first): `apps/api/prisma/migrations/.gitkeep` — retired NestJS/Prisma file; replaced by the new solution.
- DELETE from active repository (backup first): `apps/api/prisma/schema.prisma` — retired NestJS/Prisma file; replaced by the new solution.
- DELETE from active repository (backup first): `apps/api/src/app.module.ts` — retired NestJS/Prisma file; replaced by the new solution.
- DELETE from active repository (backup first): `apps/api/src/config/env.validation.ts` — retired NestJS/Prisma file; replaced by the new solution.
- DELETE from active repository (backup first): `apps/api/src/database/database.module.ts` — retired NestJS/Prisma file; replaced by the new solution.
- DELETE from active repository (backup first): `apps/api/src/database/prisma.service.ts` — retired NestJS/Prisma file; replaced by the new solution.
- DELETE from active repository (backup first): `apps/api/src/generated/prisma/browser.ts` — retired NestJS/Prisma file; replaced by the new solution.
- DELETE from active repository (backup first): `apps/api/src/generated/prisma/client.ts` — retired NestJS/Prisma file; replaced by the new solution.
- DELETE from active repository (backup first): `apps/api/src/generated/prisma/commonInputTypes.ts` — retired NestJS/Prisma file; replaced by the new solution.
- DELETE from active repository (backup first): `apps/api/src/generated/prisma/enums.ts` — retired NestJS/Prisma file; replaced by the new solution.
- DELETE from active repository (backup first): `apps/api/src/generated/prisma/internal/class.ts` — retired NestJS/Prisma file; replaced by the new solution.
- DELETE from active repository (backup first): `apps/api/src/generated/prisma/internal/prismaNamespace.ts` — retired NestJS/Prisma file; replaced by the new solution.
- DELETE from active repository (backup first): `apps/api/src/generated/prisma/internal/prismaNamespaceBrowser.ts` — retired NestJS/Prisma file; replaced by the new solution.
- DELETE from active repository (backup first): `apps/api/src/generated/prisma/models.ts` — retired NestJS/Prisma file; replaced by the new solution.
- DELETE from active repository (backup first): `apps/api/src/health.controller.ts` — retired NestJS/Prisma file; replaced by the new solution.
- DELETE from active repository (backup first): `apps/api/src/main.ts` — retired NestJS/Prisma file; replaced by the new solution.
- DELETE from active repository (backup first): `apps/api/tsconfig.build.json` — retired NestJS/Prisma file; replaced by the new solution.
- DELETE from active repository (backup first): `apps/api/tsconfig.json` — retired NestJS/Prisma file; replaced by the new solution.
- CREATE: `apps/api/.config/dotnet-tools.json` — developer-supplied .NET backend file; retain bytes unchanged.
- CREATE: `apps/api/.dockerignore` — developer-supplied .NET backend file; retain bytes unchanged.
- MODIFY: `apps/api/.env.example` — developer-supplied .NET backend file; retain bytes unchanged.
- CREATE: `apps/api/Directory.Build.props` — developer-supplied .NET backend file; retain bytes unchanged.
- CREATE: `apps/api/Dockerfile` — developer-supplied .NET backend file; retain bytes unchanged.
- CREATE: `apps/api/SouqSmart.slnx` — developer-supplied .NET backend file; retain bytes unchanged.
- CREATE: `apps/api/global.json` — developer-supplied .NET backend file; retain bytes unchanged.
- CREATE: `apps/api/src/Core/SouqSmart.Application/Common/Behaviors/LoggingBehavior.cs` — developer-supplied .NET backend file; retain bytes unchanged.
- CREATE: `apps/api/src/Core/SouqSmart.Application/Common/Behaviors/ValidationBehavior.cs` — developer-supplied .NET backend file; retain bytes unchanged.
- CREATE: `apps/api/src/Core/SouqSmart.Application/Common/Models/ErrorResponse.cs` — developer-supplied .NET backend file; retain bytes unchanged.
- CREATE: `apps/api/src/Core/SouqSmart.Application/Common/Models/PaginatedResponse.cs` — developer-supplied .NET backend file; retain bytes unchanged.
- CREATE: `apps/api/src/Core/SouqSmart.Application/Common/Models/ValidationErrorResponse.cs` — developer-supplied .NET backend file; retain bytes unchanged.
- CREATE: `apps/api/src/Core/SouqSmart.Application/DependencyInjection.cs` — developer-supplied .NET backend file; retain bytes unchanged.
- CREATE: `apps/api/src/Core/SouqSmart.Application/Features/.gitkeep` — developer-supplied .NET backend file; retain bytes unchanged.
- CREATE: `apps/api/src/Core/SouqSmart.Application/SouqSmart.Application.csproj` — developer-supplied .NET backend file; retain bytes unchanged.
- CREATE: `apps/api/src/Core/SouqSmart.Domain/Exceptions/AppException.cs` — developer-supplied .NET backend file; retain bytes unchanged.
- CREATE: `apps/api/src/Core/SouqSmart.Domain/Exceptions/BadRequestException.cs` — developer-supplied .NET backend file; retain bytes unchanged.
- CREATE: `apps/api/src/Core/SouqSmart.Domain/Exceptions/ConflictException.cs` — developer-supplied .NET backend file; retain bytes unchanged.
- CREATE: `apps/api/src/Core/SouqSmart.Domain/Exceptions/ForbiddenException.cs` — developer-supplied .NET backend file; retain bytes unchanged.
- CREATE: `apps/api/src/Core/SouqSmart.Domain/Exceptions/NotFoundException.cs` — developer-supplied .NET backend file; retain bytes unchanged.
- CREATE: `apps/api/src/Core/SouqSmart.Domain/Exceptions/UnAuthorizedException.cs` — developer-supplied .NET backend file; retain bytes unchanged.
- CREATE: `apps/api/src/Core/SouqSmart.Domain/Localization/ErrorCodes.cs` — developer-supplied .NET backend file; retain bytes unchanged.
- CREATE: `apps/api/src/Core/SouqSmart.Domain/Localization/ErrorMessages.cs` — developer-supplied .NET backend file; retain bytes unchanged.
- CREATE: `apps/api/src/Core/SouqSmart.Domain/SouqSmart.Domain.csproj` — developer-supplied .NET backend file; retain bytes unchanged.
- CREATE: `apps/api/src/Infrastructure/SouqSmart.Infrastructure/Configuration/DotEnvFile.cs` — developer-supplied .NET backend file; retain bytes unchanged.
- CREATE: `apps/api/src/Infrastructure/SouqSmart.Infrastructure/DependencyInjection.cs` — developer-supplied .NET backend file; retain bytes unchanged.
- CREATE: `apps/api/src/Infrastructure/SouqSmart.Infrastructure/Persistence/Configurations/.gitkeep` — developer-supplied .NET backend file; retain bytes unchanged.
- CREATE: `apps/api/src/Infrastructure/SouqSmart.Infrastructure/Persistence/DatabaseConnection.cs` — developer-supplied .NET backend file; retain bytes unchanged.
- CREATE: `apps/api/src/Infrastructure/SouqSmart.Infrastructure/Persistence/SouqSmartDbContext.cs` — developer-supplied .NET backend file; retain bytes unchanged.
- CREATE: `apps/api/src/Infrastructure/SouqSmart.Infrastructure/Persistence/SouqSmartDbContextFactory.cs` — developer-supplied .NET backend file; retain bytes unchanged.
- CREATE: `apps/api/src/Infrastructure/SouqSmart.Infrastructure/Persistence/Write/Migrations/.gitkeep` — developer-supplied .NET backend file; retain bytes unchanged.
- CREATE: `apps/api/src/Infrastructure/SouqSmart.Infrastructure/SouqSmart.Infrastructure.csproj` — developer-supplied .NET backend file; retain bytes unchanged.
- CREATE: `apps/api/src/Presentation/SouqSmart.API/Extensions/Extensions.cs` — developer-supplied .NET backend file; retain bytes unchanged.
- CREATE: `apps/api/src/Presentation/SouqSmart.API/HealthChecks/DatabaseHealthCheck.cs` — developer-supplied .NET backend file; retain bytes unchanged.
- CREATE: `apps/api/src/Presentation/SouqSmart.API/HealthChecks/HealthResponseWriter.cs` — developer-supplied .NET backend file; retain bytes unchanged.
- CREATE: `apps/api/src/Presentation/SouqSmart.API/Logging/LoggingExtensions.cs` — developer-supplied .NET backend file; retain bytes unchanged.
- CREATE: `apps/api/src/Presentation/SouqSmart.API/Middlewares/GlobalExceptionHandlingMiddleware.cs` — developer-supplied .NET backend file; retain bytes unchanged.
- CREATE: `apps/api/src/Presentation/SouqSmart.API/Middlewares/RequestLoggingMiddleware.cs` — developer-supplied .NET backend file; retain bytes unchanged.
- CREATE: `apps/api/src/Presentation/SouqSmart.API/Middlewares/RouteNotFoundHandler.cs` — developer-supplied .NET backend file; retain bytes unchanged.
- CREATE: `apps/api/src/Presentation/SouqSmart.API/Program.cs` — developer-supplied .NET backend file; retain bytes unchanged.
- CREATE: `apps/api/src/Presentation/SouqSmart.API/Routing/LowercaseRouteConvention.cs` — developer-supplied .NET backend file; retain bytes unchanged.
- CREATE: `apps/api/src/Presentation/SouqSmart.API/SouqSmart.API.csproj` — developer-supplied .NET backend file; retain bytes unchanged.
- CREATE: `apps/api/src/Presentation/SouqSmart.API/appsettings.Development.json` — developer-supplied .NET backend file; retain bytes unchanged.
- CREATE: `apps/api/src/Presentation/SouqSmart.API/appsettings.json` — developer-supplied .NET backend file; retain bytes unchanged.
- CREATE: `apps/api/tests/SouqSmart.Tests/DatabaseConnectionTests.cs` — developer-supplied .NET backend file; retain bytes unchanged.
- CREATE: `apps/api/tests/SouqSmart.Tests/DotEnvFileTests.cs` — developer-supplied .NET backend file; retain bytes unchanged.
- CREATE: `apps/api/tests/SouqSmart.Tests/GlobalExceptionHandlingMiddlewareTests.cs` — developer-supplied .NET backend file; retain bytes unchanged.
- CREATE: `apps/api/tests/SouqSmart.Tests/GlobalUsings.cs` — developer-supplied .NET backend file; retain bytes unchanged.
- CREATE: `apps/api/tests/SouqSmart.Tests/HealthEndpointsTests.cs` — developer-supplied .NET backend file; retain bytes unchanged.
- CREATE: `apps/api/tests/SouqSmart.Tests/SouqSmart.Tests.csproj` — developer-supplied .NET backend file; retain bytes unchanged.
- MODIFY: `package.json` — Replace retired backend scripts with .NET commands; retain frontend scripts and formatting scope.
- MODIFY: `pnpm-lock.yaml` — Use the developer lockfile; remove retired API importer and dependencies; compare surviving importers and resolutions.
- MODIFY: `.gitignore` — Retain existing ignore rules; add .NET build-output rules.
- MODIFY: `AGENTS.md` — Adopt developer backend architecture rules and document precedence over historical NestJS sections.
- MODIFY: `README.md` — Update API setup, verification, and no-Docker instructions; preserve frontend commands.
- CREATE: `docs/architecture/phase-04-dotnet-backend-plan.md` — Keep developer migration plan as historical source, not test evidence.
- MODIFY: `docs/database/database-foundation.md` — Mark Prisma setup as historical.
- CREATE: `docs/database/supabase-connection.md` — Preserve developer connection guide.
- CREATE: `.github/workflows/api.yml` — Retain developer backend CI (restore/build/test, no deployment).
- CREATE: `docs/architecture/backend-merge-02j6-plan.md` — Record exact scope before assembling patch.
- CREATE: `docs/architecture/backend-merge-02j6-handover.md` — Record installation, actual static checks, limitations and next steps.

## Boundaries
Reuse developer .NET code, project references, environment loading, and health contracts. Keep pnpm workspace configuration, Docker Compose, root environment template, all frontend files, shared packages and original design docs untouched. No real .env, build outputs, external connections, database migration or frontend API integration. Existing business contract remains provisional.

Verification: archive integrity; path safety; compare lockfile importers/resolutions; validate JSON/YAML/XML and project references; compare all frontend/shared files byte-for-byte against reconstructed 02J6; document unexecuted .NET and live database checks.
