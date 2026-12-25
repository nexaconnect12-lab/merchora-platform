# ADR 0067 — Read-only stored candidate MFA step eligibility

Accepted for disposable S4 validation on 2026-12-21. Follows [ADR 0066](0066-source-candidate-steps.md).

## Decision

Use an unregistered StepReader with SELECT on the existing guarded projections and proof tables. On the consumption table it can read only the reference digest. Require the original request, opaque challenge binding and separate proof key. Return a boolean. Deny on missing, stale, corrupt or unavailable evidence and on privilege drift.

Run the full projection in two separate read-only repeatable-read transactions under the shared deadline. Close the first snapshot before opening the second. Each pass rebuilds current operator, candidate, proposer and reviewer dependencies, issued sessions, allowed action and canonical command. Verify the reservation, consent, claim and source-specific root, including current source and reauthentication requirements.

Look up the exact original MFA reference digest. Check the stored row against the root, enrollment, generation, session, kind, source, expiry and withdrawal state. Reject any consumption marker. Open the source-specific step envelope and compare the authenticated expiry to the row. Apply the MFA step contract to the rebuilt proof binding and current time. Never derive a replacement or reuse the first snapshot's step.

## Acceptance and limits

Run `node scripts/test-review-persistence.mjs --source-step-reads`. Disposable owners seed a short-lived step, a step sealed for another scope and a synthetic consumption marker in separate cases. The reader cannot create those records. Test invalidation between snapshots and unchanged business and lifecycle history.

A positive read is advisory and may become stale immediately. No consumption command, lifecycle mutation, token release, provider exchange, BFF, worker or managed activation. Future consumption requires transactional revalidation and replay protection.
