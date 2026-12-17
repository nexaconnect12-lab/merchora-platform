# Isolated v2 business-review BFF and read-only UI

Subsequent owner amendment: [ADR 0037](../architecture/decisions/0037-isolated-v2-completion-intents.md) adds a separately enabled completion API/intent workflow; see its [runbook](isolated-v2-completion-intents.md). The original `--bff` profile and three-GET transport below remain independent and read-only. `REVIEW_WEB_COMPLETIONS` absent/0 disables all completion workflows; `REVIEW_WEB_COMMANDS=1` continues to reject configuration. Historical evidence below describes the delivered read-only slice.

Delivered under [ADR 0036](../architecture/decisions/0036-isolated-v2-review-bff.md), atop `f07289f`, 2026-12-17. [App README](../../apps/review-web/README.md), [production source](../../apps/review-web/lib/server.ts), [transport](../../apps/review-web/lib/api.ts), [wire projections](../../apps/review-web/lib/protocol.ts), [sessions](../../apps/review-web/lib/store.ts) and [browser driver](../../apps/seller-web/tests/review-v2-bff-browser.mjs).

## Execute only against owned generated resources

```powershell
npm --prefix apps/review-web ci --ignore-scripts --no-fund --audit=false
npm --prefix apps/review-web run check
npm --prefix apps/review-web test
npm --prefix apps/review-web run build
npm --prefix apps/review-web audit --omit=dev --audit-level=high
dotnet build Merchora.slnx -c Release --no-restore -m:1 -p:MSBuildEnableWorkloadResolver=false --verbosity quiet
node apps/seller-web/tests/run-review-v2-network.mjs --bff
dotnet test tests/Merchora.Tests/Merchora.Tests.csproj -c Release --no-build --filter 'Category!=Live' --verbosity quiet
node scripts/test-review-v2-reads.mjs --no-build
node scripts/test-review-persistence.mjs --v2 --no-build
node scripts/test-review-persistence.mjs --no-build
node scripts/test-admin-commands.mjs --no-build
node scripts/test-verification-database.mjs --no-build
```

The existing Seller test dependencies/Chromium and Docker/owned PKI helper are prerequisites. The combined runner creates generated realms, identities, MFA seeds, secrets, callbacks, PKI and PostgreSQL fixtures. No shared `.env`, client, database or trust installation is used. It starts the production Review Next process, scoped TLS web/API/identity edges, real Kestrel/YARP and SELECT-only API. Only auth sessions/transactions persist locally; no business database credentials enter the BFF. Owner controls remain on the private test pipe. See the [network runbook](genuine-v2-review-read-network.md) for loopback HTTP versus scoped TLS hop boundaries.

Executed on Windows: Review type check/production build and zero-vulnerability production audit; **10 new Review + 41 Seller/fixture + 29 Admin Node cases (80 total)**; Release solution build zero warnings/errors; **349 deterministic .NET** and **46 PostgreSQL integration cases**, zero skips. EF has no pending model changes. **All nine BFF browser phases plus seven genuine network phases pass** with Next **16.5.1**, Keycloak **26.4.7**, Chromium **159.0.8154.6**, .NET **10.0.11**, YARP **2.3.0** and PostgreSQL **17.7**. CI includes app checks/build/audit and the combined gate; hosted success is not claimed.

## Independent profile

| Server variable | Required generated value |
| --- | --- |
| `REVIEW_WEB_ISOLATED_TESTING` / `REVIEW_FIXTURE_ID` | Explicit `1` and the exact 32-hex owned fixture ID. Absent/disabled profile returns an unavailable workspace. |
| `REVIEW_WEB_ORIGIN`, `REVIEW_API_ORIGIN` | Distinct HTTPS `localhost` high-port origins, separate from the identity origin. |
| `REVIEW_OIDC_ISSUER`, `REVIEW_OIDC_CLIENT_ID` | Exact `/realms/merchora-review-admin-<fixture-id>` and `fixture-review-web-v2`. API audience stays `merchora-review-api-v2`. |
| `REVIEW_OIDC_CLIENT_SECRET` | Generated only for that disposable client; never sent to browsers. |
| `REVIEW_SESSION_KEY` | Independent 64-hex master key. A purpose-derived key encrypts storage; legacy known key reuse rejects configuration. |
| `REVIEW_SESSION_DATABASE` | Absolute private `review-v2-sessions.sqlite` in an existing owned directory, no symlink alias or known legacy database reuse. |
| `REVIEW_WEB_COMMANDS` | Absent/`0` only. `1` rejects configuration; no commands/intents exist. |

Cookies are exclusively `__Host-merchora-review-v2`, `...-login` and `...-challenge`, Secure/HttpOnly/SameSite=Lax with `/` path. App origins/keys/files, CSRF domain and encrypted purpose envelopes are independent of legacy Admin/Seller. Localhost cookies are not port-scoped by browsers; the fixture therefore validates names, key/envelope separation and Origin checks rather than claiming ports alone isolate cookies. No actual security-purpose BFF/session is implemented.

## Authentication and reads

Login is a deliberate same-Origin/action-CSRF POST with encrypted one-use state/nonce/S256 transaction. Code exchange and real JWKS checks require exact access and ID profiles, full fresh MFA, matching issuer+subject, ID nonce and Read role from only the business audience. Unknown/cross-purpose/duplicate roles, claim aliases, malformed times and wrong signatures deny. Tokens remain server-held and encrypted; refresh/ID tokens are not retained. Session validity ends at the earliest token expiry, five-minute MFA, ten-minute idle or thirty-minute absolute deadline. Restart retains valid records; wrong keys, expiry and purpose/client/issuer mismatch clear unusable sessions. No implicit reauthentication or API retry exists.

Callback creates authentication state only. There is no fourth global-access/queue API, so current database permission is checked when an explicit known reference is inspected. A current API 401/403 deletes the local session and clears its cookie on the redirect; sign-in never provisions grants or business records. Local logout removes session/transaction state before provider work, clears only this purpose's cookies/storage and then performs the exact generated provider logout/return flow. A saved cookie cannot restore a removed row.

The workspace accepts canonical seller/case references and, where needed, a completion or operation reference through bounded closed Origin/CSRF-protected forms. It redirects to canonical protected inspection pages. There is no enumeration/latest selection, automatic target carryover or business POST. The server constructs only:

- `GET /api/admin/v2/seller-verifications/{sellerId}/cases/{caseId}/review-context`
- `GET /api/admin/v2/seller-verifications/{sellerId}/cases/{caseId}/completions/{completionId}/context`
- `GET /api/admin/v2/seller-verifications/{sellerId}/cases/{caseId}/operations/{operationId}`

No free URLs, queries, tenant/scope overrides or legacy/security/Seller paths are accepted. Fetches have no-store/redirect denial/five-second bounds, only a server-built bearer and no browser cookie forwarding. Responses are streamed to a 16 KiB context/2 KiB receipt/error bound and checked for closed versioned fields, duplicates/escaped keys, UTF-8/depth, exact target/reference, canonical nonzero IDs, lossless Int64 strings, digest/code syntax, positive findings and UTC-microsecond timestamps. Current completion states and original receipts are rendered separately. An unavailable response never becomes noncommit evidence or a silent retry.

Only minimal server-rendered fields reach HTML. No bearer/client secret/subject/human mapping/private store policy, internal evidence version/provenance or raw exception is displayed. Current code/reference metadata is read-only and cannot replace approved real criteria/evidence; no approval/decision controls are shown. Native links avoid speculative reference enumeration; reload performs only the same authorized GET. CSP, exact Host/Origin, no-store and frame/referrer guards apply.

## Nine genuine browser phases

1. Disabled mode, invalid/cross-Origin auth CSRF and invalid callback fail closed.
2. Real provider password/TOTP/PKCE/nonce exchange admits an HttpOnly session; token/secret text is absent from browser HTML/storage and the session SQLite file has no raw token/handle.
3. All three reference forms inspect current case, known completion and original-actor-only recorded result; other actor's receipt remains unavailable. Backend observations contain only the exact GET allowlist. Full 22-table snapshots remain identical.
4. Lookup/logout CSRF and cross-Origin forms deny, 375px layout avoids horizontal overflow, and the browser never contacts the API origin or sends an API bearer.
5. Actual Next process restart preserves the encrypted session; wrong-key restart clears it; a legacy-name cookie cannot restore the review workspace.
6. Actual committed current-authority denial ends the session on the next inspection; explicit fixture-owner restoration is not a product reactivation workflow.
7. A separate genuine Read-only completer signs in in a fresh browser context and reads the original minimal receipt/revision.
8. After owner-controlled input staleness, current completion becomes Stale while the original receipt revision stays unchanged.
9. Protected real provider logout completes its confirmation/return; local cookie and row are removed, and replay of the saved cookie does not restore access.

The original seven genuine read-network phases also pass, preserving actual purpose/SQL privilege loss and recovery. One initial fixture account switch timed out with the earlier provider session; using a separate completer context fixed the test without relaxing authentication. Final complete runs pass. No screenshots/HAR/traces or private diagnostic dumps are retained; label/path/marker/PID-verified cleanup removes owned resources and private session/PKI files. Whole-driver hard-kill/orphan recovery is not claimed.

No API registration/schema/shared provider change, actual criteria/evidence/human enrollment/verification decision, v2 completion/decision/lifecycle writes, proof broker, supplier, outbox/worker, legacy cutover, native/physical-device/release activation or publication. Production key custody/rotation/abuse/rate/retention/restore and operational rollout remain separate. Legacy genuine BFF/command-browser and standalone legacy MFA gates were not rerun; their earlier evidence remains historical. The [VRI matrix](../testing/versioned-review-lifecycle-api.md) records partial read-BFF evidence and Phase 1 remains open.

Next recommended request: separately gated isolated v2 completion API and explicit encrypted BFF intents with generated synthetic criteria, exact bindings, deliberate confirmation, current authorization, original receipts/replay and conflict/uncertainty handling. Actual policy/evidence approval, decisions/lifecycle and shared activation remain separate.
