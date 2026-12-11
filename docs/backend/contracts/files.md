# Contract — Files (accepted PA-55…PA-57)

Status: **baseline** since 2026-12-08 (accepted in `05-decision-resolution.md` §3) · Owner module: `01-domain-model-proposed-additions.md` (`FileAsset`) · Slice: **S2**

These three routes were proposals; they are now part of the official contract because every `fileAssetId` field (`POST /vendor/documents`, product media, transfer proof, return/installation evidence, review media) has no way to be filled without them.

Storage rules are **not** repeated here: they are ADR-12 (private storage, `FileAsset`, signed URLs ≤5 min, scan state, ownership re-checked on every read, no credential in any response).

Entities: `FileAsset`, `UserAccount`, `Company` (ownership resolution only).

Shared DTOs:

- `FileAssetDto` — `{ id, purpose, fileName, mimeType, sizeBytes, checksum?, scanStatus: "Pending"|"Clean"|"Infected", visibility: "Private", createdAt, url?: string, urlExpiresAt?: string }`

---

#### `POST /files/uploads`

| Field | Value |
|---|---|
| Purpose | Declare an upload and receive a short-lived signed upload target |
| Access | any authenticated (`customer`, `business`, `vendor`, `admin`) |
| Request | `DeclareUploadRequest` — `purpose` (`ProductImage`\|`CompanyDocument`\|`TransferProof`\|`ReturnEvidence`\|`InstallationEvidence`\|`ReviewMedia`), `fileName`, `mimeType`, `sizeBytes`, `checksum?` |
| Response | `201` — `{ fileAssetId, upload: { url, method: "PUT", headers: {}, expiresAt }, expiresAt }` |
| Status codes | `201`, `400`, `401`, `403`, `413`, `415`, `429` |
| Error codes | `VALIDATION_ERROR`, `UNAUTHORIZED`, `FORBIDDEN` (purpose not allowed for the caller's role), `PAYLOAD_TOO_LARGE`, `UNSUPPORTED_MEDIA_TYPE`, `RATE_LIMITED` |
| Page / sort / filter | n/a |
| Idempotency | not keyed; each declaration creates a new `FileAsset` row in `Pending` |
| Transitions | `FileAsset`: `— → Pending` |
| Entities touched | `FileAsset`, `UserAccount` (owner), `AuditLog` |
| INV / RACE | OD-25, ADR-12; ownership is set from the caller, never from the body |

Rules: MIME allow-list per purpose (images for `ProductImage`/`ReviewMedia`, PDF/JPEG/PNG for documents and proofs), size cap per purpose. A purpose the caller's role may not use is `403`, not a silent downgrade. The declared size is re-checked after upload.

#### `POST /files/uploads/:id/complete`

| Field | Value |
|---|---|
| Purpose | Confirm the upload finished and start the scan |
| Access | the owner only |
| Request | `CompleteUploadRequest` — `checksum?`, `sizeBytes?` (server re-reads the object metadata; a mismatch is a `400`) |
| Response | `200 FileAssetDto` with `scanStatus: "Pending"` |
| Status codes | `200`, `400`, `401`, `403`, `404`, `409` |
| Error codes | `VALIDATION_ERROR`, `NOT_FOUND` (not the owner → `404`), `CONFLICT` (already completed), `UNSUPPORTED_MEDIA_TYPE` (actual type differs from the declaration) |
| Page / sort / filter | n/a |
| Idempotency | idempotent while `Pending`; a second complete returns the same state |
| Transitions | `FileAsset`: `Pending → Uploaded` (scan `Pending`) |
| Entities touched | `FileAsset`, `AuditLog` |
| INV / RACE | ADR-12; a `Pending` asset is never served to another user |

#### `GET /files/:id`

| Field | Value |
|---|---|
| Purpose | Metadata and a short-lived signed read URL |
| Access | the owner; or a caller authorised for the asset's purpose (admin for documents, the order's buyer/vendor for proofs and evidence) |
| Request | path `id` |
| Response | `200 FileAssetDto` with `url` + `urlExpiresAt` (≤5 minutes) |
| Status codes | `200`, `401`, `404`, `409` |
| Error codes | `NOT_FOUND` (not authorised → `404`, INV-02), `CONFLICT` (asset `Infected`, or still `Pending` for a non-owner) |
| Page / sort / filter | n/a |
| Idempotency | safe |
| Transitions | none |
| Entities touched | `FileAsset` |
| INV / RACE | OD-25, INV-02; the signed URL is **never** the authorisation — ownership is re-checked on every call |

---

## Route count impact

Official routes: **183** (150 baseline + 33 accepted). These three are `PA-55`…`PA-57` in `02-proposed-additions.md`, marked ACCEPTED there and in `05-decision-resolution.md` §3.

## Implementation note

Implemented in **S2** (2026-12-08) with their first consumer (company documents). Storage stays private: `FileAssetDto.visibility` is always `"Private"`, no route returns a permanent URL, the port `IFileStorage` can only mint a short-lived signed target, and no public bucket or static-file path exists in the API. ADR-12 makes the **storage vendor deployment configuration**, so the provider being unselected is not an open decision (OD-25 stays closed). A deployment supplies one `IFileStorage` implementation plus its own configuration; until one exists, so `POST /files/uploads` validates the declaration (purpose, MIME type, size cap) and then fails closed with `503 STORAGE_NOT_CONFIGURED` without writing a row; `POST /files/uploads/:id/complete` and `GET /files/:id` answer the same way after their ownership and state checks. `GET /files/:id` answers `404` for a file owned by another user. Upload is also counted in the address rate-limit bucket, because it is the only large-body `POST` a session can repeat, so it must not be a way around the address limit.
