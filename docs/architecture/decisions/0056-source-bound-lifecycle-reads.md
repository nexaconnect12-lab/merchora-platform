# ADR 0056 — Disposable source-bound security lifecycle reads

Implemented on 2026-12-20 after [ADR 0055](0055-source-bound-decisions.md).

## Boundary

SourceBoundLifecycleReads accepts trusted generated security caller facts and a local session digest. It supports only transition context, confirmation context and a single known operation on an exact enrollment. It has no registration, controller, credential creation or shared database migration. ManagedLifecycleReader adds six source projections to LifecycleReaderV2 with SELECT only. It cannot retrieve session secrets, proof roots, web intents or audit rows. Generic receipt access is denied.

## Authorization and release

Require current security purpose, assurance, signed and database capabilities, scoped issuer and subject, and matching provider and local session pins. Require current source dependencies and event heads for the acting operator, target, proposer and any recorded independent reviewer. The target may be pending. Its generated source pin uses the admission ID as provenance, admission revision and validity window, epoch zero and the exact identity assertion source and generation. This convention is confined to the fixture. Legacy unrelated pins fail closed.

The target admission caps displayed actions. Existing eligibility rules still apply. Confirmation exposes only the existing capability codes, enrollment coordinates and context digest. Receipt lookup requires the original actor, scope, enrollment, generation, admitted action and matching format-2 operation, event, revision and digest. Return the original minimal receipt even when a later lifecycle revision exists. This is a current authorization check on generated history. It establishes no historical source-bound write or replay guarantee.

Discard the initial successful projection and close its read-only repeatable-read transaction. After the test barrier, validate privileges again and rebuild in a new transaction under the same deadline. A withdrawal committed before the final snapshot prevents release. Later overlapping withdrawals can follow the read. No response confers mutation authority.

## Validation

Run `node scripts/test-review-persistence.mjs --source-lifecycle-reads` with Docker and the .NET SDK. The driver creates and removes owned PostgreSQL resources. Generated history precedes retirement of other review roles, private session, broker, source and outbox credentials and all source-service roles except audited withdrawal. The off marker remains mandatory. No API, browser, BFF or worker runs in this gate.

The 14 cases cover projections, original revision, foreign operations, purpose and session binding, provenance mismatch, action limits, operator, target, proposer and reviewer withdrawal, source withdrawal, expiry, session revocation, retirement and privilege drift. The fixed Seller Phase 1 boundary is unchanged.

Next recommended slice is disposable source-bound security session validation and revocation with withdrawal-order tests. Keep lifecycle mutation, broker, BFF, worker dispatch and managed scopes off.
