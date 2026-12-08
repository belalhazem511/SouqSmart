# Domain model — Specifications

Spec module: Specifications · Entities: **3** · Slice: **S3 Catalog & publication** · Owner: platform
Cross-refs: `01-domain-model-catalog.md` (`ProductVariant.Attributes` refers to `Attribute.Code` / `AttributeValue.Code`).

```mermaid
erDiagram
    Category ||--o{ CategoryAttribute : requires
    Attribute ||--o{ CategoryAttribute : used_by
    Attribute ||--o{ AttributeValue : has
    ProductVariant }o--o{ Attribute : described_by
```

## Attribute (`attributes`)

| Field | Type | Null | Key | Default | Notes |
|---|---|---|---|---|---|
| Id | uuid | no | PK | — | |
| Code | varchar(60) | no | UQ | — | Stable machine key, e.g. `color`, `voltage` |
| NameAr / NameEn | varchar(150) | no | — | — | |
| DataType | varchar(20) | no | — | `Text` | `Text`, `Number`, `Boolean`, `Enum` |
| Unit | varchar(30) | yes | — | null | e.g. `V`, `mm`, `W` |
| IsFilterable | boolean | no | IX | `false` | Facet in catalog search |
| IsRequired | boolean | no | — | `false` | Default for new category links |
| IsActive | boolean | no | IX | `true` | |
| SortOrder | int | no | — | `0` | |
| CreatedAt / UpdatedAt | timestamptz | no / yes | — | — | |

Constraints: unique `(code)`; index `(is_filterable, is_active)`.

Access: public read of active attributes; Admin writes; no delete (deactivate). Changing `DataType` after values exist is blocked.

## CategoryAttribute (`category_attributes`)

| Field | Type | Null | Key | Default | Notes |
|---|---|---|---|---|---|
| Id | uuid | no | PK | — | |
| CategoryId | uuid | no | FK→Category | — | |
| AttributeId | uuid | no | FK→Attribute | — | |
| IsRequired | boolean | no | — | `false` | Overrides the attribute default |
| SortOrder | int | no | — | `0` | |
| CreatedAt | timestamptz | no | — | — | |

Constraints: unique `(category_id, attribute_id)`; index `(attribute_id)`.

Access: public read (used to render filters); Admin writes.

## AttributeValue (`attribute_values`)

| Field | Type | Null | Key | Default | Notes |
|---|---|---|---|---|---|
| Id | uuid | no | PK | — | |
| AttributeId | uuid | no | FK→Attribute | — | |
| Code | varchar(60) | no | — | — | Unique per attribute |
| ValueAr / ValueEn | varchar(150) | no | — | — | |
| SortOrder | int | no | — | `0` | |
| IsActive | boolean | no | — | `true` | |
| CreatedAt / UpdatedAt | timestamptz | no / yes | — | — | |

Constraints: unique `(attribute_id, code)`; index `(attribute_id, sort_order)`.

Access: public read of active values; Admin writes; referenced values are deactivated, never deleted.

## Module access matrix

| Entity | Anonymous | Customer | Vendor | Admin | Super Admin |
|---|---|---|---|---|---|
| Attribute | R active | R active | R | R/W | R/W |
| CategoryAttribute | R | R | R | R/W | R/W |
| AttributeValue | R active | R active | R | R/W | R/W |

Modelling note: variant attributes are stored as JSONB on `ProductVariant` (`{attributeCode: valueCode}`) for Phase 5 speed. `AttributeValue` rows are the validation source; the JSONB key must reference an active attribute allowed for the product's category. Normalisation into a join table is OD-44 if filtering performance requires it.
