# Disposable source admission and withdrawal persistence

[ADR 0049](../architecture/decisions/0049-disposable-source-admission-persistence.md) delivers unregistered S2 of the [source delivery plan](identity-source-consent-admission.md). There is no runtime flag, endpoint, DI service, provider/client configuration or source/BFF workflow to enable. Do not apply the migration or provision roles in shared databases. Use the repository's pinned SDK/Node versions and a running Docker engine.

```text
dotnet build Merchora.slnx -c Release -m:1
dotnet test tests/Merchora.Tests -c Release --no-build --filter "Category!=Live" --verbosity quiet
dotnet ef migrations has-pending-model-changes --project services/platform/Merchora.Infrastructure --configuration Release --no-build
node scripts/test-review-persistence.mjs --sources --no-build
```

The driver creates a fresh PostgreSQL 17.7 container using the existing owned fixture, generates passwords, migrates per-test `review_it_{id}` schemas and provisions `source_{profile}_{id}` roles with owner credentials only during setup. Labels/schema names/role suffixes/paths constrain cleanup; failure is surfaced. Raw framework/SQL/assertion diagnostics stay private, with only fixed case/category/SQLSTATE summaries emitted. Credentials/generated outputs are not committed. Build before starting owned .NET network hosts on Windows to avoid locked assemblies.

## Private adapter contract

`PostgresSourceStore` accepts only loopback `admin_disposable`, exact generated schema/login names, finite owned scopes, separate private codec and clock. Connection timeout is two seconds, statement timeout five, lock timeout two, and call deadline ten. Pooling is disabled. It never provisions trust, creates schemas/roles, applies migrations, performs HTTP, uses an owner fallback or invokes business/legacy APIs.

Owner fixtures supply encrypted source enrollments, consent policies, caller-owned acquisition pins, source/credential guard roots and separately enrolled withdrawal permits. Admission takes typed identity/consent assertions, reloads exact owner facts, re-evaluates S1 after locks and reserves source events/versions/acquisition atomically. An actor hash is exact issuer/subject; human/session pins still need the future authenticated private port. Hashes/digests and typed permits alone are not actual source/service identity evidence.

Current event heads are checked against normalized encrypted records. A later accepted version invalidates older admitted source-event eligibility within this adapter, retaining every original assertion/receipt. Existing consent/admission roots are not overwritten: renewed work needs fresh IDs and a fresh acquisition. Exact old-operation replay also requires current dependencies/heads. Wrong owner/session, missing dependencies, unavailable keys/privileges, changed payload and expired inputs never become a fresh admission or success.

`ManifestAsync` returns only an authorized current cohort digest/scopes/revision, rechecking source credentials, exact candidate consent owner or current incident caller dependencies. `WithdrawAsync` locks/rechecks that selection and commits a parented tombstone/epoch, reservation/audit/receipt, immutable member list and recovery-blocked manifest together. Source-wide coverage includes the enrolled source's scope ceiling, not just currently visible members. An admission that wins the race requires explicit fresh cohort selection; there is no automatic rebase. Self-denial can remove subsequent replay/preview access. Current independent incident authority can recover its own original receipt; no cross-actor bypass is supplied.

`ReadGuardAsync` is an isolated SELECT-only dependency projection, not a public/current-role API. It checks supplied scope/target/use and dependency facts plus current event heads in a coherent snapshot. S3 must authenticate callers; S4 must enumerate every DEP participant/path and enforce the appropriate final request/transaction authorization point. This slice does not make existing business/security/legacy sessions source-aware.

`MaterializeAsync` accepts only its narrow role, a known withdrawal operation and exact expected version, with batch size 1–16. The synthetic schema is limited to 128 retained admissions by coordinated application/database admission-budget checks, preserving the ability to withdraw every admitted cohort. Capacity rejects fresh work without evicting history or blocking exact replay. It advances cursor/child invalidation/history atomically, survives retries/restarts and records local materialization without clearing `RecoveryBlocked`. The manifest is durable pending/blocked invalidation work, not proof of provider delivery or session acknowledgment. No automatic worker runs. Production cohort sizing, distributed claims, provider permissions, session consumers and quiescence remain later gates.

## Database and delivery gates

Trust/assertions/audit/receipts/dependency links/members are append-only. Acquisition consumption is single-operation unique; event heads point to an existing immutable version. Tombstones carry an exact withdrawal operation parent; deferred checks require its audit/receipt/manifest. Cursor progress requires exact invalidated child materialization rows. Symmetric UUID fences protect old/current review versus source operations without granting cross-family SELECT. All added definer functions have fixed targets/search paths and revoked EXECUTE. Empty downgrade/upgrade preserves previous business history; any populated source table blocks downgrade.

Thirty-one new source PostgreSQL cases run with zero skips and verify encrypted private data, actual waits, both race outcomes, current credential/caller loss, two-way family fencing, rollback, CAS, nineteen-member/two-batch resumption, full-capacity withdrawal, privilege loss/overgrant, parent tampering and migration/history refusal. The separate `source-persistence` CI job registers this gate; registration is not hosted evidence. See implementation status for the completed regression totals.

Actual source signatures/mTLS/consent collection, source enrollment services, existing runtime denial, old-host cutover, key custody/retention/restore, real provider/session effects and shared activation remain unproved and unauthorized. Next is S3 private generated-source acquisition; Phase 1 Seller acceptance remains fixed and independent.
