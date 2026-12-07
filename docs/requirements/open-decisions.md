# Open decision register

| ID | Decision / constraint | Gate |
|---|---|---|
| D-01 | Subscription plans, fees and entitlements remain undecided. | Before activation |
| D-02 | Commission rates, fixed fees, service pricing, discount funding, settlement schedules and accounting treatment. | Before commercial activation |
| D-03 | Payment providers, platform/vendor collection, split payment capabilities, COD, bank transfer reconciliation and refunds. | Before payment implementation for each method |
| D-04 | Tax, invoicing, consumer returns, warranty, privacy, account deletion rights and guardian consent. | Before affected workflows go live; qualified legal/accounting review |
| D-05 | Shipping partners, actual region coverage, service-provider contracts, installation qualification and responsibility. | Before live fulfillment |
| D-06 | Verified product/variant identifiers and technical evidence for compatibility, especially firmware and installation constraints. | Before publishing compatibility claims |
| D-07 | Final requirements, cardinalities, schema fields, request/response DTOs, route permissions and admin resource actions. | Before implementing each slice |
| D-08 | Framework/tool versions, package manager version, lockfile and local/CI commands. | Initialization |
| D-09 | Exact colors, typography, component design, reference mapping, actual visual asset rights and licensing. | Before public-facing design delivery |
| D-10 | Budget, team capacity, operating costs, market validation and launch sequencing. | Before launch planning |
| D-11 | Resolve endpoint gaps (approval revisions, shipping/installation admin updates, returns/refunds, stock alerts, promotions and provider workflows) and 57-view reconciliation. | Requirements / contract review |

Do not turn undecided policy into hardcoded constants. Use feature gates or defer affected functionality. No live payment credentials, production data, provider integrations or legal approvals are included.
