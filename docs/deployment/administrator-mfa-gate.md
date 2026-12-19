# Disposable administrator MFA gate

The separate [complete command-browser gate](admin-command-browser.md) uses `--bff --postgres --commands` with genuine generated command roles, three PostgreSQL runtime roles and exact decision/audit effects. Ordinary modes retain their read-only roles/behavior. This fixture mode never changes shared Admin clients or real decisions.

The [PostgreSQL operations gate](admin-postgres-operations.md) additionally runs `--bff --postgres`, including generated-provider RSA signing rollover and cold identity outage. It changes only owned realms and uses exact fixed component-body scope; credentials/private output remain suppressed. Provider-only `--api`, SQLite `--bff` and the PostgreSQL mode remain distinct evidence.

Scope: [ADR 0020](../architecture/decisions/0020-disposable-administrator-browser-mfa.md). This is a test harness, not an Admin application or activation script. It never connects to shared Keycloak or business databases. The real `merchora-admin` template stays disabled with zero application clients.

## Run

Prerequisites: Node 24.19, running Docker, OpenSSL and the pinned Seller web test dependencies. On Windows the runner uses Git's bundled OpenSSL. From the repository root:

```powershell
npm --prefix apps/seller-web ci --ignore-scripts --no-fund --audit=false
```

Then in `apps/seller-web`:

```powershell
npx playwright install chromium
npm test
```

Back in the repository root:

```powershell
node apps/seller-web/tests/run-admin-mfa.mjs
```

Linux CI installs Chromium with `--with-deps`. The dedicated CI job has a ten-minute cap. The runner itself uses bounded requests/commands and browser waits. A normal run takes approximately one to two minutes because it waits for fresh TOTP periods and an actual short-lived token to expire. It prints nine fixed successful scenarios and fails on any missing assertion; there is no opt-in skip masquerading as a pass.

| Scenario | Required executed effect |
| --- | --- |
| Unenrolled user | Password reaches required OTP setup, never an authorization code before completion. |
| Wrong OTP/full MFA | Incorrect code stays on OTP form; correct code yields independently validated access and ID tokens. |
| SSO/lower ACR/replay | Existing session and lower ACR still require password plus OTP; prior OTP cannot complete another login. |
| Silent SSO | `prompt=none` returns interaction/login-required, without a code. |
| Full renewal | `prompt=login`, `max_age=0` and omitted ACR still require both factors and produce fresh auth time/tokens. |
| Token boundaries | ID token as access, wrong client/issuer/nonce and a modified signed token fail. |
| Password-only SSO | A valid alternate-client password login cannot bypass full MFA on the privileged client. |
| Public realm/disabled grants | A genuine public token is rejected; password/service-account grant attempts return 400/401 errors without tokens. |
| Actual expiry | A genuine ten-second access token is rejected after expiry plus the allowed clock tolerance. |

Only generated fixture credentials are enrolled through owned realm import. No OTP setup is completed for a real human, and no fixture claim creates a business grant. The Node verifier is test-only; .NET API/BFF authentication, application sessions, CSRF and grant/conflict integration are future implementation gates. Five-minute authentication-age/future/ambiguous-claim boundaries have deterministic synthetic-signature coverage, not real-provider clock manipulation.

## Isolation and cleanup

Each run starts one uniquely named/labeled digest-pinned Keycloak container, two generated realms and a headless Chromium context. No shared container, `.env`, running application, development certificate profile or business connection string is read or mutated. The browser can request only the owned HTTPS origin. Trust is limited to one generated CA/public-key pin; do not install it into a host trust store or use global TLS disabling.

Passwords, seeds, tokens, codes, complete callbacks, provider responses and browser diagnostics stay in memory. Generated TLS keys are in an ACL/mode-protected `.artifacts/admin-mfa/<generated-id>` directory. The gate deliberately suppresses exception bodies and private traces; troubleshoot fixed phases and bounded status codes without enabling raw provider/browser logging.

Cleanup closes the browser/proxy, verifies the exact generated container ownership label before removal, and verifies the generated private directory's resolved workspace path and marker before recursive removal. Cleanup failure fails the gate. SIGINT/SIGTERM request cleanup; forced process/host termination can prevent finally handlers. Normal successful and assertion-failed runs were observed to remove their owned container/private files. Forced interruption, ownership-tamper and cleanup-failure injection remain open; inspect only the specific recorded resource and its ownership marker before manual removal, never enumerate/delete arbitrary resources.

The separate --bff mode, after both web/solution builds, now executes [ADR 0022](../architecture/decisions/0022-isolated-admin-bff-review-ui.md) production Admin/Kestrel/YARP UI/session tests; see [its runbook](admin-bff-isolated.md). The optional --api mode, after a Release solution build, executes [ADR 0021](../architecture/decisions/0021-isolated-admin-verification-reads.md) real-token .NET authentication/read assertions as well; see the [read API runbook](admin-verification-reads.md). The basic invocation closes the disposable provider/browser proof only. It does not authorize shared provider activation, actual reviewer enrollment, production MFA recovery, real verification decisions, publication or deployment.
