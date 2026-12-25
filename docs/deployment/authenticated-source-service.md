# Authenticated source admission and withdrawal service gate

ADR 0052 progression: [the genuine provider gate](genuine-source-provider-acquisition.md) now validates real Keycloak human MFA and source client credentials through a separate issued-token profile with exact opaque provider session binding. The fixture-issued gate below remains independently valid; real identity/source/consent approval, all-path cutover and external activation remain open.

Scope: [ADR 0051](../architecture/decisions/0051-authenticated-source-admission-withdrawal-service.md), a generated-only portion of [S3](identity-source-consent-admission.md). Do not enable this profile in shared resources or copy generated fixtures into real sources/human approvals.

```powershell
dotnet build Merchora.slnx -c Release -m:1
dotnet test tests/Merchora.Tests -c Release --no-build --filter "Category!=Live"
dotnet ef migrations has-pending-model-changes --project services/platform/Merchora.Infrastructure --configuration Release --no-build
node scripts/test-review-persistence.mjs --source-service --no-build
node scripts/test-review-persistence.mjs --source-acquisition --no-build
node scripts/test-review-persistence.mjs --sources --no-build
```

The safe driver provisions a uniquely owned loopback PostgreSQL container, never the shared development database. Each case owns generated roles/schema, independent source services, an isolated `SourceTesting` Kestrel host and fresh issuer/signing/client/server certificates. Owned certificate files live under the exact `merchora-source-service-<fixtureId>` temporary directory with an ownership marker, no reparse points and explicit known-file cleanup. The host disposes only its own services; no machine trust, development process, shared provider/client or unrelated data is changed. Driver output contains fixed case names/status/file/line/categories, never raw JWT/SQL/private payloads.

`SourceService:Enabled` defaults off. A dangling profile refuses startup. Enabled configuration requires the `SourceTesting` environment, exact generated ID, finite scope IDs, four separate incoming JWT/mTLS profiles, finite generated outgoing sources, independent private-store/server/source-client secrets, owned certificates and exactly Authentication/Acquisition/Admission/Withdrawal connections. Other Admin modes/connections, custom listeners and unsafe role grants refuse startup. No migration, source enrollment, permit/session provisioning, discovery URL or owner connection is exposed by the host. The test owner alone creates the private source roots/policies, independently admitted operator/incident dependencies and finite session/permit grants.

The five exact private POSTs are `prepare`, `acquire`, `admit`, `withdrawal-preview` and `withdraw`. They accept only known references and closed canonical wire records; they cannot override caller/human/scopes/dependencies. Withdrawal is deny-only and requires explicit confirmation of the original selected revision/epoch/cohort. Source/candidate self-denial cannot recover through ordinary replay; independently current incident replay remains exact. Successful admission/denial responses contain only operation/event/time/replay, not admitted identities, provenance, token or private session data. GET liveness creates nothing. No business/read/legacy/BFF/materializer/worker surface is enabled.

Executed evidence is recorded in implementation status: 20 new service integration cases and all 171 existing PostgreSQL cases pass (**191 total**, zero skips), as do 19 new deterministic cases within 592, Release/EF checks and owned cleanup. Exact source-authentication signatures and mTLS are real generated network checks; MFA claims are signed fixtures, not genuine provider/browser ceremony. Keep token/session/guard expiry tests distinct from actual credential acquisition. The source CI job invokes the service gate; hosted success is not inferred.

Corrected attempts: an unused fixture override field initially failed warnings-as-errors and was changed to a property. Initial service runs exposed repeated JWT validation attempting to reuse a cached signature provider backed by a disposed per-request RSA key. Per-key provider caching is now disabled and repeated positive validation is regression-tested. Those failing runs are not passing evidence. The final expanded gate retains all negative and exact-effect assertions.

Next separately requested gate: genuine generated Keycloak human MFA and source-service credential acquisition for these isolated purposes. Actual informed consent/identity evidence, full DEP-path integration/cutover, private BFF BindIdentity, provider/session consumers/acknowledgment/quiescence, restore/retention/key custody and owner activation remain separate. Phase 1's approved Seller development-foundation checklist is unchanged.
