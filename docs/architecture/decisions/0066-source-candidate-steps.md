# ADR 0066 — Source-bound candidate MFA proof-step derivation

Accepted for disposable S4 validation on 2026-12-21. Follows [ADR 0065](0065-source-candidate-roots.md).

## Decision

The unregistered CandidateStep writer takes the original request and opaque binding. It accepts no replacement reference or callback. The challenge digest pins the canonical command and the original MFA reference separately. Rebuild the proof binding from current participants, enrollment generation, expected revision, authority context, action and operation.

Reuse the operation and budget locks, ordered dependency union, authority, enrollment, source and session locks. Validate the original challenge, operation consent and claim. Open the source-specific root and match its normalized fields, consent digest, candidate session, source and single allowed action. Require live authorization for the operator, candidate, proposer and independent reviewer where applicable.

Derive through the existing MFA contract. Bound the step by the root, operator session, source and two-minute limit. Seal it with a distinct envelope binding that covers the scope, root, operator session, source, reference digest, enrollment, generation and expiry. Read back the inserted values and repeat the guarded projection against the same derived step before commit.

Only the proof-step table gains an insert grant for this role. No other writer is enabled. The reference digest primary key and serialized check for prior steps on this root prevent duplicate issuance, including after withdrawal. A second eligible request conflicts. A failed transaction leaves the original root available for a fresh guarded retry.

## Acceptance and limits

Run `node scripts/test-review-persistence.mjs --source-candidate-steps`. Withdrawal first denies insertion. Step first preserves encrypted history and later withdrawal blocks further derivation. Verify rollback on both immediate and deferred errors.

Generated identities and disposable PostgreSQL only. The command returns no proof or reference. No replacement, consumption, lifecycle mutation, provider exchange, token release, BFF, worker or managed activation. Future consumption requires fresh dependency checks and atomic replay protection.
