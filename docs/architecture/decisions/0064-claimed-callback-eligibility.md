# ADR 0064 — Read-only claimed candidate challenge eligibility

Accepted for disposable S4 validation on 2026-12-20. Follows [ADR 0063](0063-candidate-operation-consent.md).

## Decision

Use a private unregistered ClaimedReader with SELECT on the guarded lifecycle, challenge, consent and claim projections. Require the original request and a trusted synthetic callback pairing the opaque challenge binding with candidate authentication facts. The callback cannot replace the original session facts in the challenge digest.

In each of two independent read-only repeatable-read snapshots, rebuild current action eligibility, source admissions, authority, session pins and canonical operation binding. Require an unused lifecycle operation, a live uncancelled reservation and the exact sealed consent and claim for that reservation. Verify their digests, timestamps and scope. Ordinary challenge reads continue to reject claims.

Require the candidate-attestation client, audience and assurance, matching issuer and subject, the same provider session, and fresh authentication strictly after both claim and initial authentication. Equal timestamps fail closed. The first snapshot closes before the final check. Deny on missing data, drift or an unavailable projection.

## Consequences

A positive boolean may be read repeatedly. It confers no authority to write. The fixture supplies trusted correlation and authentication in memory. No provider protocol, replay cache, token release, proof minting, lifecycle mutation, BFF or worker is enabled. Managed scopes remain off.

Run `node scripts/test-review-persistence.mjs --source-claimed-callback` for the disposable acceptance gate. A future source-bound proof writer must independently revalidate under locks, consume the claim at most once and test withdrawal ordering and rollback.
