# Isolated v2 business-review read validation

Progression: [ADR 0035](../architecture/decisions/0035-genuine-v2-review-read-network.md) now adds seven passing real generated Keycloak/MFA/TLS/Kestrel/YARP/PostgreSQL phases with purpose/privacy/owned cleanup and a focused pre-forward v2 raw-path fix. See the [network runbook](genuine-v2-review-read-network.md) for actual evidence. The TestServer evidence and unexecuted claims below retain ADR 0034's delivery-time boundary; BFF/write/real activation remain separate.

Scope: [ADR 0034](../architecture/decisions/0034-isolated-v2-business-review-reads.md), atop `dff9224`, 2026-12-17, Windows/.NET 10.0.11 and owned `postgres:17.7`. This is generated read-only execution; it does not activate shared Admin, real review policy or reviewers.

## Run the disposable gates

```powershell
dotnet build Merchora.slnx -c Release --no-restore -m:1 -p:MSBuildEnableWorkloadResolver=false --verbosity quiet
dotnet test tests/Merchora.Tests/Merchora.Tests.csproj -c Release --no-build --filter 'Category!=Live' --verbosity quiet
dotnet ef migrations has-pending-model-changes --project services/platform/Merchora.Infrastructure --configuration Release --no-build
node scripts/test-review-v2-reads.mjs --no-build
node scripts/test-review-persistence.mjs --v2 --no-build
node scripts/test-review-persistence.mjs --no-build
node scripts/test-admin-commands.mjs --no-build
node scripts/test-verification-database.mjs --no-build
```

Executed: Release build zero warnings/errors; **349 deterministic tests**, including **28 new v2 API tests**; **eight API/PostgreSQL**, **ten v2 persistence**, **12 existing review persistence**, **eight command API** and **eight legacy persistence/read** cases pass, zero skips. EF has no pending model changes; runner JavaScript syntax passes. CI includes the new gate; hosted success is not observed. No environment blocker remains.

The runner starts a fresh label-checked loopback PostgreSQL container with no volumes and random owner credentials in memory/environment. Each test provisions only `review_it_<32hex>` and matching NOINHERIT Reader/Completion fixture roles. Owner setup migrates, seeds synthetic policy/authority/input/public references and creates one generated completion before the API starts. Only Reader credentials enter API DI; the fixture writer is not an API service. The runtime has no migration/grant/provisioning path. Bounded captured diagnostics emit only case names/status, fixed failure types, SQLSTATE and source lines. All owned containers are removed; cleanup failure fails the gate.

## Host boundary and configuration

| Setting | Isolated requirement |
| --- | --- |
| `ReviewV2:ReadEnabled` | Explicit true; absent/false registers no v2 host/routes. Environment must be `VerificationTesting`. |
| `ReviewV2:FixtureId` | 32 lowercase hex characters belonging to the generated fixture. |
| `ReviewV2:Authority` | Exact `https://localhost:<owned high port>/realms/merchora-review-admin-<fixture-id>`. |
| `Identity:Authority` | Same origin, exact `merchora-review-public-<fixture-id>` realm; never added to the review scheme. |
| `ReviewV2:Client` | Exactly `fixture-review-web-v2`; audience/scheme are fixed `merchora-review-api-v2` / `VerificationReviewV2`. |
| `ReviewV2:ScopeId` | Canonical nonzero UUID of an existing server-owned scope root, never a caller tenant/scope claim or query parameter. |
| `ConnectionStrings:ReviewV2Reads` | Only loopback high-port `admin_disposable`, generated `review_reader_<fixture-id>`, `review_it_<fixture-id>`, generated password; no detailed/parameter logging or arbitrary options. Connection is rebuilt from allowed fields without pooling, two-second connect/five-second command bounds. |
| Legacy/v2 write flags and fallback connections | Legacy Admin/commands and v2 completion/decision/security/attestation flags must be false. Platform/legacy receipt/writer connections must be absent. Invalid/mixed/owner/shared profiles reject startup. |

The host registers only authentication, authorization, rate admission, startup Reader checks, `IReviewV2Reads` and liveness. Startup validates all actual table/column privileges, membership/ownership/DDL/definer boundaries and scope existence. An extra audit SELECT or mutable column grant rejects startup; later privilege loss/broadening returns generic 503. No runtime role receives audit/private settings SELECT or write rights. Default PostgreSQL system/temporary privileges are outside the existing table/column policy.

## Three read routes

Use `/api/admin/v2/seller-verifications/{sellerId}/cases/{caseId}` with exact lowercase UUIDs and no query/body:

- `/review-context`: current minimal binding/status, current public criterion/reference/outcome projection and permitted policy reason options. All known statuses/Int64 revisions can be inspected when policy/evidence are current; terminal/non-Pending revisions never advertise Reject. No legacy readiness fallback or private evidence content.
- `/completions/{completionId}/context`: inspect only that known v2 record; return Effective/Stale/Expired/Withdrawn and current binding. Approve appears only for effective current policy/input/completer facts and an independently eligible deciding human. It does not enable a write route or substitute for approved real review content.
- `/operations/{operationId}`: original actor plus current signed/granted Read; return only the committed Completion receipt. Other actor/unknown/foreign operation uses generic 404. Retired policy, changed input or lost Complete does not rebase/delete the original receipt.

No Seller/legacy API, completion/decision POST, lifecycle/security/candidate route, general authority/proof/supplier port or business writer is registered. The ordinary host retains its prior behavior when v2 is disabled. The new Reader implementation takes fresh repeatable snapshots, derives tenant/scope/case relationships from rows, checks finite current authority/enrollment/generation/conflict coverage and never mutates lock markers or business/review rows.

Closed wire validation bounds contexts to 16 KiB and receipts/errors to 2 KiB, preserves decimal revisions above 2^53 through Int64.MaxValue and UTC microsecond receipts, and excludes internal tenant/human/actor/evidence metadata. All responses are no-store, with fixed error bodies and no raw exceptions. GET aliases/queries/bodies reject; HEAD/POST and security/legacy surfaces do not dispatch. A 60/minute exact issuer+subject+business-purpose partition spans all three reads; rate denial has bounded Retry-After and no automatic retry. Requests have a ten-second linked deadline; actual SQL timeout returns 503, never Missing/noncommit evidence.

## Evidence boundaries

The 28 deterministic cases exercise production signature/profile/freshness/duplicate and escaped-claim parsing, wrong audience/client/token/MFA/role/signature denial, host/startup/default-off/DI isolation, raw-target/query/body checks, shared rate admission and malformed oversized projection suppression. Static test signing metadata and generated RSA keys are installed only by test factories; no production authentication bypass or private diagnostic hook exists.

The eight PostgreSQL cases cover exact scoped current review/completion states, self/same-human alternate-account denial, another scope's actual case/input root, foreign/conflicted/unknown targets, current grant/coverage/completer changes, original-actor historical receipts, bigint/terminal counters, missing/stale mappings, revoked/overbroad SELECT privileges, missing startup scope and an actual AccessExclusive read-lock timeout. Complete snapshots across all 22 fixture business/review tables stay identical after reads, including audits/reservations/private settings and lock markers; deliberate owner mutations are baselined separately. Stores remain Unpublished. No audit SELECT or writer fallback is used by the API.

This is TestServer plus genuine PostgreSQL and cryptographically valid generated test JWTs. It is not real Keycloak discovery/browser MFA, network Kestrel/YARP/TLS, signing rotation, BFF/session or operational release proof. No Node application/native or hosted result is claimed. Existing provider/browser evidence belongs to legacy profiles and cannot establish v2 validity. Real policy/criteria/provenance/human enrollment, supplier/broker/worker, legacy cutover, shared activation and publication stay open. See the [VRI matrix](../testing/versioned-review-lifecycle-api.md); no full row closes and Phase 1 remains open.

Next recommended request: genuine generated Keycloak/MFA and scoped TLS/Kestrel/YARP read validation against this SELECT-only profile, with exact default-off/purpose/Seller isolation, privacy and owned cleanup evidence. Keep BFF and all write/security/real activation separately authorized.
