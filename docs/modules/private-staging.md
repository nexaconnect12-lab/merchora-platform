
## Phase 9 · Staging slice 1 — Isolated Docker staging deployment

Release API and YARP run under Staging behind loopback Caddy HTTPS. PostgreSQL uses a fresh schema, scoped application role and migration script. A generated Keycloak container and scoped CA support both realms. The disposable run checks readiness and unauthenticated denial. Genuine browser authentication follows.

## Phase 9 · Staging slice 2 — Genuine Customer Keycloak integration

Generated Seller and Customer users authenticate in Chromium through private HTTPS with authorization code and S256 PKCE. The driver intercepts the exact native callback before OS dispatch. Both issuers use explicit basic, profile and email scopes and exclusive API audiences. Customer account read and bidirectional purpose rejection passed. This does not test physical callback delivery. Commerce follows.

## Phase 9 · Staging slice 3 — Persistent staging commerce

The generated Seller provisions an account and an unpublished store. A stranger is denied. Twelve concurrent attempts consume exactly ten available holds. Consume, release, changed replay, missing confirmation and original receipt replay are checked through HTTPS. Thirteen journal events and the billing view survive API restart. Backup and restore follow.

## Phase 9 · Staging slice 4 — PostgreSQL backup and independent restore

An in-memory custom-format pg_dump is restored transactionally to a fresh container. Eight table projections, migration history, exact replay, store privacy and foreign denial match through a second API. A clone-only hold raises its event count to fourteen while the source remains at thirteen. Private object recovery and final validation follow.

## Phase 9 · Staging slice 5 — Private media recovery

A Seller API upload created an immutable private PNG original in a dedicated MinIO container. A separate store received the archived bytes using the restored object ID. Both APIs returned the exact original for its owner and denied another Seller. The database comparison includes draft facts, evidence and media bindings. Final staging checks follow.
