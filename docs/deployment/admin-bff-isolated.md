# Isolated Admin BFF and review UI

The later [decision workflow runbook](admin-command-bff-isolated.md) adds a separate default-off command flag, encrypted persistent intents and controlled API/browser validation under ADR 0026. The real read-only gates below remain unchanged in scope; they do not exercise real command-browser transactions.

The later [PostgreSQL operations gate](admin-postgres-operations.md) adds `--bff --postgres` with a real SELECT-only PostgreSQL request connection and six additional failure/privacy phases (15 total), plus five separate real-container lifecycle scenarios. The original mode below remains SQLite and nine phases. Neither enables shared Admin or decisions.

Scope: [ADR 0022](../architecture/decisions/0022-isolated-admin-bff-review-ui.md). The separate app in `apps/admin-web` reads authorized verification cases and manages its own MFA sessions. It has no decision, onboarding, membership, policy-editing or publication actions. Shared Admin activation remains disabled.

## Build and test

From the repository root, with the pinned .NET SDK, Node, Docker, OpenSSL and Chromium prerequisites in the [MFA runbook](administrator-mfa-gate.md):

```powershell
npm --prefix apps/admin-web ci --ignore-scripts --no-fund --audit=false
npm --prefix apps/seller-web ci --ignore-scripts --no-fund --audit=false
npm --prefix apps/admin-web run check
npm --prefix apps/admin-web test
npm --prefix apps/admin-web run build
npm --prefix apps/seller-web run check
npm --prefix apps/seller-web test
npm --prefix apps/seller-web run build
dotnet build Merchora.slnx -c Release -m:1
dotnet test Merchora.slnx -c Release --no-build -m:1 --filter 'Category!=Live'
node apps/seller-web/tests/run-admin-mfa.mjs --bff
```

Install the pinned Playwright Chromium from `apps/seller-web` with `npx playwright install chromium` if needed; Linux CI uses `--with-deps`. Build before the live gate to avoid loaded Windows assembly/build locks. The existing `--api` provider/.NET gate and eight-test PostgreSQL gate remain independent checks. CI builds both web apps and runs both real-browser modes.

The driver starts only fresh named/labeled provider resources, a generated Kestrel API fixture, YARP, protected local session storage and the production Admin Next server. TLS trust is limited to an owned CA/leaf public-key pin and a dedicated Next process's NODE_EXTRA_CA_CERTS. Credentials are generated in memory or passed through child environment/stdin, never command arguments or artifacts uploaded for review. No shared `.env`, services, clients, business connections or host trust settings are used.

| Live phase | Executed assertions |
| --- | --- |
| Owned stack | Actual Kestrel API and YARP start on allocated loopback ports; Admin is served over scoped HTTPS. |
| Anonymous/session CSRF | Private pages redirect; login GET and forged/missing/duplicate/wrong-origin session actions deny. |
| Invalid callback | Wrong state/code cannot create a session. |
| Full MFA/queue | Browser password/OTP creates a Secure HttpOnly opaque cookie; tokens stay server-side; callback replay does not create another session. |
| Paging/detail/privacy | Opaque next page and minimal detail work; owner/submitter/related/ineligible cases hide; markup labels render as text. |
| Responsive/outage | Mobile viewport fits; failures show no old cards and explicit retry recovers. |
| Restart/revocation | Encrypted live sessions survive restart with the same key; current grant revocation clears local session/cookie and rejects old handles. |
| Expiry/renewal | Injected server-record expiry ends the session; explicit full MFA creates a different handle. |
| Logout/effects | Protected local/provider logout completes; old cookies fail; browser storage/requests contain no credentials and business graph/policies/status/revisions/audit/publication are unchanged. |

The browser API probes use CA-validated Node HTTPS requests with an owned cookie mirror, because the browser's leaf pin does not configure Playwright's independent request client. No global TLS disabling is used. Server/browser diagnostics print fixed stages/statuses only, without URLs, credentials, business labels, full callbacks or exception bodies. The UI test deliberately renders only generated fixture data and records no screenshots/HAR/traces.

## Isolated configuration

The driver supplies these private process settings; do not copy them into shared configuration:

| Setting | Required value/boundary |
| --- | --- |
| ADMIN_WEB_ISOLATED_TESTING | Exactly `1`; absent means unavailable. |
| ADMIN_WEB_ORIGIN / ADMIN_API_ORIGIN | Distinct HTTPS localhost origins; browser/UI and server-only gateway edge. |
| ADMIN_OIDC_ISSUER / CLIENT_ID | Generated `merchora-mfa-admin-<uuid>` realm and `fixture-admin-web` client only. |
| ADMIN_OIDC_CLIENT_SECRET | Generated confidential-client credential, server only. |
| ADMIN_SESSION_KEY / DATABASE | Independent 32-byte hex key and absolute SQLite path in the protected owned directory. |
| ADMIN_TEST_PAGE_SIZE | Optional 1–20, defaults to 20; driver uses 2 to exercise paging. |

Session lifetime ends at the earliest token expiry, five-minute assurance age, ten-minute idle or thirty-minute absolute cap. No refresh token or ID token is persisted. Login/logout require exact Origin plus an action/handle-bound CSRF token; callbacks require single-use state/nonce/PKCE. Real authorization is rechecked by the existing API for every displayed read. The app shares only an encrypted store primitive with Seller, not keys/databases/cookies/client roles.

Localhost cookie names are separate but cookies are host-scoped across ports; the owned fixture services are trusted. Real hosting needs separately reviewed domain/session/key isolation. No real reviewer enrollment, shared activation, decision commands or publication is authorized by this runbook.

Cleanup stops the owned Next/gateway/API processes, checks the generated container label and resolves the protected directory/marker before removing private files. Failed cleanup fails the gate. Normal success/assertion failure cleanup is observed; forced host interruption, ownership-tamper/cleanup-failure injection and production recovery remain unexecuted. Browser business fixtures use SQLite; actual PostgreSQL query/SELECT-only privilege evidence is separate. The later ADR 0023 gate covers the named PostgreSQL/failure cases; forced full-browser termination, production recovery and distributed operational controls remain open.
