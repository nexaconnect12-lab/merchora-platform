# Genuine generated v2 review-read network gate

Progression: [ADR 0036](../architecture/decisions/0036-isolated-v2-review-bff.md) adds optional `--bff` execution with production Review Next, independent encrypted sessions and nine genuine UI/MFA/logout phases while preserving all seven network phases. See the [BFF runbook](isolated-v2-review-bff.md). The original standalone gate and delivery-time boundaries below remain valid; no commands/shared activation follow.

Scope: [ADR 0035](../architecture/decisions/0035-genuine-v2-review-read-network.md), atop `3e423d4`, 2026-12-17. This gate validates generated read-only integration; it does not activate shared Admin or real review criteria/reviewers.

## Execute with owned resources only

```powershell
dotnet build Merchora.slnx -c Release --no-restore -m:1 -p:MSBuildEnableWorkloadResolver=false --verbosity quiet
node apps/seller-web/tests/run-review-v2-network.mjs
dotnet test tests/Merchora.Tests/Merchora.Tests.csproj -c Release --no-build --filter 'Category!=Live' --verbosity quiet
dotnet ef migrations has-pending-model-changes --project services/platform/Merchora.Infrastructure --configuration Release --no-build
npm --prefix apps/seller-web test
npm --prefix apps/admin-web test
node scripts/test-review-v2-reads.mjs --no-build
node scripts/test-review-persistence.mjs --v2 --no-build
node scripts/test-review-persistence.mjs --no-build
node scripts/test-admin-commands.mjs --no-build
node scripts/test-verification-database.mjs --no-build
node apps/seller-web/tests/run-admin-mfa.mjs --api
```

Requires Docker, existing project Node/.NET dependencies, Playwright Chromium and the existing owned OpenSSL/PKI helper. No shared `.env`, database, provider or client is read or changed. The runner uses pinned Keycloak `26.4.7` digest `sha256:9409c59bdfb65dbffa20b11e6f18b8abb9281d480c7ca402f51ed3d5977e6007` and an owned `postgres:17.7` container with no volumes. Passwords, seeds, client/bootstrap secrets and tokens remain generated and private; none is a command-line argument or printed artifact.

Executed on Windows: **seven complete network phases pass**, zero skips, with Chromium **159.0.8154.6**, .NET **10.0.11** and YARP **2.3.0**. Build zero warnings/errors; **349 deterministic .NET**, **eight v2 API + ten v2 persistence + 12 review persistence + eight command API + eight legacy persistence/read PostgreSQL cases (46 total)** and **41 Seller/fixture + 29 Admin Node cases (70 total)** pass, zero skips. Preserved **nine genuine legacy MFA scenarios and ADMIN_READ_API_PASS** pass. EF reports no pending model changes; runner syntax/diff checks pass. CI includes the independent gate with a 30-minute expanded MFA job; hosted success is not claimed.

## Actual topology and trust

```mermaid
flowchart LR
  Browser[Owned Chromium] -->|HTTPS, scoped SPKI| IdentityEdge[Owned identity TLS edge]
  IdentityEdge -->|HTTP loopback| Keycloak[Generated Keycloak container]
  Driver[Private test driver] -->|HTTPS, owned CA| ApiEdge[Owned API TLS edge]
  ApiEdge -->|HTTP loopback| YARP[YARP process]
  YARP -->|HTTP loopback| Kestrel[V2 read Kestrel]
  Kestrel -->|HTTPS, scoped CA and exact documents| IdentityEdge
  Kestrel -->|Reader login, loopback| PG[Owned PostgreSQL]
```

The separate direct Kestrel control uses HTTP loopback. No claim of end-to-end TLS on internal loopback hops is made. Node TLS verification, .NET custom-root/hostname validation and Chromium's exact owned leaf SPKI are scoped to these processes. Untrusted requests without the CA fail. No host trust store is modified, no `rejectUnauthorized:false` is used, and the genuine .NET branch retains real Authority/discovery/JWKS instead of static unit-test signing keys. Only the exact generated issuer's metadata and certificate endpoints can be fetched.

[Provider contract](../../apps/seller-web/tests/review-v2-provider-contract.mjs), [contract tests](../../apps/seller-web/tests/review-v2-provider-contract.test.mjs), [runner](../../apps/seller-web/tests/run-review-v2-network.mjs), [.NET stdin host](../../tests/Merchora.AdminReadGate/ReviewV2NetworkHost.cs), [reused fixture](../../tests/Merchora.Tests/Live/ReviewV2ApiDatabaseTests.cs), [scoped test CA handler](../../tests/Merchora.Tests/ReviewV2ApiTests.cs) and [gateway raw-path boundary](../../services/api-gateway/Merchora.Gateway/Program.cs).

The owner test process provisions only `review_it_<fixture-id>` in `admin_disposable` and matching generated NOINHERIT roles. It seeds a synthetic completion using trusted fixture authentication through the unregistered adapter before starting the API. That seed is not a genuine completion submission or real informed review. Runtime DI receives only the Reader connection; the owner setup/control object is outside HTTP services and accessible only over this owned child's stdin. The API cannot run migrations, grants, input changes, enrollment or business commands. `verify` checks actual `current_user`, full Reader privileges and denied SQL writes/private/audit reads/DDL.

## Seven executed phases

1. **Owned genuine provider and scoped CA:** create only two generated realms, confirm actual Keycloak version and discovery endpoints, read real JWKS and prove the owned certificate is rejected without scoped trust.
2. **Real password/TOTP/PKCE/nonce/replay and purpose tokens:** complete six fresh browser sign-ins: business reviewer, separate completer, security, candidate, legacy and public identity. All privileged profiles require actual OTP; wrong OTP fails and business password-level downgrade still prompts full MFA. Validate real access/ID signatures, exact issuer/audience/client/subject, state and ID nonce, no refresh tokens and authorization-code replay denial. Candidate has no API roles; completer has signed Read only.
3. **TLS/Kestrel/YARP/SELECT-only context:** start actual Kestrel with real discovery/backchannel CA, separate production YARP and owned TLS edge. Compare direct and gateway-backed minimal review projections and preserve revision `9007199254740993`. Verify Reader identity/permissions and all 22 business/review table snapshots, including audit/operations/private settings/lock markers.
4. **Purpose isolation:** valid genuine security/candidate/legacy/public access tokens all fail v2 business reads directly and through YARP. Valid business ID tokens and tampered signatures reject. Seller/legacy/write paths remain absent; password/client-credential token grants cannot mint access tokens. These are genuine alternate-profile signatures, not only forged negative controls.
5. **Known completion and original receipt:** current independent reviewer gets an Effective synthetic completion with advisory Approve; the separate original completer's genuine signed Read token alone can read the original minimal receipt. Another current reviewer, unknown completion and actual foreign-scope case/input roots remain hidden. Receipt revision/time are original database facts, not verification success or present eligibility.
6. **Current authority and actual Reader privilege failure:** owner-controlled generated grant revocation immediately denies Read. Owner restoration is a fixture control, not a lifecycle/reactivation API. Actual SQL SELECT revocation returns generic 503; explicitly restored grants recover. Verify no application row changed.
7. **Stale context, privacy and no-write recovery:** owner advances only the generated input revision; current reference context becomes unavailable and completion Stale, while original-actor receipt remains byte-equivalent. Direct Kestrel and YARP reject escaped paths, and queries reject. Browser local/session storage, callback HTML, API responses and bounded owned-process diagnostics expose no tokens, seeds, passwords, private marker text or actor UUIDs. Browsers contact only the owned identity origin and never send an API bearer. No screenshots/HAR/traces are retained. All 22-table snapshots remain unchanged between explicit owner controls; stores remain Unpublished.

## Forwarding fix and cleanup evidence

The initial genuine run reached six phases and exposed YARP normalization of an unreserved escaped path before origin validation. A v2-only raw-path gateway check now rejects escapes, backslashes, duplicate separators and traversal aliases before forwarding, with fixed no-store 400. Other route namespaces are unaffected. The final entire seven-phase run passes; a direct Kestrel escaped-path check also passes. An earlier owner-only `/serverinfo` response exceeded the generic fixture bound; it now uses the existing legacy fixture's separate 2 MiB owner metadata bound. API context/receipt limits were not enlarged. Partial attempts do not count as complete passes.

Provider deletion verifies exact container name and owner label; the PostgreSQL helper independently verifies its label. Only tracked child processes are stopped. Private PKI is created under the exact ACL-protected `.artifacts/admin-mfa/<owner-id>` path and deleted only after resolved-path, symlink and owner-marker checks. Cleanup errors fail the gate. Final owned v2/PostgreSQL/provider and private-artifact inventories are empty. Credentials and raw child/SQL/provider failures are never forwarded; only fixed phases/statuses/categories and version strings are emitted.

This gate does not prove hard-kill/orphan recovery, PostgreSQL power loss, production logging/rate/abuse/retention/backup operations, v2 signing-key rollover or BFF session loss. Legacy browser/BFF/command gates and physical-device/native/release work were not rerun. The [VRI matrix](../testing/versioned-review-lifecycle-api.md) records actual generated network portions; no complete row closes. Real criteria/evidence/source/human mappings remain owner decisions, not products of MFA. No shared migrations/provider clients, actual review decisions, write/security/broker/supplier/worker registration, shared activation or publication. Phase 1 remains open.

Next recommended request: isolated v2 business-review BFF/read-only UI with independent encrypted sessions, server-held tokens, deliberate MFA/logout and the exact three-GET allowlist, then validate that UI against this genuine owned stack. Keep writes/intents and real activation separately authorized.
