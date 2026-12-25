# ADR 0068 — Transactional source-bound proof-step consumption

Accepted for disposable S4 validation on 2026-12-21. Follows [ADR 0067](0067-stored-step-eligibility.md).

## Decision

Use an unregistered StepConsumer role for generated ValidateMfa, Review and Activate requests only. It can insert operations, audits, lifecycle receipts and consumptions and update the necessary enrollment, authority and independent-review state. Proof, challenge, session and source contents remain protected. No generic lifecycle write, denial effect or scope enablement is granted.

Acquire the operation lock, the ordered participant dependency union, current authority and enrollment, and both issued sessions. Take the target authority exclusively for a new transition. Rebuild the guarded context and validate the exact original reservation, consent, claim, root, step, operation and reference. Apply the existing lifecycle evaluator and transaction-bound MFA consumption contract. The proof-step reader's earlier result is never sufficient.

Stage the same enrollment revision, authority projection, independent-review pin, operation, audit and receipt as the isolated lifecycle store. Insert the consumption in the same transaction. Its primary key prevents reference reuse and its foreign keys require the step and receipt. Recheck the guarded receipt projection, reference, root, original sessions, command digest, transaction identity and deadlines before commit. A failure rolls back the entire change. The existing schema suffices.

## Replay and ordering

An exact concurrent retry waits for the operation lock. A committed retry can return the same event and revision after proof expiry while current scoped dependencies and both original sessions remain valid. It must match the original challenge envelope and reference, including when the canonical command digest alone would match. It never advances the revision again. A changed reference conflicts.

Withdrawal first denies consumption. Consumption first preserves encrypted proof history, audit and receipt, but subsequent withdrawal suppresses replay. A denied retry does not establish whether an earlier attempt committed.

## Limits

Run `node scripts/test-review-persistence.mjs --source-step-consumption` for 19 disposable cases. No shared data, genuine provider, runtime endpoints, BFF, workers, unrelated lifecycle actions or managed activation. The generated Activate transition changes only the disposable reviewer fixture.
