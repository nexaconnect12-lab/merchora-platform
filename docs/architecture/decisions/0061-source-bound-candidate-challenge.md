# ADR 0061 — Read-only candidate challenge binding

Implemented on 2026-12-20 after [ADR 0060](0060-source-bound-candidate-sessions.md).

## Boundary

SourceBoundCandidateChallenges is a private, unregistered disposable adapter. BindAsync returns an opaque encrypted binding only on eligibility. EligibleAsync returns a boolean and fails closed on missing facts, invalid ciphertext, privilege drift and dependency loss. Both operations use the SELECT-only ChallengeReader role and read-only repeatable-read transactions. Normal JSON serialization and string formatting omit private request and binding data.

The fixture creates synthetic history before retiring credentials. Only operator and candidate session issuance and validation or denial, the dedicated challenge reader and audited source withdrawal participate. The managed marker must remain off at epoch one. The reader has no access to session secrets, proof roots, challenge storage or web intents. No broker, callback, token release, lifecycle mutation, BFF, worker or real provider is enabled.

## What is bound

The private envelope uses a dedicated generated key, schema and scope. Its digest covers the canonical lifecycle intent, separate MFA reference digest, operator and candidate session pin digests, both admission digests, authority revisions, signed capabilities, subject fence epoch and authentication times. A new local session cannot substitute for an original session even under the same provider login.

Only ValidateMfa, Review and Activate are eligible. Both sessions must be current in the same snapshot. Reuse the guarded lifecycle action, revision, admission, proposer and independent reviewer checks. Require candidate MFA and issuer, subject, provider, enrollment, generation, source and recovery checks. Reject any operation already recorded. The lifetime is at most 120 seconds and is capped by session, admission, caller, MFA and operator authority deadlines. Checking does not extend the binding.

Discard the first projection and repeat authorization on a new connection and snapshot under one deadline. Recompute and compare the binding on both passes. A withdrawal or revocation committed before the final snapshot denies release. A later commit may follow the read.

## Limits and acceptance

This stateless preview neither reserves a command nor records consent. Repeated checks are allowed. Separate eligible requests may obtain independent bindings. The reference is an input to the digest and confers no proof. No durable cancellation, challenge start, proof acquisition or consumption is claimed.

Run `node scripts/test-review-persistence.mjs --source-candidate-challenge` with Docker and the .NET SDK. The 18 cases cover three eligible edges, independence, purpose and session substitution, operation and reference mismatch, wrong scope and key, expiry, recovery fences, revocation, withdrawal, privileges, private output and unchanged history. All resources belong to the generated fixture.

Next recommended slice is disposable challenge reservation and deny-only cancellation under participant dependency locks, with withdrawal-order and rollback tests. Keep consent capture, broker callbacks, proof creation, token release, lifecycle writes, BFF, workers and managed activation off. Seller Phase 1 closeout stays separate.
