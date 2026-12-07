# API design

| Endpoint | Access | Behavior |
| --- | --- | --- |
| `GET /health/live` | Local anonymous | Process health, no dependencies |
| `GET /health/ready` | Local anonymous | 200 only with matching migrations, membership/profile schema and unique indexes, plus reachable valid discovery/JWKS; otherwise generic 503 |
| `GET /openapi/v1.json` | Development only, API host | Generated OpenAPI |
| `GET /api/account/profile` | JWT, self only | 200 with `{id, createdAt}`; 404 if not provisioned; 401/403 for absent/invalid identity; no creation side effect |
| `POST /api/account/profile` | JWT, self only, no body | 200 with the same persisted `{id, createdAt}` for new/existing profile; 400 for any body; 401/403 for absent/invalid identity; 429 at rate limit |
| `GET /api/seller/profile` | JWT, founding owner + membership | 200 with own seller/initial tenant view; 404 if absent/inaccessible; no writes |
| `POST /api/seller/onboarding` | JWT + existing shared profile | Body `{businessName}` only; 200 for new/same-name repeated onboarding; 409 profile_required or business_name_conflict; 403 revoked/inconsistent ownership; 400/415 invalid input |
| `GET /api/tenants/{tenantId}` | JWT + founding owner + Owner membership | 200 with owned tenant ID/name/created time; 404 for absent or inaccessible tenant |
| `POST /api/tenants/{tenantId}/stores` | JWT + current founding tenant owner | Body `{name, slug}` only; 200 for new/exact repeat, 400/415 invalid input, 403 inaccessible tenant or revoked store membership, 409 store_conflict, 429 rate limit |
| `GET /api/tenants/{tenantId}/stores/{storeId}` | JWT + tenant ownership + profile-linked store membership | 200 private store view; 404 missing or inaccessible; 401 unauthenticated, 429 rate limit |
| `GET /api/tenants/{tenantId}/stores/{storeId}/studio/access` | JWT + edit membership | 200 allowed; 401 unauthenticated; 403 unauthorized; 429 rate limit |

YARP forwards `/api/**` to port 5100. Health is per host; OpenAPI and dependency readiness are deliberately accessed on the API host. The gateway exposes its own liveness only and does not replace backend authorization. API readiness returns only `{"status":"ready"}` or `{"status":"not-ready"}`; it never exposes private rows, connection strings, keys or dependency exception details. Liveness excludes dependency checks. See [ADR 0002](architecture/decisions/0002-readiness-and-additive-identity-upgrade.md) for scope and timeout behavior.

JWTs must come from the configured public realm with `merchora-api` audience. There are no public product/customer DTOs and no draft, upload, pricing, payment or publication endpoints. Future APIs must use explicit request/response models, validate scope and never serialize domain entities containing seller-private information.

Account routes use exactly one bounded issuer and subject from the authenticated principal, never a request body/header/query identity or an app client ID. Query identity parameters have no selection effect; no endpoint accepts another profile's ID. Responses omit issuer, subject, contact details and business permissions. Provisioning has no store access side effect and is not seller onboarding. Email changes do not change profile identity or creation time. Both routes share the protected API's per-user rate limit.

Seller/tenant routes share that identity boundary and rate limit. Onboarding trims a 1–160-character business display name and rejects control characters/unknown properties. The view contains sellerProfileId, tenantId, businessName, verificationStatus and createdAt; verification is always PendingVerification on creation. It is not editable through retries. Missing shared profile is a 409 precondition and is never implicitly provisioned. No caller-supplied IDs/roles/statuses are accepted. Owner membership and seller/tenant ownership must both match before reads; failed/private lookups do not disclose another tenant's existence. Invalid JSON binding preserves client-error status with a generic invalid_request body rather than exposing exception details or returning 500.

Store routes accept no IDs/roles/permissions/publication fields in the body. Slugs normalize to lower-case ASCII with single interior hyphens, 3–63 characters; raw input is bounded at 63. Names use the business-name rule. Responses contain id, tenantId, name, slug, publicationStatus (Unpublished) and createdAt, without member/profile identity. A same-name normalized slug retry is idempotent only within the authorized tenant; other-tenant slug collisions and changed names share generic store_conflict. Removed membership is never repaired and permissions are never reset. Store reads and Studio access ignore all legacy StoreMemberships rows. Studio EditProducts/ApproveProducts do not authorize catalog publication. No public storefront, slug availability, store list/edit/delete or member administration endpoint is provided by this slice.
