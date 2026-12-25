# Disposable source-bound decision validation

Scope: [ADR 0055](../architecture/decisions/0055-source-bound-decisions.md). No runtime registration or managed-scope activation is included.

```powershell
dotnet build Merchora.slnx -c Release -m:1
dotnet test tests/Merchora.Tests -c Release --no-build --filter "Category!=Live"
dotnet ef migrations has-pending-model-changes --project services/platform/Merchora.Infrastructure --configuration Release --no-build
node scripts/test-review-persistence.mjs --source-decisions --no-build
node scripts/test-review-persistence.mjs --source-completions --no-build
node scripts/test-review-persistence.mjs --source-cutover --no-build
node apps/seller-web/tests/run-source-provider-network.mjs --cutover
```

Use the existing pinned SDK/Node/dependencies, Docker Engine, OpenSSL and Playwright Chromium. Build the whole solution before the genuine gate and avoid rebuilding while Windows test hosts hold its output. Run at most two PostgreSQL drivers concurrently. All migrations, generated roles/reviewers, source facts and decisions use fresh owned loopback `admin_disposable` schemas only. No shared database/provider/client/source changes or host trust installation are performed. Drivers suppress raw framework/SQL/private diagnostics, and the [staging cleanup rules](staged-source-cutover.md) verify exact resource ownership before removal.

The 25 new PostgreSQL cases cover encrypted independent original participant pins; exact receipt privacy; concurrent replay; changed command/foreign actor denial; actor and completer withdrawal before new approval, after a decision and on both observed queue orderings; audit/receipt/status rollback and retry; current completer revocation after a lock wait; timeout/cancellation/release; source expiry after a wait; all five transition edges; self-decision/wrong-key denial; lost Decide/current Read replay; narrow roles and legacy fallback fences; immutable populated downgrade; empty migration round trip; actor-only rejection after unrelated completer withdrawal; missing-receipt raw commit refusal; unbound historical operation rejection; and overgrant/source read loss. Assertions cover exact operation/audit/receipt counts, allowed seller revision changes, every other protected business projection and scope off-state. Queue orderings observe PostgreSQL lock waits, without timing-only assumptions.

The new adapter uses explicit trusted v2 caller facts and synthetic source/consent/authority fixtures. Its source-bound completion prerequisite is separately created through ADR 0054's guarded SQL adapter. It does not execute a genuine decision browser/API/BFF ceremony. The existing nine-phase genuine source/cutover regression checks retained provider/service/fence behavior and cleanup, not new decision dispatch. CI registration is not hosted execution. Exact local results are recorded in [implementation status](../IMPLEMENTATION_STATUS.md).

Encrypted decision bindings use distinct original-operation associated data and separate actor/completer admission FKs. Source sets and current mapped actor/scope are validated before union locking. Source tables remain SELECT-only to decisions, while business writes retain exact revision/transition/audit obligations. The additional deferred invoker obligation rejects a raw managed decision operation/audit transaction without a source-bound receipt. No current grant or replay path can infer authority from a historical result. Scopes stay off even after all observations are present.

Corrected attempts are excluded from final evidence: the generated synthetic reason catalog was changed to the policy constructor's rule sequence; parameterized cases use the repository's environment-gated facts so no absent database can silently pass. An early run passed all 21 initial cases but failed the driver's then-23-case count; the completed gate contains 25 cases. The inherited privilege matrix now recognizes the new narrow decision status columns; a raw status/revision update is separately rejected by the existing receipt obligation. Every managed read probe also enforces the independent participant guards when a receipt has source format one. No production check was loosened.

Next: separately add source-bound security lifecycle read/confirmation/known receipt projections, keeping mutation/broker/BFF/worker and external recovery paths fenced. Phase 1's fixed Seller evidence and pending owner closeout remain unchanged.
