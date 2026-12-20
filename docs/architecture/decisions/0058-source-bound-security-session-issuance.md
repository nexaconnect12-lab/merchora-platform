# ADR 0058 — Source-bound security session issuance

Implemented on 2026-12-20 after [ADR 0057](0057-source-bound-security-sessions.md).

## Boundary

SourceBoundSecuritySessionIssuer accepts trusted generated security-management caller facts in owned disposable PostgreSQL schemas. It has no registration or HTTP endpoint. ManagedSessionIssuer shares the validation profile's SELECT projections, can lock scope and authority through marker columns and can insert only ReviewV2Sessions. It cannot update or delete sessions. ManagedSession remains responsible for validation and revocation. Neither profile has session-secret access.

The fixture retains these two review roles and audited source withdrawal. Other review, private and source-service credentials are retired. The source guard requires the off marker at epoch one. No real login, provider token acquisition or release, lifecycle command, broker, BFF, worker or shared migration is included.

## Commit and withdrawal

Acquire the shared schema admission lock and canonical participant roots before the shared scope and exclusive scoped authority row. Recheck the enrollment, authority, active scope, signed capabilities, purpose, audience, client, provider session digest, fresh MFA and source dependencies under those locks. The exclusive authority lock serializes the existing limit of 20 live sessions per enrollment generation. Expired and revoked rows do not count.

Generate an independent 256-bit private handle for each issuance. Persist its purpose, scope and admission-bound digest with the session pin at epoch one. The session expires at the earliest token, MFA, scope, authority, coverage or admission deadline, rounded down to PostgreSQL precision. Recheck eligibility and time after insertion and hold the locks through commit. Return the handle only on acknowledged success. JSON and normal string formatting omit it. Do not log the handle or forward it to a browser.

A withdrawal that obtains its exclusive root first prevents insertion. A committed session can precede withdrawal, which then prevents validation. Deny-only local revocation remains available. A failed commit acknowledgement can leave a bounded orphan row. Issuance creates distinct sessions and has no replay or recovery protocol.

## Verification

Run `node scripts/test-review-persistence.mjs --source-session-issuance` with Docker and the .NET SDK. The driver owns setup and cleanup. The 14 cases exercise validation and revocation, wrong caller and purpose, token and MFA deadlines, both withdrawal orders, source-wide withdrawal, authority loss, expiry while insertion waits, rollback, cancellation, the final concurrent slot, wrong key and overgrant, privilege isolation and credential fences.

Next recommended slice is disposable integration of issued security sessions with the guarded lifecycle read, confirmation and known-operation receipt projections. Keep token release, lifecycle mutation, broker, BFF, workers and managed activation off. Seller Phase 1 closeout remains separate.
