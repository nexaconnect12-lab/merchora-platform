# V2 decision and legacy cutover contract

Implemented isolated integration under [ADR 0038](../architecture/decisions/0038-isolated-v2-decisions-and-cutover-fences.md). This is not authorization to migrate shared data, enroll people, approve policy or activate real decisions.

## Current authority and effects

The [pure evaluator](../../services/platform/Merchora.Application/ReviewV2Decisions.cs) and [transactional adapter](../../services/platform/Merchora.Infrastructure/PostgresReviewV2Decisions.cs) intersect genuine signed business roles with current normalized scope/enrollment/grant/conflict facts. Identity is issuer plus subject. Approve binds the exact supplied v2 completion and every current seller/input/policy pin; both current people must remain eligible and independent by identity and human reference. Changes to completing grant revision, generation, lifecycle, conflict coverage, evidence, policy/input/seller revision, expiry or withdrawal invalidate eligibility. Reopen increments the seller revision, so old completions become stale without deleting their original receipts.

Case Suspend/Reopen rights come from separate typed role strings and generated `ReviewV2DecisionGrants` rows matching current enrollment, generation and grant revision. `ReviewCapability.SuspendAuthority`, legacy permission bits and unrelated audiences confer no case permission. Each new decision has exactly one kind-4 reservation, one audit, one immutable minimal receipt and one seller revision increment. Expected revision competition has one winner. Readiness, public profiles, ownership, tenant/store membership/settings, evidence/authority roots, legacy events and publication do not change.

Operation replay first requires current original-actor Read and target access; it does not require new Decide/Suspend/Reopen permission or fresh completion eligibility. All semantic inputs remain immutable. The same operation cannot be rebound to another completion, reason, action, actor, version or family. Missing/unavailable response is not proof of noncommit; a known-operation GET and explicit identical POST recover original facts. There is no automatic retry or BFF decision intent in this slice. Decision receipts are a distinct closed API variant; the existing completion-only Review UI does not reinterpret them.

## Reviewed cutover prerequisites

The [offline acceptance contract](../../services/platform/Merchora.Application/ReviewV2CutoverContract.cs) checks lossless nonterminal revisions, IDs and every prerequisite below. Supplied flags are trusted test inputs, not signed approvals or evidence. The API never calls this helper to activate a scope or creates a managed marker.

1. Inventory all legacy application versions, connection roles, clients, sessions, queues and cached receipts covering the scope. Stop preparation and dispatch; drain old hosts and in-flight reads/writes.
2. Resolve every uncertain legacy operation by its original actor/target/operation and immutable receipt. Never convert an old private intent into a v2 request or replace its operation ID silently.
3. Reconcile seller status/revision, complete ordered legacy history and global reservations. Preserve every event, identity key, original operation and receipt. No email relinking or modern completion backfill is permitted.
4. Independently approve the scope/case mapping, actual business criteria, evidence sources, human enrollment, separation, retention and operator record. Generated fixture success establishes none of those approvals.
5. Revoke old writer **and reader/receipt** access, deny old client sessions and verify from fresh and existing connections. Updated application filters alone cannot fence an old binary or direct SQL reader. Plan scoped role separation for shared databases rather than revoking unrelated services indiscriminately.
6. Only after a separately authorized operator review, hold the seller lock and insert a managed marker at the exact reconciled revision. Its database guard checks contiguous history and status chain; old ledger inserts then fail and roll back their transaction. Runtime cannot create/edit/remove this marker.
7. Provision and verify new narrowly scoped roles/roots, then deliberately open the separate decision flag. Recheck original read/replay access, denial propagation, privacy, exact effects and absence of legacy bypasses before service acceptance.

This repository has no shared cutover command, provider-session revoker, production credential controller or operational attestation verifier. Marker insertion in tests is explicit fixture-owner provisioning. A boolean `Ready` result cannot replace the operator steps or approve activation. Direct database status updates by the owner are not a supported product workflow.

## Failure and rollback

Managed marker insertion refuses missing/gapped/incoherent legacy history or a wrong expected revision. An old transaction holding the seller lock finishes before the marker can acquire it; the operator must reconcile its result before marking. Reads already running on old snapshots must be drained; application filtering is not retroactive cancellation.

After a marker or decision history exists, automatic downgrade refuses. Preserve history and forward-fix under separate review; never delete markers, lower revisions, reopen legacy writers or reset actor bindings as a recovery shortcut. Empty Down/up is tested only in owned resources. Recreated objects require explicit fixture/operator role provisioning; no runtime grant repair occurs. Legacy events and kind-0 reservations remain intact; v2 currently denies legacy receipt GET and rejects reusing those operation IDs. A future current-authority legacy receipt projection remains separately reviewed work.

The [execution runbook](../deployment/isolated-v2-decisions.md) separates tested application/SQL fence behavior and owned credential revocation from unexecuted shared multi-host/session cutover. Full VRI/operator/release gates remain open.
