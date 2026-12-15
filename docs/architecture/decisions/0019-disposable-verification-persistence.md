# ADR 0019: Disposable verification persistence

Accepted 2026-12-15 for the owner's next slice after [ADR 0018](0018-pure-verification-decision-policy.md). This implements persistence and validates it only against generated disposable PostgreSQL fixtures. Real identity/MFA, runtime routes and administrator activation remain later gates.

## Schema and transaction

Migration 20261215102004 adds `SellerProfile.VerificationRevision`, initially zero, preserving current verification status and enum values. It adds one current `SellerVerificationCase` per seller, exact issuer/subject reviewer grants and independently reviewed conflict declarations with copied UUID arrays, plus `SellerVerificationEvents`. No grant/case/reviewer is seeded by migrations, sign-in, GET or onboarding. Existing onboarding explicitly inserts revision zero.

Ledger constraints require a valid named transition, bounded reason, increment-by-one revisions, unique operation UUID and unique resulting seller revision. Foreign keys bind seller/case and tenant records. The adapter derives tenant and founding profile from the persisted seller graph; submitted identities, previous statuses and resulting statuses are never accepted. Approval requires both completed review and `ReviewedRevision == VerificationRevision`; reopening cannot reuse an old completed review. Reviewer/case provisioning and lifecycle remain a future independently controlled process.

`PostgresVerificationDecisions` is not registered in the host. It creates a fresh context/transaction per call and locks, in order: operation UUID (transaction advisory lock), current grant (`FOR SHARE`), current declaration (`FOR SHARE`), seller (`FOR UPDATE`), current case (`FOR SHARE`). Advisory hash collisions only serialize unrelated operations; actual UUID equality binds receipts. Authorization operators must follow grant → declaration → seller → case ordering. Existing owner/tenant relationships have no update command and are not writable by this runtime role; introducing such a command requires coordinated locking/review.

After waiting, sample current server time, recheck trusted authentication plus current database facts and evaluate policy. Update status/revision using the expected revision/source predicate, then insert the event and commit. Failure/cancellation before commit rolls back both; there is no remote provider call, external event, automatic retry or outbox. Failed commit/connection loss is uncertain and requires deliberate exact readback. No stored proposal is accepted as write authorization.

An operation UUID is globally bound to exact actor, seller, case, expected revision, command and reason. Exact replay requires current fresh authentication, read permission and conflict-free eligible target; it returns the original minimal receipt without requiring a new decision grant or inserting anything. Changed accessible bindings conflict; inaccessible/conflicted targets deny before receipt lookup. Database timestamps are normalized to microseconds before initial receipt return so replay is identical. Receipt data excludes actor, conflict links and authentication evidence.

## Privilege and trust limits

The separate explicit `VerificationRuntimePrivileges.GrantAsync` operator helper refuses owner/superuser/role-management/schema-creation/inherited/member/previously table-privileged principals. It grants named-table SELECT, seller status/revision column UPDATE and ledger SELECT/INSERT only. PostgreSQL row locks also require UPDATE privilege: a non-authorizing `LockMarker` column on grants/declarations/cases permits locks without UPDATE on actual permissions, active state, relationships or review completion. That marker is ignored by every policy decision. No schema CREATE, unrelated business access, role management or audit UPDATE/DELETE/TRUNCATE is granted. Provisioning is not called automatically or run against a shared database in this slice.

This protects an append-only ledger from ordinary runtime modification/deletion; trusted application code still enforces authorized INSERT and state/audit atomicity. A compromised runtime can misuse its permitted INSERT/status UPDATE, and migration/database owners remain privileged. This is not cryptographic tamper-proof storage, a sandbox against arbitrary hostile SQL, RLS tenant isolation or a substitute for secret protection. Dedicated roles must have no additional database/PUBLIC grants, unsafe functions or owner memberships in their deployment. Production review criteria, retention/export/restore and role auditing require operational review.

Authentication records remain trusted-input contracts, not proof of signed tokens or actual MFA. Production reasons remain unconfigured/default deny. Public API authorization schemes, provider templates and clients are unchanged; no real approval or publication is enabled.

## Executed validation and next gate

Release build: zero warnings/errors. Deterministic suite: 104 passed, zero skips. PostgreSQL 17.7: seven opt-in tests passed, zero skips, with per-test generated schemas and non-owner roles in a new loopback-only container. EF reports no pending model changes. See [acceptance mapping](../../testing/seller-verification-administration.md), [runbook](../../deployment/seller-verification-database.md) and [status](../../IMPLEMENTATION_STATUS.md). The runner removed its owned container after success and assertion failure; hard interruption/cleanup-failure injection remain unexecuted.

Next: generated administrator realm/browser MFA proof, actual ACR/auth_time mapping, password-only/SSO downgrade and assurance expiry tests. API/BFF, managed reviewer enrollment/conflicts, real activation and publication are separate requested slices.
