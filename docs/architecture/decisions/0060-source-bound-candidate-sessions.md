# ADR 0060 — Source-bound candidate sessions

Implemented on 2026-12-20 after [ADR 0059](0059-issued-security-session-lifecycle-reads.md).

## Boundary

SourceBoundCandidateSessions is a private, unregistered PostgreSQL adapter. It uses generated ReviewV2CandidateAuthentication facts and the existing candidate-attestation client, audience and fresh MFA rules. It creates no challenge, proof, operator authority, bearer token, session secret or lifecycle transition. No runtime endpoint, shared migration or real provider configuration is included.

The fixture owner seeds generated admissions and lifecycle history before retirement. Only CandidateIssuer, CandidateSession and audited source withdrawal credentials remain available to the tested paths. The issuer can insert session rows. The validator can update only revocation and epoch on those rows. Both use lock-marker privileges for scope, authority, containment, subject fence and lifecycle source locks. The private adapter selects the exact session. Neither role can access session secrets, challenges, proof roots, BFF or worker data. The off marker at epoch one is mandatory.

## Eligibility

Require the candidate's immutable actor, scope, enrollment, generation and human binding, current authenticated roots and assertion heads, exact lifecycle source provenance, active scope and unblocked containment and subject fence. The prospective authority must be inactive. IdentityBound requires admitted ValidateMfa, MfaValidated requires Review and IndependentlyReviewed requires Activate. Other states, including suspended recovery, fail closed. A session is never evidence of operation-specific consent or authority.

Generate a fresh 256-bit private handle and persist only a candidate-purpose digest bound to scope and admission with the session pin. The session ends at the earliest source, scope, caller or MFA deadline. Validation requires the exact candidate and provider session, live epoch-one pin and current eligibility. Denial checks the original purpose, provider session, participant and handle even after expiry or withdrawal. Revocation increments the epoch once. Sibling sessions remain untouched.

## Ordering

Hold shared admission and sorted source-root locks through commit. Lock the scope and authority before containment and lifecycle projections. Exclusive authority locking serializes the 20-live-session limit per enrollment generation. Validation and denial lock the exact session. Check time again after waits and insertion. A withdrawal that commits first prevents issuance and validation. A session issued first becomes ineligible after withdrawal. Denial remains possible in either order. No raw handle is returned on failure. Unacknowledged commits have no handle recovery.

## Acceptance

Run `node scripts/test-review-persistence.mjs --source-candidate-sessions` with Docker and the .NET SDK. The owned PostgreSQL gate covers six observed withdrawal queues, caller and admission boundaries, expiry, rollback, cancellation, concurrent session limits and revocation, source-wide withdrawal, recovery fences, key and privilege drift, credential retirement and unchanged history. No provider or browser dispatch occurs.

Next recommended slice is a disposable candidate challenge binding and read-only eligibility check using issued operator and candidate sessions. Keep proof creation, lifecycle commands, token release, BFF, workers and managed activation off. Seller Phase 1 closeout stays separate.
