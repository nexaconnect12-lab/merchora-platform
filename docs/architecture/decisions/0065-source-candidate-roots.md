# ADR 0065 — Source-bound candidate MFA proof roots

Accepted for disposable S4 validation on 2026-12-21. Follows [ADR 0064](0064-claimed-callback-eligibility.md).

## Decision

The caller supplies the original request and trusted generated callback. The private CandidateRoot role can insert proof roots and use the same lock markers as the claim writer. It cannot change sessions, claims, challenge counters or root history. The callback reader gains column-level SELECT on the root challenge hash solely to suppress consumed challenges.

Serialize on operation and candidate budget. Lock the ordered dependency union for operator, candidate, proposer and independent reviewer, then authority, enrollment, source and issued sessions. Rebuild guarded eligibility, validate sealed reservation, operation consent and claim, and require fresh MFA for the same provider session. A prior read result grants no write authority.

The existing unique challenge hash in ReviewV2ProofRoots is the consumption marker. Insert one encrypted row in the transaction, verify the stored values and recheck eligibility before commit. No separate flag or migration is needed. A second live attempt conflicts. Expiry, cancellation and withdrawal cannot reopen the challenge. An aborted transaction leaves no root and the claim can be retried while still eligible.

Bind the source-specific envelope to scope, challenge hash, issued candidate session, source digest and existing root coordinates. The payload covers exact consent, one action, candidate, generation and MFA times. Cap validity at the earliest reservation, session, source, authentication or token deadline. Reuse the candidate session. Return no proof or handle.

## Validation and limits

Run `node scripts/test-review-persistence.mjs --source-candidate-roots`. Withdrawal first denies insertion. Root first preserves encrypted history after withdrawal. Immediate insert and deferred commit failures must both roll back. The one-shot guarantee applies per challenge. Provider correlation is generated and trusted in this fixture.

No runtime registration, provider exchange, step derivation, token release, lifecycle mutation, BFF, worker or managed activation. Future proof-step work must recheck every dependency and the full original operation binding before use.
