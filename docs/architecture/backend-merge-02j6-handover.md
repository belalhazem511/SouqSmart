# Backend handover — Phase 02J6 + .NET foundation

## Installation (Windows PowerShell)

1. From the repository root, back up the entire existing `apps/api` directory **outside the repository**. A ZIP overlay cannot delete obsolete NestJS files. Do not copy its `.env` into the new backend blindly. Keep the backup for rollback.
2. Extract this patch into the repository root, preserving paths and replacing the five root files. This patch has **no frontend or shared package files**.
3. Run `pnpm install --frozen-lockfile` with the project-pinned pnpm 12.26.0 to sync the workspace after removal of the NestJS importer.
4. From `apps/api`, run `dotnet --version`, `dotnet tool restore`, `dotnet restore SouqSmart.slnx`, `dotnet build SouqSmart.slnx -c Release`, and `dotnet test SouqSmart.slnx -c Release --no-build`. SDK requirement is defined by `apps/api/global.json` (10.0.112, latestMajor roll-forward as submitted).
5. Copy `apps/api/.env.example` to `apps/api/.env` locally. Fill real `DATABASE_URL` and `DIRECT_URL` using your own PostgreSQL/Supabase development instance. Prefer the session pooler on port 5432 for the persistent API and migrations. Do not share or commit credentials. The sample values are placeholders. Docker is optional, not needed for Supabase.
6. From repository root: `pnpm dev:api`. Open `http://localhost:4000/api/docs` and verify `/api/v1/health` and `/api/v1/health/ready`. Startup requires a configured database connection string; a valid configuration alone does not prove database reachability. No migration is needed or included yet.
7. Run `pnpm typecheck`, `pnpm lint`, `pnpm build` to recheck frontend workspaces. These do not compile C#; use the dedicated API build/test commands.

## Actual merge verification

- Reconstructed 02J6 from the user's Phase02F full archive and the ten subsequent patches in their applied order (excluding the reverted R1); reproduced the explicitly confirmed unused-import removal. Local changes outside that history cannot be inspected here.
- 205 protected storefront/admin/company/shared-package files compared byte-for-byte: no changes. Patch contains none of these paths.
- 50 developer API files retained byte-for-byte, including tests. Retired backend: 21 old-only files to remove from the active tree by backing up the directory. No NestJS or Prisma package remains in the reconstructed API directory.
- Root pnpm lock: all 8 surviving workspace importers identical; all 484 retained package records and 484 snapshots identical; no new frontend resolutions. Workspace configuration left unchanged (old unused catalog entries remain intentionally).
- Parsed 5 JSON files and 7 XML solution/project/property files, resolved 14 project references; validated YAML and package manifest specifiers. Archive integrity checked.
- 59 Fact/Theory declarations are present in developer test sources. These are not executed test results.
- Existing health route paths retained; compatible response shapes by inspection of the health writer and shared type definitions. Other API contracts remain unimplemented or unverified.

## Implemented versus missing

Developer supplied: ASP.NET Core 10 host, Clean Architecture projects, MediatR pipeline and FluentValidation registration, EF Core/Npgsql connection infrastructure, environment loader, error middleware and bilingual error messages, request logging, health endpoints, OpenAPI/Scalar, test suite, optional Dockerfile, GitHub Actions build/test workflow. Root commands and architecture documentation have been reconciled to the imported backend; historical DOCX remains unchanged and its old backend-specific sections are superseded for this merge.

Not implemented: business entities/DbSets, migrations, authentication/JWT/OTP/Google/admin 2FA, authorization/ownership, catalog, vendors, inventory, orders, checkout, quotations, payment/refund, shipment, support and real settings. No CORS policy is configured in the submitted API; agree on a restricted origin policy or same-origin server proxy during integration. Verify production credential permissions, TLS certificate validation, authentication and logging before deployment. Supabase connection and real DB state are unverified.

No .NET SDK or pnpm in the preparation environment, so restore, C# compilation, tests, frontend production builds, live API and database connectivity were NOT executed. No database mutation, migration or deployment performed. This is an assembled backend foundation, not a completed backend or production integration. The developer's proposed migration plan is preserved as a historical source, not proof of actual checks in this environment.
