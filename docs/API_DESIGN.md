# API design

| Endpoint | Access | Behavior |
| --- | --- | --- |
| `GET /health/live` | Local anonymous | Process health, no dependencies |
| `GET /health/ready` | Local anonymous | 200 only with matching migrations, membership/profile schema and unique indexes, plus reachable valid discovery/JWKS; otherwise generic 503 |
| `GET /openapi/v1.json` | Development only, API host | Generated OpenAPI |
| `GET /api/account/profile` | JWT, self only | 200 with `{id, createdAt}`; 404 if not provisioned; 401/403 for absent/invalid identity; no creation side effect |
| `POST /api/account/profile` | JWT, self only, no body | 200 with the same persisted `{id, createdAt}` for new/existing profile; 400 for any body; 401/403 for absent/invalid identity; 429 at rate limit |
| `GET /api/tenants/{tenantId}/stores/{storeId}/studio/access` | JWT + edit membership | 200 allowed; 401 unauthenticated; 403 unauthorized; 429 rate limit |

YARP forwards `/api/**` to port 5100. Health is per host; OpenAPI and dependency readiness are deliberately accessed on the API host. The gateway exposes its own liveness only and does not replace backend authorization. API readiness returns only `{"status":"ready"}` or `{"status":"not-ready"}`; it never exposes private rows, connection strings, keys or dependency exception details. Liveness excludes dependency checks. See [ADR 0002](architecture/decisions/0002-readiness-and-additive-identity-upgrade.md) for scope and timeout behavior.

JWTs must come from the configured public realm with `merchora-api` audience. There are no public product/customer DTOs and no draft, upload, pricing, payment or publication endpoints. Future APIs must use explicit request/response models, validate scope and never serialize domain entities containing seller-private information.

Account routes use exactly one bounded issuer and subject from the authenticated principal, never a request body/header/query identity or an app client ID. Query identity parameters have no selection effect; no endpoint accepts another profile's ID. Responses omit issuer, subject, contact details and business permissions. Provisioning has no store access side effect and is not seller onboarding. Email changes do not change profile identity or creation time. Both routes share the protected API's per-user rate limit.
