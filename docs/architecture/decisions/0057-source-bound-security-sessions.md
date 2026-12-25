# ADR 0057 — Source-bound security session validation and revocation

Implemented on 2026-12-20 after [ADR 0056](0056-source-bound-lifecycle-reads.md).

## Scope

SourceBoundSecuritySessions is an unregistered PostgreSQL adapter for owned disposable schemas. The fixture owner seeds security-management pins with generated 256-bit private handles. The local digest covers a versioned purpose, scope, admission digest and handle. A legacy local digest or another admission cannot supply the same lookup. Caller facts are synthetic trusted inputs. No client, API, DI registration, login, secret retrieval, session issuance, refresh or provider logout is enabled.

ManagedSession has SELECT on scoped authority, enrollment, session and source guard projections. PostgreSQL row locks require limited update privileges. Only scope and authority lock markers and session Revoked and Epoch columns are updatable. The profile cannot insert sessions, read session secrets or access intent, proof, receipt, audit or worker data. Existing database guards prohibit restoring a revoked row. The adapter enforces exact row selection. The credential is private and must never be exposed as a general SQL interface.

## Ordering and outcomes

Both operations take the shared schema admission lock and canonical shared dependency roots before the exact session row lock. Validation also locks scope and authority before the session. Read committed isolation lets a waiting request observe a winning withdrawal or revocation. The off marker at epoch one is mandatory. Locks last through commit or rollback.

Validation checks purpose, client, audience, signed role mapping, MFA freshness, issuer and subject, provider and local session, enrollment generation, active scope, database capabilities and authenticated current source dependencies after lock waits. A validation that commits first can succeed. Withdrawal first denies validation even if the session row has not yet been revoked. Success conveys no reusable permission for later calls.

Local revocation requires the original bound handle, security profile, actor and provider session. This deny-only action survives authority loss, expiry and source withdrawal without treating those facts as current. It changes one row once and increments its epoch once. Repeated revocation succeeds without another write. A malformed binding, unavailable store or privilege drift never yields validation success. The result contains no session material. Source withdrawal remains separately audited. Local denial adds no lifecycle operation or provider effect.

## Acceptance

Run `node scripts/test-review-persistence.mjs --source-sessions` with Docker and the .NET SDK. The driver creates and removes owned PostgreSQL resources. The fixture retires other review roles, private roles and all source roles except audited withdrawal. No broker, BFF, lifecycle writer or worker runs. The 16 cases cover both withdrawal orders for both operations, authority loss, expiry, concurrent session revocation, assurance and purpose, exact targeting, idempotence, source-wide withdrawal, cancellation, rollback and privilege isolation.

Next recommended slice is disposable source-bound security session issuance with admission and withdrawal ordering. Keep token release, lifecycle mutation, broker, BFF, worker dispatch and managed scopes off. Seller Phase 1 closeout remains separate.
