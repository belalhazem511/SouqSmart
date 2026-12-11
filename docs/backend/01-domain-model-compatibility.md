# Domain model — Compatibility

Spec module: Compatibility · Entities: **2** · Slice: **S3 Catalog & publication** · Owner: platform
Cross-refs: `01-invariants-and-concurrency.md` (evidence requirement), `open-decisions.md` (OD-06/OD-30).

```mermaid
erDiagram
    Product ||--o{ CompatibilityRule : source
    Product ||--o{ CompatibilityRule : target
    CompatibilityRule ||--o{ ProductCompatibility : materializes
    Product ||--o{ ProductCompatibility : from
    Product ||--o{ ProductCompatibility : to
```

## CompatibilityRule (`compatibility_rules`)

The authoritative, reviewed statement. `ProductCompatibility` is a read-optimised projection of published rules, never edited directly.

| Field | Type | Null | Key | Default | Notes |
|---|---|---|---|---|---|
| Id | uuid | no | PK | — | |
| SourceProductId | uuid | no | FK→Product | — | |
| TargetProductId | uuid | no | FK→Product | — | Must differ from source |
| Result | varchar(20) | no | IX | `Unknown` | `Compatible`, `Conditional`, `Incompatible`, `Unknown` |
| ConditionTextAr / ConditionTextEn | text | yes | — | null | Required when `Result = Conditional` |
| EvidenceType | varchar(30) | no | — | `ManufacturerSpec` | `ManufacturerSpec`, `Certificate`, `TestReport`, `Manual`, `Other` |
| EvidenceReference | varchar(500) | no | — | — | Document number, URL reference or statement id |
| EvidenceFileId | uuid | yes | FK→FileAsset | null | Private evidence file |
| VerifiedBy | uuid | yes | FK→UserAccount | null | Required before publish |
| VerifiedAt | timestamptz | yes | — | null | Required before publish |
| EffectiveFrom | timestamptz | no | — | now | |
| EffectiveTo | timestamptz | yes | — | null | Null = no end |
| Status | varchar(20) | no | IX | `Draft` | `Draft`, `Published`, `Archived` |
| Notes | varchar(1000) | yes | — | null | Internal |
| CreatedAt / UpdatedAt | timestamptz | no / yes | — | — | |

Constraints: check `source_product_id <> target_product_id`; unique `(source_product_id, target_product_id, effective_from)`; index `(source_product_id, status)`, `(target_product_id, status)`.

Invariant: a rule cannot be `Published` unless `VerifiedBy`, `VerifiedAt`, `EvidenceType` and `EvidenceReference` are set, and `ConditionTextAr/En` are set when `Result = Conditional`. Insufficient evidence defaults to `Unknown`; it never defaults to `Compatible`.

Access: public reads published results; Admin writes and publishes; vendor may submit evidence (Phase 2 route gap) but cannot publish.

## ProductCompatibility (`product_compatibility`)

| Field | Type | Null | Key | Default | Notes |
|---|---|---|---|---|---|
| Id | uuid | no | PK | — | |
| ProductId | uuid | no | FK→Product | — | |
| CompatibleWithProductId | uuid | no | FK→Product | — | Must differ |
| Result | varchar(20) | no | IX | `Unknown` | Copied from the published rule |
| CompatibilityRuleId | uuid | yes | FK→CompatibilityRule | null | Source rule |
| EvidenceSummaryAr / EvidenceSummaryEn | varchar(500) | yes | — | null | Customer-facing summary |
| VerifiedAt | timestamptz | yes | — | null | |
| CreatedAt / UpdatedAt | timestamptz | no / yes | — | — | |

Constraints: unique `(product_id, compatible_with_product_id)`; check not self; index `(product_id, result)`.

Access: public read; written only by the projection handler when a `CompatibilityRule` is published or archived. No customer or vendor write.

## Module access matrix

| Entity | Anonymous | Customer | Vendor | Admin | Super Admin |
|---|---|---|---|---|---|
| CompatibilityRule | R published results | R published | R published, submit evidence (Phase 2) | R/W, publish | R/W |
| ProductCompatibility | R | R | R | R (projection) | R |

Honesty rule: the API returns `Unknown` when no verified evidence exists. It never infers compatibility from category, brand or price similarity.
