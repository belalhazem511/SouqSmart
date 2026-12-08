# Phase 02H — Operations preview (after-sales and support)

Task / owner: Admin and Company portal features. Complete local after-sales queues and action forms while the backend is independently developed. Preserve existing routes, layout dimensions, visual system and dependencies. No changes to API, shared packages, database or contracts.

Acceptance: bilingual shipment and return queues in both portals; admin refund preparation queue; explicit notes and status transitions, local support reply history and settings preview; no carrier, refund, approval or message is actually sent. Company cannot approve refunds or override service-provider approval. All new records are fixtures; edits live in the current section session, not shared with other portals. Commercial rules remain gated.

Exact file plan (before coding):
- MODIFY `apps/admin/src/features/admin-portal/types/admin-portal.types.ts` — section definitions and record note type
- MODIFY `apps/admin/src/features/admin-portal/data/admin-portal.data.ts` — localized navigation and illustrative queue records
- MODIFY `apps/admin/src/features/admin-portal/components/AdminSectionContent.tsx` — connect local operations and existing UI
- MODIFY `apps/admin/src/features/admin-portal/admin-portal.module.css` — responsive form, sidebar overflow, focus and motion
- CREATE `apps/admin/src/features/admin-portal/components/AdminOperationsActions.tsx` — accessible action form and transition options
- MODIFY `apps/company/src/features/company-portal/types/company-portal.types.ts` — section definitions and record note type
- MODIFY `apps/company/src/features/company-portal/data/company-portal.data.ts` — localized navigation and illustrative queue records
- MODIFY `apps/company/src/features/company-portal/components/CompanySectionContent.tsx` — connect local operations and existing UI
- MODIFY `apps/company/src/features/company-portal/company-portal.module.css` — responsive form, sidebar overflow, focus and motion
- CREATE `apps/company/src/features/company-portal/components/CompanyOperationsActions.tsx` — accessible action form and transition options
- CREATE `docs/architecture/phase-02h-change-plan.md` — handover and verification

Reuse existing dynamic section route, tables, filters, record detail panels and icon library. New paths generated through existing allowlists. No dependency or backend modifications.

Verification: TypeScript syntax, localized section parity, route allowlists, local imports, status labels, archive integrity; actual lint/typecheck/build and browser interactions on project toolchain. Phase 02G tests are still pending. Out of scope: cross-portal sync, actual payment/refund, authentication, actual shipping, policy activation, complete operations backend, end-to-end browser validation and broader visual redesign.
