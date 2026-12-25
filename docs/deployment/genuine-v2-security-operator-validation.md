# Genuine generated security operator validation

Delivered under [ADR 0044](../architecture/decisions/0044-genuine-v2-security-operator-validation.md), atop `dd9c72a`. This is an owned fixture gate for the [private security API](isolated-v2-security-lifecycle-api.md), not shared activation.

## Execute

Start Docker Desktop; use the installed repository .NET/Node/Playwright dependencies and Git OpenSSL on Windows. Run from the repository root:

```powershell
dotnet build Merchora.slnx -c Release --no-restore --verbosity quiet
dotnet ef migrations has-pending-model-changes --project services/platform/Merchora.Infrastructure --configuration Release --no-build
dotnet test tests/Merchora.Tests/Merchora.Tests.csproj -c Release --no-build --filter 'Category!=Live' --verbosity quiet
npm test --prefix apps/seller-web
node apps/seller-web/tests/run-review-v2-security-network.mjs
node apps/seller-web/tests/run-review-v2-network.mjs
node scripts/test-review-persistence.mjs --security-api --no-build
node scripts/test-review-persistence.mjs --lifecycle --no-build
node scripts/test-review-persistence.mjs --no-build
node scripts/test-review-persistence.mjs --v2 --no-build
node scripts/test-review-v2-reads.mjs --no-build
node scripts/test-admin-commands.mjs --no-build
node scripts/test-verification-database.mjs --no-build
```

Run browser gates sequentially. No shared `.env`, realm/client or development database changes are needed. Never add verbose framework/browser/HTTP diagnostics, screenshots, traces or token files. Failures expose only bounded phase/category/status codes; do not print private IPC bodies. An assertion, timeout, failed host exit or cleanup failure sets a failing exit code even after earlier phases pass.

## Executed evidence — 2026-12-18

Eight `SECURITY_V2_NETWORK_PASS` phases and ownership-checked cleanup passed against genuine pinned Keycloak **26.4.7**, PostgreSQL **17.7** and Chromium **159.0.8154.6**:

| Phase | Executed boundary |
| --- | --- |
| Provider/CA | Fresh owned labelled Keycloak, exact generated realms/version, scoped HTTPS discovery/JWKS; ambient-trust request rejects. |
| Browser MFA | Independent password/TOTP operators, wrong OTP denial, mandatory MFA even for weaker requested ACR, PKCE/state/nonce/access+ID checks, code replay denial and browser token/storage privacy. |
| Private host | Genuine discovery/JWKS verifier, direct pinned Kestrel mTLS, no-client-cert rejection, current security session and SELECT-only context. |
| Purpose/session isolation | Business, completer, candidate, legacy, public, ID and forged tokens deny; missing/borrowed session denies; fresh provider sid cannot reuse old local pin; password/client-credentials grants issue no application token. |
| Activation | BindIdentity, ValidateMfa, independent peer Review, Activate; concurrent exact operation produces one replay; changed binding conflicts; peer cannot read original receipt; exact replay survives removal of fresh-action authority. |
| Denial/recovery | Suspend drops the response after committed headers; known original receipt and byte-identical retry recover it. Revoke commits separate exact effects; external reconciliation remains Pending. |
| Current dependency | Current authority revocation blocks read and original retry; actual SELECT privilege loss returns generic 503; restoring the owned grant/privilege restores access. |
| Self-denial/privacy | Initial self-revocation succeeds, then old session cannot read/retry; peer context works but receipt remains original-actor private. Exact expected seven operations/audits/receipts, four consumptions/six denial obligations and unchanged business snapshots. |

Regressions passed: **430 deterministic .NET**, **100 owned PostgreSQL** (20 private security API + 19 lifecycle + 12 internal review + 10 reference/receipt + 23 business API + 8 Admin + 8 verification), **43 Seller web/fixture Node tests**, and the existing **seven genuine read-only network phases**. The latter confirms the optional generated security profile leaves existing provider behavior intact. Build/model consistency results are recorded in implementation status.

Integration corrections: generated enrollment lookup columns now follow genuine subjects alongside their payloads; denied provider grants accept Keycloak's HTTP 400/401 variants only with no token; fresh login waits for a new accepted TOTP time step rather than reusing an OTP. A timing-sensitive reauthentication run failed before that correction; the final gate passed. No failure was counted as successful validation.

## Private fixture and cleanup

The [runner](../../apps/seller-web/tests/run-review-v2-security-network.mjs) provisions only two nonce-named realms in its fresh labelled Keycloak container. The bootstrap credential can create/read those fixture resources only through the runner's finite provisioning allowlist; it is not supplied to the lifecycle API or a worker. Generated application clients have no direct/service grants.

The private stdin [host](../../tests/Merchora.AdminReadGate/Entry.cs) uses the [owned PostgreSQL fixture](../../tests/Merchora.Tests/Live/ReviewV2SecurityNetworkFixture.cs). No bearer/ID token is passed in argv, environment or files; Node keeps it in memory and sends it only over the service mTLS request. Private stdin contains independently verified session metadata and owner connection material. Private stdout contains bounded fixture references/metadata and is excluded from diagnostics. Do not forward this IPC to CI logs.

Generated CA trust is limited to Node/.NET document clients; Chromium permits only the generated identity certificate SPKI. The private Node client trusts the exact API certificate and holds the generated encrypted PFX/password. The API accepts only its exact configured client-certificate pin. No OS trust/certificate installation or insecure verification switch is used. Existing independent gates remain off outside fixtures.

Graceful host exit drops its exact generated schema/roles and deletes only marker-owned `server.pfx`, `service.pfx` and `owner`. The runner checks owned Docker labels before deleting its PostgreSQL/Keycloak containers and removes only the verified artifact directory. Failure cleanup uses the same ownership guards; no recursive deletion of computed unverified paths is allowed. Cleanup failures remain failures.

## Limits and next slice

Local sessions, consent, target proof roots/steps, source provenance, containment plans and grants are fixture-provisioned. Genuine candidate sign-in proves isolation only; it does not acquire a root or issue a proof. No BFF callback/session acquisition, confirmation UI, actual source approval/invalidation, worker delivery/logout/quiescence, multi-instance acknowledgment or actual reviewer decision is delivered. Shared Admin remains disabled with zero clients and production criteria remain empty. Phase 1 and all full LBI/VRI/operator gates remain open.

Next recommended request: isolated candidate-purpose MFA attestation-broker challenge/callback/session and bound step issuance with generated source/consent fixtures against the genuine owned stack. Retain separate real source, security confirmation BFF, audited source invalidation, external consumer and activation gates.
