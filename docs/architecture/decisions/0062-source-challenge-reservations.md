# ADR 0062 — Candidate challenge reservations and local cancellation

Implemented on 2026-12-20 after [ADR 0061](0061-source-bound-candidate-challenge.md).

## Boundary

The unregistered SourceChallengeReservations adapter accepts the original private challenge binding. It reuses ReviewV2Challenges without a migration. The operation ID determines a domain-separated row key. The binding digest identifies the exact encrypted envelope. Authenticated ciphertext binds that digest, both session hashes, enrollment generation, creation time and original deadline to the schema, scope and row key. Raw session handles and MFA references are never stored in the row.

ChallengeReserve can insert challenges and lock participant projections using marker columns. ChallengeCancel can update only Withdrawn on challenge rows and use a session lock marker. ChallengeReader gains SELECT on challenges to reject cancelled or substituted reservations. An unreserved preview still cannot confer mutation authority. The fixture retires unrelated credentials and retains only the required challenge roles, issued session roles and audited source withdrawal. The off marker at epoch one remains mandatory.

## Reservation

Take the operation advisory lock and schema challenge budget before the shared admission budget. Discover operator, candidate, proposer and any independent reviewer. Lock the distinct union of source roots in ordinal order, then scope, ordered authorities, subject fence, containment, enrollment, lifecycle source and both ordered local sessions. Reject enrollment changes during discovery. Re-evaluate the guarded projection in the same read-committed transaction before and after insertion. Hold locks through commit or rollback.

Withdrawal first denies reservation. Reservation first can commit, then withdrawal invalidates eligibility and subsequent retries. Exact replay requires current eligibility and never extends the deadline. A different envelope cannot replace a reserved operation. Limit live rows to 100 per schema and 20 per operator session. Count five creations per operator session in a rolling minute, including cancelled rows.

## Deny-only cancellation

Serialize on the same operation, then lock the original candidate admission dependencies and session. Require the exact scope, enrollment generation, actor, candidate purpose, provider session, local handle and original envelope. Denial remains available after expiry, local revocation or source withdrawal. Only the withdrawal bit changes, once. The reader rechecks reservation state on both snapshots. Sibling challenges, session rows, consent, proof and lifecycle history remain unchanged. No challenge start or proof consumption is possible here.

## Acceptance

Run `node scripts/test-review-persistence.mjs --source-challenge-reservations` with Docker and the .NET SDK. The owned gate exercises observed lock queues, competing and identical retries, isolated cancellation, role fences, expiry, rate limits, interrupted requests, rollback and exact retry. It uses generated facts and no browser or provider.

The expanded 26-case gate observes both orders between reservation and withdrawal for each operator, candidate, separate proposer and independent reviewer. It also queues candidate withdrawal behind a failing insert or cancellation. The withdrawal must complete after rollback with private history unchanged. A reservation retry then denies and an exact cancellation retry remains possible.

Next recommended slice is disposable operation-specific candidate consent and one-shot challenge claim with withdrawal-order and rollback tests. Keep provider exchange, proof creation, token release, lifecycle writes, BFF, workers and managed activation off. Seller Phase 1 closeout stays separate.
