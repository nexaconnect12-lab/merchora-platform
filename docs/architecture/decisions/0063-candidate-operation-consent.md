# ADR 0063 — Candidate operation consent and one-shot challenge claim

Implemented on 2026-12-20 after [ADR 0062](0062-source-challenge-reservations.md).

## Boundary

SourceChallengeConsent is a private, unregistered adapter for generated sessions and disposable PostgreSQL. It accepts synthetic candidate choices. There is no browser, provider exchange, proof creation or consumption, token release, lifecycle transition, BFF, worker, DI registration or managed activation. Only the roles for issued sessions, challenge eligibility, reservation, cancellation, operation consent, claim and audited withdrawal participate in this fixture.

## Exact choice and claim

Consent requires affirmative confirmation of the current version, operation, enrollment, generation, revision, action and authority digest. An eligible preview alone is insufficient. The exact reserved envelope and both original sessions are required. The encrypted consent includes the choice, envelope digest, challenge digest, candidate provider session digest, authentication time and recording time. The challenge digest binds both local session pins, the two source admissions and canonical command including the separately pinned MFA reference. The choice never expands source consent or grants reviewer authority.

A repeated identical consent succeeds only while current and unclaimed. It leaves the original record untouched. Claim verifies the original encrypted consent and digest against current inputs. Only one claim can commit. Later attempts fail, including after a lost response. The read-only challenge check and reservation replay reject a claimed operation. Local cancellation remains available and cannot remove consent, undo the claim or permit reuse.

## Transactions and persistence

Both writes serialize on the operation lock and take the same ordered participant dependency, authority, enrollment, source and session locks as reservation. They recheck the guarded projection before and after insertion. An earlier withdrawal denies the write. A later withdrawal prevents subsequent use without erasing committed history. The claim transaction checks for an existing claim before inserting and can recheck eligibility against its own uncommitted insert.

The additive CandidateOperationConsent migration creates ReviewV2OperationConsents and ReviewV2ChallengeClaims. Separate generated roles can each insert only their own record type. Both tables are keyed by challenge hash. A composite foreign key pins the claim to the exact consent digest. Immutable triggers forbid updates and deletes. Downgrade refuses retained consent. This preserves the existing broker attempt counter and keeps the old broker credential retired. Migrations are exercised only in owned test databases.

## Acceptance

Run `node scripts/test-review-persistence.mjs --source-challenge-consent` with Docker and the .NET SDK. The 28 cases include sixteen observed withdrawal queues covering operator, candidate, separate proposer and independent reviewer for each write in both orders. Additional checks cover missing reservations, explicit choice mismatches, concurrent claims, session and operation substitution, cancellation, expiry, rollback, role separation, history protection and migration round trip.

Next recommended slice is a disposable, read-only check of claimed challenge eligibility against generated candidate MFA callback facts. Keep actual provider exchange, proof creation, token release, lifecycle writes, BFF, workers and managed activation off. Seller Phase 1 closeout stays separate.
