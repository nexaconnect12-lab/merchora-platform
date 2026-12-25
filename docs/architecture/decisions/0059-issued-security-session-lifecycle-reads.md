# ADR 0059 — Issued security sessions for lifecycle reads

Implemented on 2026-12-20 after [ADR 0058](0058-source-bound-security-session-issuance.md). This replaces the managed reader input and fixture arrangement from [ADR 0056](0056-source-bound-lifecycle-reads.md).

## Private boundary

SourceBoundLifecycleReads accepts a private operator handle from SourceBoundSecuritySessionIssuer. It no longer implements the legacy digest-based reader interface. The separate legacy lifecycle reader remains unchanged for its own isolated tests and its credential is retired in this fixture. There is no new route, runtime registration, shared migration or bearer-token access.

The owner seeds synthetic history before staging. After staging only the managed issuer, validator and revoker, SELECT-only lifecycle reader and audited source withdrawal credentials participate. The reader never uses the other credentials. No lifecycle command, broker, BFF, worker or provider is dispatched. The managed marker must remain off at epoch one.

## Read semantics

For each read-only repeatable-read snapshot, resolve the caller's authority and authenticated current source admission. Derive the database lookup locally from the versioned security-session purpose, scope, admission digest and private handle. Never try the supplied value as a database digest. Require the exact actor, enrollment, generation, security purpose, client, provider session, active scope and epoch-one live session. Apply the issuer and validator's current assurance, capability and time checks.

Retain target provenance, proposer, reviewer and admission action checks. A known operation remains scoped to the original actor and enrollment. A current sibling session of that actor can read the original minimal receipt. A different operator cannot. No projection contains a session handle, provider digest or source binding.

Discard the initial successful projection and close its transaction. Rebuild on a fresh snapshot and check the operator and session deadlines again before returning. Withdrawal or revocation committed before the final snapshot prevents release. A later concurrent commit can follow the read. Reads never refresh sessions or confer permission to write.

## Acceptance

Run `node scripts/test-review-persistence.mjs --source-lifecycle-reads` with Docker and the .NET SDK. The 22-case disposable gate uses issued operator and reviewer handles throughout. It checks original receipt isolation, action limits, provenance, source withdrawal, authority loss, session revocation, sibling isolation, authentication freshness, expiry, epoch drift, digest substitution, SELECT-only grants, private fields and unchanged history. Generated caller facts do not establish real provider or browser readiness.

Next recommended slice is disposable source-bound candidate session issuance, validation and deny-only revocation with withdrawal-order tests. Keep proof acquisition, token release, lifecycle writes, BFF, workers and managed activation off. Seller Phase 1 closeout stays separate.
