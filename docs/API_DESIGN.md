# API design

| Endpoint | Access | Behavior |
| --- | --- | --- |
| `GET /health/live` | Local anonymous | Process health, no dependencies |
| `GET /health/ready` | Local anonymous | 200 if platform DB is reachable, otherwise 503 |
| `GET /openapi/v1.json` | Development only, API host | Generated OpenAPI |
| `GET /api/tenants/{tenantId}/stores/{storeId}/studio/access` | JWT + edit membership | 200 allowed; 401 unauthenticated; 403 unauthorized; 429 rate limit |

YARP forwards `/api/**` to port 5100. Health is per host; OpenAPI is deliberately accessed on the API host. The gateway does not replace backend authorization. Readiness currently checks DB connectivity, not schema migration or Keycloak availability.

JWTs must come from the configured public realm with `merchora-api` audience. There are no public product/customer DTOs and no draft, upload, pricing, payment or publication endpoints. Future APIs must use explicit request/response models, validate scope and never serialize domain entities containing seller-private information.
