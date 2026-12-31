# Souq Smart — Repository Engineering Rules

**ARCH-001 / v1.0 — Mandatory for developers and coding agents.**

Read the Architecture & Engineering Standards document in `docs/architecture/`, approved requirements, and existing implementation before any change. The repository layout below is a baseline, not proof that these paths already exist. Preserve the current structure when compatible.

## 1. Absolute rule: no code before file placement

Before writing, modifying, moving, deleting, or generating any source, test, migration, configuration, or other tracked file:

1. Inspect the relevant repository paths and existing conventions.
2. Identify the business feature and owning application/module.
3. Produce a concise change plan specifying **every exact repository-relative path**, action (CREATE, MODIFY, MOVE, DELETE), responsibility, reason, dependencies, and verification.
4. Identify API, schema, permission, environment, and dependency changes. Reuse existing code and locations where appropriate. Obtain approval before material architecture or scope changes.
5. Implement only planned changes. If another file is required, update the plan **before** touching it. For generated output, declare its path or deterministic output directory before running the generator; list actual changed files afterward.
6. Review the diff and report changed files, actual checks and results, failures, and remaining risks. Never claim a test passed if it was not run.

### Required change plan template

```text
Task:
Feature / owner:
Requirement / acceptance criteria:

Files:
- MODIFY <exact path> — responsibility and reason
- CREATE <exact path> — responsibility and reason

Existing code to reuse:
Dependencies / API / DB / security impact:
Verification:
Out of scope:
```

No source modification may precede this plan. Do not invent paths without inspecting the repository. A routine change within agreed scope does not need additional approval merely for ceremony.

## 2. Architecture

- One pnpm workspace; `apps/storefront`, `apps/admin`, `apps/company`, `apps/api`.
- Next.js + TypeScript + Tailwind for web; ASP.NET Core 10 modular monolith with EF Core + Npgsql
  for API; REST `/api/v1` with OpenAPI.
- Feature-first organization. Shared code lives in `packages/ui`, `packages/types`, `packages/api-client`, or `packages/config` only when genuinely reusable. Shared packages must not import applications.
- Avoid microservices, event buses, unnecessary interfaces, circular dependencies, and speculative
  abstractions. Add libraries and folders only for actual needs.
  Backend exception (§2.1): the API deliberately mirrors the approved reference architecture —
  MediatR/CQRS, repository/unit-of-work abstractions and pipeline behaviors are allowed there.
- No large unplanned refactor; preserve working functionality, user changes and existing project structure.

### 2.1 Backend architecture (SouqSmart .NET)

- One solution at `apps/api/SouqSmart.slnx`; projects are `src/Core/SouqSmart.Domain`,
  `src/Core/SouqSmart.Application`, `src/Infrastructure/SouqSmart.Infrastructure`,
  `src/Presentation/SouqSmart.API`, `tests/SouqSmart.Tests`.
- Layering: Domain has no external dependencies; Application depends on Domain and owns CQRS
  handlers, validators and DTOs; Infrastructure owns EF Core/Npgsql and provider adapters;
  Presentation owns HTTP, middleware, health checks and OpenAPI.
- `Directory.Build.props` and `global.json` are authoritative for TFM and SDK version.
- Frontend, `packages/*` and the REST contract under `/api/v1` are unaffected by backend layout.

## 3. Placement rules

| Concern | Canonical location |
|---|---|
| Routes, layouts and boundaries | `apps/<web-app>/src/app/` |
| Feature UI, hooks, API wrappers, forms, local types | `apps/<web-app>/src/features/<feature>/` |
| App-wide UI/layout | `apps/<web-app>/src/components/` |
| App-wide motion | `apps/<web-app>/src/animations/` |
| Feature-specific motion | `apps/<web-app>/src/features/<feature>/animations/` |
| Brand tokens and global styles | `apps/<web-app>/src/styles/` |
| Arabic and English text | `apps/<web-app>/messages/` or approved localization path |
| Static bundled assets | `apps/<web-app>/public/` |
| Backend controller/service/DTO/tests | `apps/api/src/Presentation/<Name>.API/Controllers/` and `apps/api/src/Core/<Name>.Application/Features/<Feature>/` |
| API filters, middlewares, health checks | `apps/api/src/Presentation/<Name>.API/{Middlewares,Filters,HealthChecks}/` |
| Provider adapters | `apps/api/src/Infrastructure/<Name>.Infrastructure/<Provider>/` |
| EF Core DbContext and configurations | `apps/api/src/Infrastructure/<Name>.Infrastructure/Persistence/` |
| EF Core migrations | `apps/api/src/Infrastructure/<Name>.Infrastructure/Persistence/Write/Migrations/` |
| Public API contracts and transport | `packages/types/` or `packages/api-client/` (one canonical source) |
| Architecture, requirements and decisions | `docs/` |

Create subdirectories only when necessary. Never place entire features in route files or a generic utility file. Controllers handle HTTP; services own business logic; a repository is optional. Cross-module operations use exported services, not direct writes to another module's records.

## 4. Code quality

- Strict TypeScript; clear English names; PascalCase for React components/types, camelCase for functions/variables, kebab-case for feature folders and NestJS files.
- Prefer small cohesive functions, straightforward conditions, explicit data flow and meaningful errors. No unexplained `any`, blanket lint disables, dead code, repetitive comments, or excessive wrappers.
- Avoid repeating business rules, contracts, state or visual tokens. No hardcoded secrets, financial rates or unapproved business policy.
- Use Server Components by default where appropriate; limit client components to interactivity. URL for filters, local state for local UI, server state for remote data, Zustand only for necessary client state.
- Follow the approved references; custom premium design, authentic assets, consistent RTL/LTR, accessibility, responsive layouts and intentional motion. CSS for simple effects; Motion for UI interactions; GSAP for complex timelines. Clean up animations, respect reduced motion and avoid overlapping animation ownership.

## 5. Business and security invariants

- Central identity with separate buyer/vendor access; one vendor account with authorized role switching. Mandatory admin 2FA; enforce backend roles, ownership and account approval.
- Shared Product → Variant → SellerOffer → Inventory; approved vendor offers for existing products may publish directly. New products and shared specification/media changes require review. Both product languages are mandatory.
- Default seller: highest-rated eligible, available seller; documented tie-breaking. Compatibility checks rely on verified evidence and return Unknown if insufficient.
- Multi-vendor cart → parent order + vendor sub-orders; prices, inventory, tax, coupons and commission validated by backend; financial snapshots preserved.
- One accepted quotation offer per request; version offers and protect their privacy. Order conversion must be idempotent.
- Use fixed-precision money; transactional inventory reservations and state transitions; verified payment callbacks, duplicate prevention, audit records and reconciliation. Do not store card data.
- **Row level security is mandatory.** Supabase exposes the `public` schema through its Data API, so every migration that creates a table also runs `ALTER TABLE … ENABLE ROW LEVEL SECURITY` on it, with no policies (deny-all for `anon`/`authenticated`). The API connects with a role that bypasses RLS and stays the only way in. `RowLevelSecurityTests` fails when a public table has RLS off. See `docs/database/supabase-connection.md` (pre-apply checklist: RLS bypass role, `extensions` schema on `search_path`, backup, rollback).
- **Migrations are local-only unless explicitly allowed.** `dotnet ef` design-time commands and the `db:migrate*` scripts refuse any host other than `127.0.0.1`, `localhost` or `::1`. A deliberate remote apply needs `SOUQ_ALLOW_REMOTE_MIGRATE=yes` in that one shell only; remove it (close the shell) afterwards. Never leave `DIRECT_URL` or `DATABASE_URL` as persistent user environment variables; pass them per shell or keep them in an untracked local `.env`. The refusal message names only the flag, never a host, user or password. Runtime `DATABASE_URL` behaviour of the API is unchanged.
- **First-Admin bootstrap tool is operator-only.** `tools/Souq.AdminBootstrap` creates the first Admin once, after the migrations, through the domain code and real password hasher (verified email, no 2FA secret, one `system:admin-bootstrap` audit row). It is not an API route and no project references it; `tools` is excluded from the Docker context. The owner (or an operator they name) runs it in one shell; an automated agent must never run it against a hosted database, even with the flag. The remote mode needs `SOUQ_ALLOW_REMOTE_MIGRATE=yes` AND the interactive `REMOTE` phrase. Enrol 2FA immediately afterwards, then remove `SOUQ_ADMIN_*`, `SOUQ_ALLOW_REMOTE_MIGRATE` and `DIRECT_URL` from the shell. See `docs/database/production-apply-runbook.md` section 12 and `docs/handoff/admin-bootstrap-progress.md`.
- **Applied migrations are frozen.** Never edit a migration after it has been applied anywhere. The configured Supabase test project has the 13 rehearsal migrations (last: `20261217125509_RevokePublicFunctionExecute`) plus the S10 migration `20261217154900_InstallationAndConsultation` applied (14 rows in its history table). Recorded in `docs/database/production-apply-runbook.md`; verify read-only, never edit.
- Subscription pricing, actual commissions, provider settlement arrangements, taxes, returns, privacy and guardian-consent policies require approval before launch. Never assume an external provider supports a required payment flow.

## 6. Definition of done

- Exact file plan followed or amended before changes.
- Feature works according to reviewed acceptance criteria and API contracts.
- Relevant lint, typecheck, unit, integration, E2E and build checks run; failures and omissions disclosed.
- Test authorization, cross-vendor isolation, validation, failure cases, retries, accessibility, responsive layouts and RTL as applicable.
- No unrelated edits, secret leakage, broken migrations or unnecessary dependencies. Documentation updated. Use protected main, focused branches and reviewed pull requests.

A powerful system must not require complicated code. Prefer the smallest clear solution that satisfies the actual requirement.
