# Database design

Development uses separate PostgreSQL databases/containers for platform business data and Keycloak identity data. Merchora stores no passwords. The current EF model contains only `StoreMemberships`: GUID ID, issuer (500), subject (200), tenant/store GUIDs, edit and approve flags; unique issuer/subject/tenant/store tuple.

An initial EF migration creates this authorization foundation. No user-controlled membership management endpoint exists. No memberships are seeded by default, so access is denied until trusted onboarding is implemented in Phase 1. The membership table is infrastructure-only and is never directly serialized.

Planned entities from the agreement include UserProfile (unique issuer+subject), CustomerProfile, SellerProfile, Tenant, TenantMember, Store, StoreMember, policy/configuration and subscription. Add tenant/store composite keys, ownership constraints and migrations as those aggregates are implemented. The current model has no tenant/store parent tables; trusted onboarding must establish those invariants before any grant endpoint is introduced.

Drafts are in-memory domain objects only. JSON provenance persistence, optimistic concurrency, media references and idempotent profile provisioning are later work. PostgreSQL migration execution and isolation tests require a running database; SQLite tests only verify relational query behavior.
