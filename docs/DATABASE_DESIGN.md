# Database design

Development uses separate PostgreSQL databases/containers for platform business data and Keycloak identity data. Merchora stores no passwords. Current tables:

| Table | Columns and constraints |
| --- | --- |
| StoreMemberships | GUID ID, issuer (500), subject (200), tenant/store GUIDs, edit/approve flags; unique issuer+subject+tenant+store |
| UserProfiles | GUID ID, issuer (500), subject (200), CreatedAt (UTC timestamp with time zone); unique issuer+subject using exact PostgreSQL C collation |

The additive `SharedUserProfiles` migration creates the profile table/index without changing memberships. Provisioning uses parameterized conflict-safe insert plus read at default Read Committed/autocommit, returning the persisted winner's ID and creation time. Email/client ID/roles are not stored or used for matching. An identity profile is global across stores; it grants no business access. See [ADR 0003](architecture/decisions/0003-shared-profile-provisioning.md).

An initial EF migration creates this authorization foundation. No user-controlled membership management endpoint exists. No memberships are seeded by default, so access is denied until trusted onboarding is implemented in Phase 1. The membership table is infrastructure-only and is never directly serialized.

Remaining entities from the agreement include CustomerProfile, SellerProfile, Tenant, TenantMember, Store, StoreMember, policy/configuration and subscription. Add tenant/store composite keys, ownership constraints and migrations as those aggregates are implemented. The current model has no tenant/store parent tables; trusted onboarding must establish those invariants before any grant endpoint is introduced. Existing membership identity references will be reconciled with future profile-linked aggregates in that onboarding work, not silently migrated in this slice.

Drafts are in-memory domain objects only. JSON provenance persistence, optimistic concurrency and media references remain later work. PostgreSQL migration/concurrency/isolation tests require a running database; SQLite fixtures verify deterministic relational behavior. Readiness checks both required tables, current migration history and both identity uniqueness indexes, not only connectivity.
