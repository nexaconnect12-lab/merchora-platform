# ADR 0003 — Shared identity profile provisioning

Date: 2026-12-07. Status: accepted for the owner-authorized first Phase 1 slice.

Store a minimal global UserProfile with internal GUID, exact issuer/subject identity reference and UTC creation timestamp. Profiles are shared across public applications and independent of seller status, tenants and store memberships. Email, display name, application client ID and roles are not identity keys or profile fields in this slice. Issuer and subject have explicit length/format bounds, are never trimmed/normalized, and use PostgreSQL C collation with a unique compound index.

Provide authenticated self-only GET and bodyless POST at `/api/account/profile`. GET never creates a record; POST returns the same minimal DTO for new and existing records. Resolve one issuer and one subject from the validated principal, rejecting missing/ambiguous references. Do not accept client-selected identities, profile IDs or permission flags. No arbitrary profile lookup or listing endpoint exists.

Use a parameterized `INSERT ... ON CONFLICT (Issuer, Subject) DO NOTHING` followed by a scoped read, avoiding an exception-driven unique-violation race or a no-op UPDATE that changes timestamps/triggers. The unique index arbitrates concurrent creation. Read Committed/autocommit gives the follow-up read a new snapshot after the insert/conflict resolves. Future workflows introducing stronger transaction isolation or concurrent deletion must define their own transaction/retry semantics. Read the persisted row before responding so database timestamp precision is consistent across retries.

Provisioning is explicitly invoked after authentication, not an implicit write on guest browsing or every token validation. It grants no seller, tenant, store or subscription rights. Future onboarding must provision those through separately authorized business workflows. Extend schema readiness to require the new table/columns/identity index. Apply the additive migration explicitly during development deployment; do not auto-migrate in request handlers.

Tests cover domain bounds/UTC, sequential idempotence, missing/ambiguous identity, self-only access and body rejection, twelve concurrent real-token requests through direct API/YARP, shared Seller/Customer identity, changed email, distinct subjects/issuers/casing, native uniqueness and unchanged memberships. SQLite is the deterministic relational fixture; PostgreSQL is the concurrency/DDL authority.

Reference: [PostgreSQL 17 INSERT](https://www.postgresql.org/docs/17/sql-insert.html), [Read Committed semantics](https://www.postgresql.org/docs/17/transaction-iso.html).
