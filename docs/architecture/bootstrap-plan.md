# Foundation change plan

Task: package the approved engineering foundation for a new repository. Owner: project architecture/documentation. No application source, dependency installations, runtime configuration, migrations or generated frameworks are authorized by this step.

Actions: CREATE the following exact repository-relative paths; copy original artifacts without modifying their contents. Root manifests are deliberately minimal. Reference names are preserved. Existing code: none in this new foundation. Verification: ZIP integrity, required file existence, source file hashes, JSON/workspace validity, registry row counts and no secrets/runtime claims. Out of scope: functional applications and production deployment.

## Planned files
- `README.md` — entry point and startup order
- `AGENTS.md` — copy approved engineering rules
- `package.json` — private workspace metadata only
- `pnpm-workspace.yaml` — workspace discovery
- `.gitignore` — exclude secrets and build output
- `docs/architecture/Souq_Smart_Architecture_and_Engineering_Standards.docx` — original architecture document
- `docs/architecture/bootstrap-plan.md` — record exact foundation paths and next implementation gate
- `docs/requirements/business-baseline.md` — consolidated business decisions and proposed rules
- `docs/requirements/sitemap.md` — 57 original views and scope gaps
- `docs/requirements/open-decisions.md` — unresolved launch and implementation decisions
- `docs/requirements/implementation-roadmap.md` — sequenced implementation and acceptance gates
- `docs/api/Souq_Smart_Entities_and_API_Endpoints.docx` — original API/entity registry
- `docs/api/endpoint-registry.md` — machine-readable transcription of original API tables
- `docs/database/entity-registry.md` — machine-readable transcription of original entity table
- `docs/system-analysis/Souq_Smart_Use_Case.png` — original diagram
- `docs/system-analysis/Souq_Smart_Sequence.png` — original diagram
- `docs/design/reference-guide.md` — design rules and original image index
- `docs/design/sitemap-references/customer.png` — original customer scope
- `docs/design/sitemap-references/admin-company.png` — original admin and company scope
- `docs/design/references/exec-b5bc3178-4042-43a0-91da-3723396ef851.png` — original user-provided design reference
- `docs/design/references/exec-4323d65f-c50a-4279-807f-3609127aa3b4.png` — original user-provided design reference
- `docs/design/references/exec-8d8ab4cf-9b91-4a0e-91da-469198b99e03.png` — original user-provided design reference
- `docs/design/references/exec-44344d94-2e40-4d85-b39e-9d77c07c2fd7.png` — original user-provided design reference
- `docs/design/references/exec-26619cdd-bc82-48ff-9bd3-393cf5f16836.png` — original user-provided design reference
- `docs/design/references/exec-19ea22f1-7dc0-4ea4-abc2-230ea4c3df28.png` — original user-provided design reference
- `docs/design/references/exec-4e7426d9-3402-488f-9c43-544fe3695f29.png` — original user-provided design reference
- `docs/design/references/exec-b29a2185-5faa-42fb-96a1-0f8846fabae1.png` — original user-provided design reference
- `docs/design/references/exec-6e2cf61b-19dd-4dae-8dcd-5a9716c1f29a.png` — original user-provided design reference
- `docs/design/references/exec-a237718f-08de-41d1-abc7-cdbe58575974.png` — original user-provided design reference
- `docs/design/references/exec-2ecc71b5-4b78-454e-a1c3-905941fbc334.png` — original user-provided design reference
- `docs/design/references/exec-26fddb88-fa04-4bf2-a478-046e3d4d946b.png` — original user-provided design reference
- `docs/design/references/exec-fb4d120b-e298-492c-a9f1-bfb6c135296c.png` — original user-provided design reference
- `docs/design/references/exec-c2728fba-d31c-4a6d-97a3-e72251ad4541 (1).png` — original user-provided design reference
- `docs/design/references/exec-c2728fba-d31c-4a6d-97a3-e72251ad4541.png` — original user-provided design reference
- `docs/design/references/exec-e4c03358-cf69-48cb-90a8-ee34827ab69c.png` — original user-provided design reference
- `docs/design/references/SouqSmart notification center-27.png` — original user-provided design reference
- `docs/design/references/SouqSmart order details dashboard-26.png` — original user-provided design reference
- `docs/design/references/SouqSmart support center and tickets-25.png` — original user-provided design reference
- `docs/design/references/SouqSmart installation quotation form-24.png` — original user-provided design reference
- `docs/design/references/SouqSmart write review page-23.png` — original user-provided design reference
- `docs/design/references/SouqSmart My Orders Dashboard-22.png` — original user-provided design reference
- `docs/design/references/SouqSmart My Quotations Dashboard-21.png` — original user-provided design reference
- `docs/design/references/Assisted quotation smart-home consultation-20.png` — original user-provided design reference
- `docs/design/references/SouqSmart return request page-19.png` — original user-provided design reference
- `docs/design/references/Choose a smart-home brand-18.png` — original user-provided design reference
- `docs/design/references/SouqSmart smart-home wishlist-17.png` — original user-provided design reference
- `docs/design/references/SouqSmart Cart with Split Seller Baskets-16.png` — original user-provided design reference
- `docs/design/references/SouqSmart address management dashboard-15.png` — original user-provided design reference
- `docs/design/references/SouqSmart help and policy center-14.png` — original user-provided design reference
- `docs/design/references/SouqSmart 2-Room Quotation Builder-13.png` — original user-provided design reference
- `docs/design/references/SouqSmart quotation review dashboard-12.png` — original user-provided design reference
- `docs/design/references/SQ1024 Smart Home Quotation-11.png` — original user-provided design reference
- `docs/design/references/SouqSmart smart-home checkout page-10.png` — original user-provided design reference
- `docs/design/references/SouqSmart My Account Dashboard-9.png` — original user-provided design reference
- `docs/design/references/SouqSmart quotation_ Choose Hazer supplier-8.png` — original user-provided design reference
- `docs/design/references/SouqSmart payment confirmation for Hazer-7.png` — original user-provided design reference
- `docs/design/references/SouqSmart property quotation setup-6.png` — original user-provided design reference
- `docs/design/references/SouqSmart Smart Home Brands Grid-5.png` — original user-provided design reference
- `docs/design/references/SouqSmart smart home device quotation-4.png` — original user-provided design reference
- `docs/design/references/SouqSmart smart-home companies directory-3.png` — original user-provided design reference
- `docs/design/references/AVATTO 3-Gang Smart Switch Details-2.png` — original user-provided design reference
- `docs/design/references/Hazer smart home company profile-1.png` — original user-provided design reference
- `docs/design/references/exec-8e773110-ab57-4b9e-b95a-4209a9f0da6e.png` — original user-provided design reference
- `docs/design/references/exec-46e4c442-331d-4a56-ab8e-3d5b9fd3b314.png` — original user-provided design reference

## Reserved empty directories
- `apps/storefront/`
- `apps/admin/`
- `apps/company/`
- `apps/api/`
- `packages/ui/`
- `packages/types/`
- `packages/api-client/`
- `packages/config/`

These boundaries are included as empty archive directories, not as fake implementations. Before the next task, inspect the extracted repository and provide a new exact-path change plan using AGENTS.md. Select compatible versions before creating scaffolds; declare deterministic generator output directories in advance and record actual files afterward.
