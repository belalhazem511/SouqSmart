# Souq Smart — Agent Working Rules

**ARCH-001 / v1.1 — mandatory for developers and coding agents.** Read the Architecture & Engineering Standards in `docs/architecture/`, approved requirements, and existing implementation before any change. Context index: `docs/ai-context/`.

## 1. No code before a file plan

Before creating, modifying, moving, or deleting any tracked file:

1. Inspect the relevant paths and conventions; identify the owning feature and application.
2. Produce a change plan with **every exact repository-relative path**, action (CREATE/MODIFY/MOVE/DELETE), responsibility, reason, dependencies, and verification.
3. Identify API, schema, permission, environment, and dependency impact; reuse existing code; obtain approval before material scope or architecture changes.
4. Implement only planned changes; amend the plan before touching additional files; declare generator output paths; list actual changed files afterward.
5. Review the diff; report changed files, checks actually run, failures, and risks. Never claim a test passed if it was not run.

```text
Task:
Feature / owner:
Requirement / acceptance criteria:
Files:
- MODIFY <path> — reason
- CREATE <path> — reason
Existing code to reuse:
Dependencies / API / DB / security impact:
Verification:
Out of scope:
```

No source modification may precede this plan. Do not invent paths. Routine in-scope changes need no extra ceremony approval.

## 2. Permanent working rules

1. Use targeted search and read only relevant files.
2. Never repeatedly scan the entire repository.
3. Load only skills required for the current task.
4. Reuse existing components, utilities, and architecture.
5. Preserve existing functionality, backend, APIs, routes, and business logic.
6. Write simple, maintainable, professional TypeScript.
7. Avoid overengineering, unnecessary dependencies, and duplicated code.
8. Apply focused patches instead of rewriting entire files unnecessarily.
9. Never skip validation or testing to save tokens.
10. Run relevant checks after each implementation.
11. Save important decisions and progress in compact project documentation.
12. Keep responses concise. Report changes, test results, blockers, and next task.
13. Use Stitch for visual design and OpenCode for implementation.
14. Preserve existing branding, layouts, Arabic/English support, and responsive behavior.
15. Never read secrets, generated build folders, dependency directories, or unrelated files.
16. Do not commit, push, deploy, or change branches without approval.

## 3. Architecture

- The imported .NET backend supersedes NestJS/Prisma sections of the historical Engineering Standards; the foundation is not a completed business API (`docs/architecture/backend-merge-02j6-handover.md`).
- One pnpm workspace: `apps/storefront|admin|company` (Next.js + TS + Tailwind), `apps/api` (ASP.NET Core 10 modular monolith, EF Core + Npgsql, REST `/api/v1` + OpenAPI), `packages/ui|types|api-client|config`. Shared packages never import `apps/`.
- Feature-first; no microservices, event buses, or speculative abstractions; no unplanned refactors. API exception: MediatR/CQRS, repositories, pipeline behaviors per the reference architecture.
- Solution `apps/api/SouqSmart.slnx`: Domain → Application (CQRS, validators, DTOs) → Infrastructure (EF, providers) → Presentation (HTTP, health, OpenAPI). `global.json` and `Directory.Build.props` are authoritative for SDK/TFM.

## 4. Placement

| Concern | Location |
|---|---|
| Routes, layouts, boundaries | `apps/<app>/src/app/` |
| Feature UI, hooks, forms, local types | `apps/<app>/src/features/<feature>/` |
| App-wide UI/layout | `apps/<app>/src/components/` |
| Motion: app-wide / feature | `apps/<app>/src/animations/` / `apps/<app>/src/features/<f>/animations/` |
| Brand tokens, global styles | `apps/<app>/src/styles/` |
| Arabic and English text | `apps/<app>/messages/` |
| Static bundled assets | `apps/<app>/public/` |
| Controllers, feature handlers, DTOs | `apps/api/src/Presentation/<Name>.API/Controllers/`, `apps/api/src/Core/<Name>.Application/Features/<Feature>/` |
| Middleware, filters, health checks | `apps/api/src/Presentation/<Name>.API/{Middlewares,Filters,HealthChecks}/` |
| Provider adapters, DbContext, migrations | `apps/api/src/Infrastructure/<Name>.Infrastructure/{<Provider>,Persistence,Persistence/Write/Migrations}` |
| Public contracts, HTTP transport | `packages/types/`, `packages/api-client/` (one canonical source) |
| Architecture, requirements, decisions | `docs/` |

Subdirectories only when necessary. Never dump features into route files or generic utilities. Controllers handle HTTP; services own business logic; cross-module work uses exported services.

## 5. Code quality

- Strict TypeScript; PascalCase components/types, camelCase functions/variables, kebab-case feature folders; C# conventions for the backend.
- Small cohesive functions, explicit data flow; no unexplained `any`, blanket lint disables, dead code, or excessive wrappers. No hardcoded secrets, financial rates, or unapproved policy.
- Server Components by default; client components only for interactivity; URL for filters, local state for local UI, server state for remote data; Zustand only when necessary.
- CSS for simple effects, Motion for interactions, GSAP for timelines; respect reduced motion; no overlapping animation ownership.

## 6. Business and security invariants

Full rules: `docs/requirements/business-baseline.md`. Never violate:

- Backend enforces roles, ownership, and account approval; admin 2FA mandatory; one vendor account with authorized role switching.
- Shared Product → Variant → SellerOffer → Inventory; new products and shared specification/media changes require review; both languages mandatory before publication.
- Multi-vendor cart → parent + vendor sub-orders; backend validates prices, tax, coupons, commission; fixed-precision money; preserve financial snapshots.
- One accepted quotation offer per request; private versioned offers; idempotent order conversion; no card data stored; verified payment callbacks with duplicate prevention.
- Unapproved policies (subscriptions, commissions, taxes, returns, privacy, guardian consent, provider settlement) stay gated: `docs/requirements/open-decisions.md`.

## 7. Definition of done

Plan followed or amended first; acceptance criteria met; lint, typecheck, build, and tests run with honest results; authorization, isolation, failure paths, accessibility, and RTL tested as applicable; no unrelated edits or secret leakage; documentation updated; `docs/ai-context/STATE.md` and `TASKS.md` refreshed when state changes.

Prefer the smallest clear solution. Read `docs/ai-context/STATE.md` and `TASKS.md` before starting work.
