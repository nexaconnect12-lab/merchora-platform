# Production Integration · Stage 11

Run `./scripts/test-android-split.ps1 -Device emulator-5560` with the serial of an empty, dedicated Android emulator. Follow the local Docker, cached live build, Flutter, Playwright and Seller web prerequisites in [platform validation](platform-validation.md). Reserve loopback ports 15884 and 15885. The default runner builds both clients and the live artifacts. Use `-NoBuild` only with matching builds.

## Deployment boundary

The runner starts the local Docker dependencies and creates a disposable LiveStack with an owned PostgreSQL schema. Two independent .NET application hosts serve the signed Customer and Seller requests through an allowlisted loopback bridge. They use the same migrated database. Setup uses the existing test seeder. Business requests carry role-specific signed JWTs, with distinct issuers, audiences and ephemeral RSA keys. The Seller Next.js session holds its token server-side. Flutter obtains its own credential using a separate temporary capability provisioned into app-private storage. The bridge forwards authorization without substituting a store member or buyer. Wrong-purpose credentials, missing authorization and cross-store reads must fail.

This is a local integration deployment. The API hosts run in the test process. Generated session bootstrap bypasses interactive login. The owned Keycloak infrastructure does not issue these fixture tokens. No public listener, production OIDC sign-in, shared provider changes, real payment processing, external dispatch, managed scopes, paid AI or publication are enabled. Use a trusted local test machine only. Uninstallation removes the app-private bootstrap. The fixture drops owned resources after validation. Data survives API host replacement within the run.

## Recovery checks

1. Place a two-store checkout and cancel one child. Dispose the first Customer API host, route to its replacement, stop Flutter and reopen the saved checkout.
2. Place the next checkout and accept both shares. Charge once. Settle the second store independently. Verify the Seller seven-day view, shipment, delivery, return request, receipt and refund through the browser. Compare the thirty-day view.
3. Cold-start Flutter again. Reopen the Seller API host. Verify the two inbox perspectives, exactly one charge, cancellation and return, a fully refunded THB 100 share, and one and two available units respectively. Retry the original sibling settlement and require THB 98 net, THB 2 fees and zero pending or refunded amounts. Recheck store isolation.

Run `./scripts/test-customer-shopping.ps1` separately for competing writers, rollback and timed request coverage. The [release assessment](../PHASE_9_CLOSEOUT.md) still requires signed clients, deployed identity lifecycle, TLS, independent process and infrastructure failure testing and owner approvals.

## Stage 11 · Unify signed Flutter and Seller checkout on PostgreSQL with host recovery

The Android and Seller browser run passed with generated signed identities, separate API hosts in one test process and one isolated PostgreSQL ledger. Customer host replacement, Seller reopen, refund and settlement replay, stock, inbox and dashboard checks passed. Seven PostgreSQL regressions, 17 Flutter tests, 130 Seller web tests and six inventory checks passed. The separate 80-request smoke run had zero errors and 119.34 ms p95. Interactive provider login, independent process failure, physical devices and production qualification remain open. Phase 9 launch stays on HOLD pending owner approval.
