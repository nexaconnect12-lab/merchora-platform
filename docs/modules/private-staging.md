
## Phase 9 · Staging slice 1 — Isolated Docker staging deployment

Release API and YARP run under Staging behind loopback Caddy HTTPS. PostgreSQL uses a fresh schema, scoped application role and migration script. A generated Keycloak container and scoped CA support both realms. The disposable run checks readiness and unauthenticated denial. Genuine browser authentication follows.
