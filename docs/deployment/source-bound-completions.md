# Disposable source-bound completion validation

Scope: [ADR 0054](../architecture/decisions/0054-source-bound-completions.md). The adapter is unregistered; all managed scopes remain off and all nonparticipating profiles/hosts remain fenced.

```powershell
dotnet build Merchora.slnx -c Release -m:1
dotnet test tests/Merchora.Tests -c Release --no-build --filter "Category!=Live"
dotnet ef migrations has-pending-model-changes --project services/platform/Merchora.Infrastructure --configuration Release --no-build
node scripts/test-review-persistence.mjs --source-completions --no-build
node scripts/test-review-persistence.mjs --source-cutover --no-build
node apps/seller-web/tests/run-source-provider-network.mjs --cutover
```

Use the pinned SDK/Node/dependencies, Docker Engine, OpenSSL and Playwright Chromium. Build the whole solution before the genuine gate; do not rebuild while Windows test hosts hold its output assemblies. Use at most two concurrent database drivers. All provisioning/migrations target fresh owned loopback `admin_disposable` schemas and exact generated profiles; no shared database/source/provider/client change or host trust installation is authorized. Driver output suppresses raw SQL/private assertion/token diagnostics. Cleanup verifies owned resources as in the [staging runbook](staged-source-cutover.md).

Twenty new owned PostgreSQL cases cover atomic encrypted original pins and minimal receipts; concurrent exact replay; changed command/foreign actor denial; consent withdrawal before new work and after completion; replay under lost Complete/current Read; **observed database waits** for withdrawal-first and completion-first orderings; audit and receipt rollback/exact retry; source lock timeout/cancellation/release; dependency expiry and authority revocation after waits; wrong keys/foreign cases; exact privilege isolation and legacy fallback denial; historical unbound-operation rejection; source-generation withdrawal; immutable populated downgrade; empty migration round trip; overgrant/read loss; and a raw operation/completion/audit transaction that fails specifically for its missing source-bound receipt. Business snapshots, audit/reservation/receipt counts and off-state rows are checked. No sleep-only ordering or simulated commit is reported as a database wait.

The new deferred trigger is SECURITY INVOKER with fixed pg_catalog search path and no public EXECUTE. Existing immutable receipt/audit parents remain authoritative. Stored source bindings are encrypted with original-operation associated data, bounded and private; no audit SELECT is granted to runtime or receipt readers. Source roots remain SELECT-only for the new writer, which coordinates through the existing shared/exclusive advisory namespace. Schema admission-budget sharing is intentionally coarse and must not be transplanted into a production rollout without its own review.

The source-bound adapter is additional local SQL integration evidence, not a genuine browser completion/API/BFF gate. The genuine provider regression continues its nine original staged-source phases and owned cleanup; it does not dispatch this new adapter. CI registers the new database command; hosted success is not inferred. Exact executed results are recorded in [implementation status](../IMPLEMENTATION_STATUS.md).

Corrected attempts are excluded from final passes: tests initially tried to clone immutable parsed commands with record syntax, then used the existing wire parser; receipt DTO conversion and audit envelope lookup were corrected. A source self-withdrawal fixture now uses its exact bootstrap approval ID, and raw audit insertion explicitly binds jsonb. Older v2 downgrade tests now reapply successfully downgraded empty additions after a later populated migration refuses, before querying with the current model. No production validation was relaxed.

Next: separately implement source-bound decision writes/replay/receipts with current independent actor/completer locks and both withdrawal orderings. All API/BFF/worker activation, real approval/consent, external recovery and full deployment acceptance remain open. The fixed Phase 1 Seller boundary is unchanged.
