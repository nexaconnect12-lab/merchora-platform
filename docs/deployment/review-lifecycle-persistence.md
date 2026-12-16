# Disposable policy/input/completion and reviewer-lifecycle persistence

Latest progression: [ADR 0033](../architecture/decisions/0033-disposable-v2-reference-receipt-persistence.md) adds two immutable projection tables and an unregistered completion extension with canonical v2 binding and public-reference resolution. The existing runner remains a separate 12-case regression; `--v2` selects ten new cases. Reader/Completion additionally select the two projections and Completion inserts receipts; Input/Lifecycle do not expand. See the [v2 runbook](v2-reference-receipt-persistence.md) for current counts and history-preserving downgrade limits. Historical evidence below retains its delivery-time boundary.

Progression: [ADR 0031](../architecture/decisions/0031-versioned-review-lifecycle-api-authority-design.md) now designs the missing [v2 API/authority gates](versioned-review-lifecycle-api.md); these are unimplemented and do not change this persistence runner or authorize its registration. Its schema/proof/receipt/decision/outbox gaps must close separately before corresponding APIs are enabled.

Scope: [ADR 0030](../architecture/decisions/0030-disposable-review-lifecycle-persistence.md), implementing persistence portions of the [review/lifecycle contract](../security/review-policy-completion-reviewer-lifecycle.md). No runtime service, HTTP route, provider client, shared migration or real reviewer/decision is enabled.

With Docker, pinned Node/.NET and the existing owned PostgreSQL helper available, from the repository root:

```powershell
dotnet build Merchora.slnx -c Release -m:1 -p:MSBuildEnableWorkloadResolver=false
dotnet test tests/Merchora.Tests/Merchora.Tests.csproj -c Release --no-build --filter "Category!=Live"
dotnet ef migrations has-pending-model-changes --project services/platform/Merchora.Infrastructure --configuration Release --no-build
node scripts/test-review-persistence.mjs --no-build
node scripts/test-admin-commands.mjs --no-build
node scripts/test-verification-database.mjs --no-build
```

Expect **12 new PostgreSQL scenarios**, **233 deterministic .NET cases**, and independent **eight command API + eight persistence/read database regressions**, no skips. Build before starting a live host on Windows. CI includes the new runner separately; hosted success is reported only when observed.

The runner starts a NEW label-checked loopback `postgres:17.7` container with `admin_disposable`, random owner credentials and no volumes, using the existing owned helper. Per-case owners migrate only generated `review_it_<32hex>` schemas and create NOINHERIT `review_<reader|completion|input|lifecycle>_<same suffix>` roles with random passwords. Owner connection material remains in fixture memory/environment, never request DI. Raw xUnit/SQL/private diagnostics stay in a bounded captured buffer; only case names, status, fixed categories/SQLSTATE and source-line numbers may be emitted. Container ownership/cleanup failure fails the gate. No screenshots, traces, private error artifacts or shared services are used.

## Twelve executed scenario boundaries

1. Atomic completion/reservation/audit, read-only eligibility/approval inspection, original-actor minimal receipt lookup and exact replay with only current Read after Complete removal; no new command permission fallback.
2. Two actual input updates at one revision: one winner, one conflict; new input revision invalidates the prior completion without changing business status or policies. Owner-forced disposable counters prove exact >2^53/bigint receipt storage, terminal Int64 revision and overflow denial.
3. Concurrent exact operation replay produces one completion/audit and one original receipt; changed completion ID and cross-kind reuse reject.
4. Persisted enrollment identity/MFA/independent review/activation, pending authority denial, completion by the newly activated generated actor, suspension/revocation and current-access/old-completion denial. Audit contains acting assurance/revisions and identity provenance, no raw tokens. Provider/session reconciliation remains a recorded obligation only.
5. Independent review pins target grant content/current operators; changed grant, revoked reviewer and even corrupt approval metadata for an expired prospective grant cannot activate it.
6. Actual grant-lock wait observes committed revocation; separate scope-lock wait samples an advanced clock and denies expired authentication after waiting.
7. Actual audit-trigger failures roll back completion, input revision and lifecycle projections/reservations; actual state-trigger failure rolls back its audit too.
8. Real two-second PostgreSQL lock timeout and caller cancellation leave no effects, followed by explicit exact-operation retry committing once.
9. Each login's `current_user` and complete privileges checked; direct private-business/audit reads, history/authority/business mutation, schema/business DDL and definer execution denied. Audit/event FK forgery and overbroad SELECT/owner profiles reject. Default PostgreSQL temporary/system privileges are outside these table/column restrictions.
10. Down/up migration and reapply preserve old business/ledger facts, backfill original operation reservations, explicitly re-provision disposable grants after OID changes, reserve later non-owner legacy events and roll back legacy status/event writes on a new-operation ID collision.
11. Foreign actor/binding and current hidden conflict denial; retired policy blocks new completion while original current-authorized replay/receipt remains read-only.
12. Policy retirement and input update committed during actual lock waits reject stale completion without an event.

## Data and privilege boundaries

| Profile | Intended authority |
| --- | --- |
| Reader | Required policy/authority/enrollment/input/completion/registry and minimal business SELECT. No audit payload SELECT, writes, business settings/user-profile access or DDL. |
| Completion | Reader data plus completion/reservation/audit INSERT and non-authorizing lock-column UPDATE only. No input, grant, enrollment, policy or seller status/revision writes. |
| Input | Required scope/input/registry and minimal case/seller/tenant SELECT, exact input revision/payload update and reservation/audit INSERT. No human enrollment/grant/completion reads/writes. Configured trusted producer/scope only; not a caller-facing ownership policy. |
| Lifecycle | Policy/scope/authority/enrollment/registry SELECT, narrow current state/revision/payload/digest projection updates, reservation/audit INSERT. No grant payload/identity/generation/coverage expansion or business writes. |

Definitions, initial grants/bootstrap/current scope and input roots are owner-provisioned fixture facts. JSON envelopes are private internal format 1, not HTTP contracts. The SQL-only seller lock column is unmapped in EF so legacy queries do not require this migration on shared databases. All new adapter connections require the generated disposable profile, validate actual privileges and have no migration/repair/owner fallback. The fixed legacy reservation trigger is an explicit, narrow owner-authority exception; runtime EXECUTE is revoked and it can only reserve a legacy event's operation, never grant authority.

Each new transaction is bounded by a ten-second linked deadline, two-second lock timeout and five-second statement timeout; reads use bounded read-only repeatable snapshots. Receipt access rechecks current fresh authority and exact original actor. New completion/lifecycle inputs include trusted authentication/MFA/provenance snapshots supplied by the test; no signature/provider ceremony is validated here. Input suppliers, policy activation and initial grant issuance have no application authentication workflow in this slice. A future integration must implement them before registration.

No shared migration is applied. This adapter is not connected to the existing command API's legacy readiness/grants, nor does it implement new verification decisions, evidence ingestion, grant expansion, provider disablement/session revocation/outbox dispatch, production logging/retention/restore, SQL COMMIT-ack loss or whole-driver hard-kill recovery. Do not interpret an absent receipt/error as proof no commit occurred. Use original-operation readback/replay deliberately; never allocate a replacement operation automatically. Stores stay unpublished and the [operator register](review-policy-reviewer-lifecycle.md) remains open.

Migration Down drops the new tables/history and is exercised only in disposable resources. It is not an approved operational rollback. A later real rollback must disable writes/revoke authority while preserving committed history, then follow a separately reviewed recovery plan.
