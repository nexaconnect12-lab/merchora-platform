# Phase 9 isolated local Docker staging

From a trusted repository checkout, run `pwsh -File scripts/test-staging.ps1`. Use Windows current-user DPAPI, PowerShell 7, .NET 10 with restored solution and EF tool, Docker Linux containers, Node 24, installed Seller web dependencies and Playwright Chromium. The runner expects cached images for PostgreSQL 17 Alpine, ASP.NET 10, Caddy 2.11.9 Alpine, Keycloak 26.4.7, MinIO RELEASE.2025-07-23T15-54-02Z and mc RELEASE.2025-07-21T05-28-08Z. Exact tags are in `scripts/staging/stack.mjs`. Build output under ignored `.artifacts/staging` is mounted read-only. Run one build at a time.

## Deployment and identity

The runner creates an internal Docker network and publishes only a random loopback HTTPS port on Caddy. It resolves stage.merchora.invalid inside the isolated network and dedicated Chromium process. The private CA is scoped to the test clients, with a generated certificate key pin in Chromium. No host trust or DNS changes. Release binaries use the Staging environment. Keycloak uses disposable development mode with imported generated realms and users. Internal database and proxy hops are on the private network. This configuration is unsuitable for public ingress.

Browser sign-in uses the application client IDs and native redirect URIs. The test captures the authorization response in Chromium before OS handoff and exchanges the code with its PKCE verifier. It verifies Customer account identity through YARP, no-store responses and separation from Seller. No production users, credentials or client registrations are used. This does not exercise native AppAuth delivery, mobile vault access or physical hardware.

## Data protection and recovery

The simulated commerce API uses a dedicated database role. No live payment, delivery, AI invocation, marketplace dispatch or public listing occurs. The test provisions a synthetic private Seller store, records one invoice and ten holds, consumes one and releases one. It compares the original receipt and balance across API restart.

With fixture writes paused, the driver takes a bounded custom PostgreSQL archive in memory and restores to an empty second container. It compares ordered rows for migration history, identity and memberships, stores, commercial history, draft facts, evidence and media references. One generated original is copied by immutable object ID to a separate private bucket. A second API uses the restored data and verifies authorization and original bytes. A clone-only write proves independence.

[Operations validation](operations.md) retains three encrypted local recovery points and restores Keycloak from a separate PostgreSQL backup. The primary provider is stopped for this drill. Offsite backups, production-scale archives, point-in-time recovery, all media classes and external provider reconciliation require separate validation.

## Cleanup

Normal success and handled failure remove owned containers, anonymous volumes and network. After an abrupt host interruption inspect Docker resources labeled `merchora.stage`. Verify the exact run label and container IDs before any cleanup. Never prune unrelated resources. Do not share environment dumps, raw logs, callback URLs or generated tokens.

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

## Phase 9 · Staging slice 6 — Consolidated staging acceptance

Run `pwsh -File scripts/test-staging.ps1` for private Docker acceptance. Customer session logout and refresh denial, scoped database privileges, restart, recovery, foreign denial and cleanup passed. Commercial launch remains on hold. See the subsequent operations validation for retained backup and identity recovery controls. Physical testing stays deferred.
