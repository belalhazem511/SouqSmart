# Phase 2 — Catalog filtering, search and facets contract

Status: **design** · Date: 2026-12-08 · Applies to `GET /products`, `GET /search`, `GET /brands/:id/products`, `GET /companies/:id/products` and the admin product list.

Depends on: OD-44 (**open** — `jsonb` variant attributes), OD-28 (**open** — Arabic search strategy), OD-20 (pagination), `01-domain-model-catalog.md`, `01-domain-model-specifications.md`.

This document is the contract the three frontends code against. It fixes the **query syntax and response shape**; it does not fix the storage or index strategy, which Phase 3 owns — but §7 states the indexing implication that Phase 3 must satisfy for this contract to hold.

---

## 1. Words

| Term | Meaning |
|---|---|
| **Filterable attribute** | A `CategoryAttribute` with `isFilterable = true`. Only these may appear as `attr.*`. |
| **Variant axis** | A `CategoryAttribute` with `isVariantAxis = true` — its values distinguish variants (colour, size). |
| **Facet** | A filterable attribute plus the counts of its values within the current result set. |
| **Attribute code** | The stable machine key (`color`, `width_cm`, `voltage`); never the localized name. |

## 2. Query surface

```
GET /products?categoryId=<uuid>&brandId=<uuid>&brandId=<uuid>
             &minPrice=100&maxPrice=900&inStock=true&rating=4
             &attr.color=red|blue&attr.width_cm=gte:60&attr.width_cm=lte:120
             &attr.voltage=in:220,230
             &q=مكيف&sort=price_asc&cursor=<opaque>&limit=24
             &facets=color,brand,price,rating,inStock
```

Rules:

1. **Only** `attr.<code>` where the code is filterable in the resolved category (or globally when no category is given). An unknown or non-filterable code → `400 INVALID_FILTER` naming the code. Silent ignoring is forbidden: a typo would silently widen results.
2. Repeated non-attribute keys are **OR** (`brandId=a&brandId=b` = a OR b). Different keys are **AND**.
3. Attribute values inside one key are **OR** (`attr.color=red|blue`).
4. An attribute is repeatable for ranges: `attr.width_cm=gte:60&attr.width_cm=lte:120` = AND of both bounds. A repeated value with conflicting operators is allowed and means AND.
5. `|` separates OR values; `,` separates the operands of `in`. Values are URL-encoded; a literal `|` or `,` in a value must be percent-encoded (`%7C`, `%2C`) and the parser splits on the **decoded** separator only after unescaping — documented because vendor attribute values do contain commas ("1,5 m").
6. Maximum **8** attribute filters per request (`400 INVALID_FILTER` above that). This is a performance contract, not a UI limit.

## 3. Operator syntax (OD-44 jsonb)

`attr.<code>=<op>:<value>[,<value>...]`, default operator `eq` when omitted.

| Operator | Applies to | SQL shape (illustrative) |
|---|---|---|
| `eq:` (default) | text, enum, boolean, number | `variant.attributes @> '{"color":"red"}'` |
| `neq:` | all | `NOT (variant.attributes @> …)` |
| `in:` | all | `variant.attributes ->> 'color' = ANY(:values)` |
| `gte:` / `lte:` / `gt:` / `lt:` | number, date | `(variant.attributes ->> 'width_cm')::numeric >= :v` |
| `true:` / `false:` | boolean | `(variant.attributes ->> 'is_energy_star')::boolean = true` |

Value typing comes from `Attribute.DataType`; the API coerces and rejects a non-numeric value on a numeric attribute with `400 INVALID_FILTER` (never a `500` from a cast).

**Semantics across variants (the part that is easy to get wrong):**

- Attribute filters apply at **variant** level, and a product matches when **at least one variant** satisfies **all** attribute predicates (`EXISTS` over variants), not when different variants satisfy different predicates.
  - Correct: colour=red AND width=100 ⇒ one variant that is red *and* 100 wide.
  - Wrong: a red 60 and a blue 100 must **not** match.
- Consequence: the API must never implement attribute filters as independent joins that multiply rows; a product may appear once.
- Price and stock filters apply to the **matching variant's** active offers; `minPrice`/`maxPrice` compare against the minimum active offer price of any variant that passed the attribute predicates.

## 4. Canonical storage for observation (OD-44 implication)

The contract requires a canonical, documented shape so filtering stays possible regardless of storage:

```json
{ "color": "red", "width_cm": "100", "voltage": "220" }
```

- Keys are attribute `code`s (lowercase snake_case); values are **strings** (codes for enums, canonical decimal strings for numbers, `"true"`/`"false"` for booleans). Storing native JSON numbers would make `"100"` and `100` both legal and break equality filters.
- Enum values are `AttributeValue.Code`, not localized text, so switching language never changes filtering.
- A variant may omit an attribute; omission means "unknown", which **excludes** it from that filter (it does not mean "any").
- Repetition of one code inside a variant (multi-select attributes) is **not** allowed in v1 (`values` is scalar). A multi-valued need is modelled as several attributes or a comma-joined canonical value — a Phase 3 decision, recorded as an OD-44 sub-item.

## 5. Sorting and pagination

| Sort | Meaning | Indexable by |
|---|---|---|
| `relevance` | Text score, only meaningful with `q` | Trigram/FTS (OD-28) |
| `newest` | `Product.PublishedAt` desc | btree |
| `price_asc` / `price_desc` | Minimum active offer price of matching variants | derived aggregate (see §7) |
| `rating` | `Product` rating aggregate desc, then count desc | btree on materialized aggregate |
| `discount` | Percentage off `CompareAtPrice`, only when set | derived |

- Default sort: `relevance` when `q` is present, otherwise `newest`.
- Every sort is finalised with `Product.Id` so the cursor is stable.
- **Cursor only** for catalog collections (OD-20). The cursor encodes `(sortKey, productId, filterHash)`; a cursor replayed with different filters → `400 INVALID_CURSOR`.
- `limit` ≤ 48; `totalApprox` in `/search` is approximate and must not be used as a pagination total.

## 6. Facets

Request: `facets=color,brand,price,rating,inStock` (attribute codes plus the four built-ins). Response:

```json
{
  "facets": [
    { "key": "color", "labelAr": "اللون", "labelEn": "Color", "type": "Enum",
      "values": [ { "value": "red", "labelAr": "أحمر", "labelEn": "Red", "count": 42, "selected": false } ],
      "truncated": false },
    { "key": "price", "labelAr": "السعر", "labelEn": "Price", "type": "Range",
      "buckets": [ { "from": 0, "to": 500, "count": 12 }, { "from": 500, "to": 1500, "count": 30 } ] }
  ]
}
```

Rules:

- Facet counts are computed on the result set **with that facet's own filter removed** (standard faceted search); otherwise every unselected value would read `0`.
- Built-in facets: `brand`, `price` (configurable buckets), `rating` (1–5), `inStock`.
- Maximum **6** facets per request; maximum **20** values per enum facet (`truncated: true` beyond that, plus a `moreValuesQuery` hint). A category with 300 colours is a taxonomy problem, not a UI problem.
- Facet values are returned with **both** labels; clients never translate codes.
- `count` is the number of **products**, not variants or offers. A product counted twice is a bug.

## 7. Indexing implication for Phase 3 (required, not optional)

For this contract to meet its own performance promises, Phase 3 must provide:

| Need | Index / structure |
|---|---|
| Attribute containment (`@>`) and `->>` equality | **GIN** index on `product_variants.attributes` with `jsonb_path_ops` (smaller, faster for containment; note it does not support `?` key-existence — the contract does not require that) |
| Numeric range filters on hot attributes (`width_cm`, `voltage`, `capacity`) | btree **expression** indexes on `((attributes ->> 'width_cm')::numeric)` for the top-N filterable numeric attributes only; N is a measured, bounded list |
| Sort by price | a maintained `min_active_price` aggregate (materialized column or indexed view refreshed on offer change), because sorting by a join aggregate cannot use an index |
| Sort by rating | materialized `rating_average` / `rating_count` on `Product`, updated in the review transaction |
| Category browse | composite btree `(category_id, status, published_at desc)` |
| Arabic / English text | `pg_trgm` GIN on normalized `name_ar`/`name_en` (OD-28), plus a normalized search column |
| Deterministic cursors | the sort key + `id` must be covered by the same index as the filter when possible |

Consequences Phase 3 must accept, stated plainly:

1. **Every filterable attribute can cost an index.** `isFilterable` is therefore a capacity decision, capped per category (recommended ≤ 12), not a checkbox the admin can tick freely.
2. If `jsonb` filtering on a hot attribute cannot meet the latency target, the sanctioned fix is a **normalised `ProductVariantAttribute` table for that attribute set** (OD-44 option b), with a data migration. The API contract does not change: `attr.<code>=<op>:<value>` keeps working, which is exactly why the syntax is storage-independent.
3. Facet counting is the expensive half. Phase 3 must measure it; if it does not fit, the fallback is **cached facet counts per (category, filterHash) with a short TTL** — never silently dropping facets from the response.
4. `totalApprox` is not free either: it is an estimate from the index, not a `COUNT(*)` over a join.

## 8. Validation errors specific to filtering

| Situation | Code |
|---|---|
| Unknown key | `400 INVALID_FILTER` |
| Known attribute, not filterable in this category | `400 INVALID_FILTER` (with `detail` naming the code) |
| Bad operator for the data type | `400 INVALID_FILTER` |
| Non-numeric value on a numeric attribute | `400 INVALID_FILTER` |
| > 8 attribute filters, > 6 facets, > 20 facet values | `400 INVALID_FILTER` |
| Unsupported sort field | `400 INVALID_SORT` |
| Cursor with different filters/sort | `400 INVALID_CURSOR` |
