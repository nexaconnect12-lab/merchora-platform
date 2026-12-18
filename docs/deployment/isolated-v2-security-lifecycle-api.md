# Isolated private v2 security lifecycle API validation

ADR 0044 progression: [genuine security validation](../deployment/genuine-v2-security-operator-validation.md) now passes eight real Keycloak operator-MFA/private mTLS/session-bound lifecycle phases, seven existing read-only network phases, 430 deterministic .NET, 100 PostgreSQL and 43 Seller web/fixture Node tests, with Release/EF checks and owned cleanup. This adds partial operator/provider evidence; candidate root/step/consent/source and local sessions remain owner fixtures. No candidate broker, BFF, audited source invalidation, external worker/quiescence or real approval gate is closed. Next recommended request: isolated candidate-purpose MFA attestation-broker challenge/callback/session and bound step issuance with generated source/consent fixtures against the genuine owned stack. Keep real source approval, security confirmation BFF, audited all-path source invalidation, external consumers and activation separate. Every full LBI/VRI/operator row and Phase 1 remains open. Earlier entries retain delivery-time scope.

Delivered under [ADR 0043](../architecture/decisions/0043-isolated-v2-security-lifecycle-api.md), atop `0d037d5`. The security API is generated-only and defaults off. No shared client/provider/database configuration or actual reviewer operation is activated.

## Build and owned gate

```powershell
dotnet build Merchora.slnx -c Release --no-restore --verbosity quiet
dotnet ef migrations has-pending-model-changes --project services/platform/Merchora.Infrastructure --configuration Release --no-build
dotnet test tests/Merchora.Tests/Merchora.Tests.csproj -c Release --no-build --filter 'Category!=Live' --verbosity quiet
node scripts/test-review-persistence.mjs --security-api --no-build
node scripts/test-review-persistence.mjs --lifecycle --no-build
node scripts/test-review-persistence.mjs --no-build
node scripts/test-review-persistence.mjs --v2 --no-build
node scripts/test-review-v2-reads.mjs --no-build
node scripts/test-admin-commands.mjs --no-build
node scripts/test-verification-database.mjs --no-build
```

Executed: Release build zero warnings/errors; no pending model changes; **430 deterministic tests** and **100 PostgreSQL cases** passed without skips: 20 security API + 19 lifecycle persistence + 12 internal review + 10 v2 reference/receipt + 23 business API + 8 Admin + 8 verification. The security cases use actual loopback Kestrel HTTPS/client-certificate handshakes, actual RSA-signed JWTs and real narrowly privileged PostgreSQL. Static fixture metadata replaces provider acquisition; no genuine Keycloak/browser MFA is claimed. Each driver removes its ownership-labelled container; certificate fixtures verify exact path/marker before deleting only known files. Failed-setup certificate artifacts were ownership-checked and removed after resolving Windows key-export/SChannel handling. No blocker remains for this isolated gate.

Static review: 31 intended files (18 Markdown, 12 C#, one driver), 364 resolving relative links, 20 registered API cases, unchanged LBI-01–24/VRI-01–20 IDs and passing credential-pattern/whitespace checks. No certificate fixture directory remains. Shared Admin stays disabled with zero clients; production reasons remain empty. No provider configuration, dependency, schema/migration, credential or generated build output is included.

## Independent profiles and private transport

The [settings](../../services/platform/Merchora.Api/ReviewV2SecuritySettings.cs) and [host](../../services/platform/Merchora.Api/ReviewV2SecurityHost.cs) accept only VerificationTesting, a 32-hex fixture ID, exact generated HTTPS localhost administrator/public issuers, exact security client and fixed configured scope. Business read/completion/decision, legacy Admin, broker flags and unrelated connections cannot be combined. No migration or role/client provisioning runs at startup.

| Setting | Generated-only boundary |
| --- | --- |
| `ReviewV2:SecurityEnabled` | Off unless explicitly requested in the fixture. Selects only the private security host and two GETs. |
| `ConnectionStrings:ReviewV2SecurityReads` | Exact loopback/high-port `admin_disposable`, `review_it_<id>`, `review_lifecyclereaderv2_<id>`, generated 64-hex password. Actual SELECT-only privileges/current managed scope validated at startup and on reads. |
| `ReviewV2:SecurityTransitionsEnabled` | Independently off. Requires same owned database/schema under `ConnectionStrings:ReviewV2Lifecycle` / `review_lifecyclev2_<id>` and a distinct 32-byte lower-hex `ReviewV2:SecurityProofKey`. Read-only mode rejects dangling writer/key configuration. |
| `ReviewV2:SecurityServiceCertificateSha256` | Exact full-DER SHA-256 pin of the generated private service certificate. Name `merchora-review-security-svc-<id>`, RSA >=2048, client-auth EKU only, non-CA/signing key use, current validity and lifetime <=30 minutes. No header-based certificate forwarding. |
| `ReviewV2:SecurityCertificatePath` / `SecurityCertificatePassword` | Only `<system temp>/merchora-review-security-<id>/server.pfx`, with matching 32-byte `owner` marker, bounded regular files and no reparse points. Short-lived server-auth certificate with exact API fixture name and generated password. No development-certificate fallback or host trust installation. |
| `ReviewV2:SecurityPort` | Explicit loopback HTTPS high port or 0 for owned ephemeral allocation. Custom endpoint/URL bindings reject. |

Both modes require a real pinned mTLS service and independently signed security-purpose bearer. Exact security audience/client/scheme are `merchora-review-security-api-v2`, `fixture-review-security-web-v2`, `VerificationReviewSecurityV2`. Signature/issuer/lifetime validation precedes the shared strict parser; single audience, exact client/token kind/roles, full MFA assurance/freshness, openid/provider session, duplicate/escaped claim rejection and no service-account/password/client-credentials impersonation apply. Existing business parsing retains its own fixed purpose/profile.

The private service supplies exactly one canonical 64-hex `X-Merchora-Private-Session` lookup hash. A valid certificate alone, valid bearer alone, guessed/copied header, another actor's session, candidate-purpose pin or revoked epoch grants no access. The database binds the hash to the current caller issuer+subject, provider-session digest, purpose/client, local-session validity and current enrollment/generation. It is not a browser input, cookie, developer bypass or substitute for current grants. The API never receives raw tokens from session storage, and never selects session secrets. Future BFF/broker callers must keep tokens/hash references server-held over this exact private channel.

## Closed API and transaction behavior

For `L=/api/admin/v2/reviewer-enrollments/{enrollmentId}`, register only `GET L/transition-context`, `GET L/operations/{operationId}` and, with the independent writer flag, `POST L/transitions`. Health is a stateless mTLS-only liveness route. No enumeration, confirmation UI/projection, broker challenge/minting, source, input, worker, business, legacy or Seller endpoint is registered.

GETs use the [SELECT-only projection](../../services/platform/Merchora.Infrastructure/PostgresReviewV2LifecycleReads.cs) and [typed application contracts](../../services/platform/Merchora.Application/ReviewV2LifecycleReads.cs). Context exposes only version/enrollment/generation/revision/state/authority digest/action+synthetic-reason requirements/reconciliation. It rechecks current source/proposer/reviewer/prospective grant and independent-review pins before offering Activate. Actions remain conditional on independently acquired target proof at submission. No provider identity/human/conflict/proof/audit/session information is serialized. Known receipts require current scoped security coverage and the original actor; unknown/other-actor/target share generic 404.

POST accepts only the existing closed v2 command, at most 4096 streamed bytes, exact reason `fixture_lifecycle`, canonical identifiers/Int64 strings and opaque proof references. Bad media, duplicate/injected fields, unknown-length oversize bodies and raw path/query aliases reject. The [existing transaction owner](../../services/platform/Merchora.Infrastructure/PostgresReviewV2Lifecycle.cs) rechecks current scope, session, normalized authorities, source epochs, prospective grant/review pins and stored encrypted step/root bindings under locks, then atomically commits consumption/state/audit/receipt/denial epochs/obligations. Audit includes verified caller assurance/authentication time and current actor grant/enrollment/generation/conflict/signed-capability metadata, never raw bearer/ID tokens. No external resolver commit or caller-provided transaction/proof object is accepted.

Exact committed replay precedes new action/proof eligibility but retains current original-actor security access. A denial receipt proves only the DB transition. Current reconciliation checks the complete approved obligation set and older related subject work; favorable probes, new receipts and expired leases do not hide unsafe delivery or clear recovery fences. Missing projection returns generic unavailable. Self-denial returns its initial receipt, then normal current-access checks can deny both replay and known receipt. GETs do not create intents, proofs, enrollment or audit events.

All responses use no-store and closed v2 validation; errors are minimal fixed JSON. Admission is a separate security-purpose 60/minute window with no queue. Exceptions/logging do not publish token, certificate/private-key, SQL, source or identity diagnostics. Read role cannot read proofs/session secrets/audit/business settings or write any table. Writer, broker/source acquisition and outbox services are not exposed through generic DI interfaces or fallback connections.

## Executed evidence and remaining gates

The [20 API cases](../../tests/Merchora.Tests/Live/ReviewV2SecurityApiDatabaseTests.cs) and [owned TLS/signing factory](../../tests/Merchora.Tests/ReviewV2SecurityFactory.cs) cover pinned/missing/wrong client certificates, exact signed purposes/MFA claims/duplicates, independent read mode, borrowed/revoked sessions, all six lifecycle actions, current reviewer loss, current-authorized concurrent replay, self-denial, original receipt privacy, actual authority waits/revocation, receipt/outbox rollback, wrong proof key, complete/older unsafe reconciliation, media/schema/streamed limits, startup overgrant/mixed flags and rate bounds. Unrelated business snapshots and exact audit/operation/consumption/effect counts are asserted. Windows imports use temporary user key containers without PersistKeySet; fixture-only exportability is used to create the PFX, not for production loading. No certificate store is modified.

This is partial LBI/VRI evidence, not end-to-end candidate/provider integration. Source/consent mappings, candidate MFA facts and private session roots are synthetic fixture-owner inputs. Static approved signing metadata proves actual signature validation, not discovery/real provider MFA/callback/logout. Audited source acquisition/withdrawal across all managed paths, genuine candidate broker/admission, encrypted security/candidate BFF acquisition/confirmation, genuine provider permissions/effects, multi-instance business SQLite invalidation, key/retention/restore/rate operations and real human/bootstrap/recovery remain open. No real enrollment, credential reset, actual logout/worker, shared cutover or publication occurs.

Next request: genuine generated Keycloak security-operator MFA and private TLS/session-bound lifecycle API validation against owned PostgreSQL, preserving purpose isolation, exact operation recovery, denial/privacy and owned cleanup. Candidate/broker acquisition, security BFF, source workflows and external consumers remain independently gated. Phase 1 and every full LBI/VRI row remain open.
