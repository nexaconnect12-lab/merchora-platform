# API design

| Endpoint | Access | Behavior |
| --- | --- | --- |
| `GET /health/live` | Local anonymous | Process health, no dependencies |
| `GET /health/ready` | Local anonymous | 200 only with matching migrations, required membership schema/index and valid reachable identity discovery/JWKS; otherwise generic 503 |
| `GET /openapi/v1.json` | Development only, API host | Generated OpenAPI |
| `GET /api/tenants/{tenantId}/stores/{storeId}/studio/access` | JWT + edit membership | 200 allowed; 401 unauthenticated; 403 unauthorized; 429 rate limit |

YARP forwards `/api/**` to port 5100. Health is per host; OpenAPI and dependency readiness are deliberately accessed on the API host. The gateway exposes its own liveness only and does not replace backend authorization. API readiness returns only `{"status":"ready"}` or `{"status":"not-ready"}`; it never exposes private rows, connection strings, keys or dependency exception details. Liveness excludes dependency checks. See [ADR 0002](architecture/decisions/0002-readiness-and-additive-identity-upgrade.md) for scope and timeout behavior.

JWTs must come from the configured public realm with `merchora-api` audience. There are no public product/customer DTOs and no draft, upload, pricing, payment or publication endpoints. Future APIs must use explicit request/response models, validate scope and never serialize domain entities containing seller-private information.
