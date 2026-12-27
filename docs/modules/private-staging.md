
## Phase 9 · Staging slice 1 — Isolated Docker staging deployment

Release API and YARP run under Staging behind loopback Caddy HTTPS. PostgreSQL uses a fresh schema, scoped application role and migration script. A generated Keycloak container and scoped CA support both realms. The disposable run checks readiness and unauthenticated denial. Genuine browser authentication follows.

## Phase 9 · Staging slice 2 — Genuine Customer Keycloak integration

Generated Seller and Customer users authenticate in Chromium through private HTTPS with authorization code and S256 PKCE. The driver intercepts the exact native callback before OS dispatch. Both issuers use explicit basic, profile and email scopes and exclusive API audiences. Customer account read and bidirectional purpose rejection passed. This does not test physical callback delivery. Commerce follows.
