# Database design

Development uses separate PostgreSQL databases/containers for platform business data and Keycloak identity data. Merchora stores no passwords. Current tables:

| Table | Columns and constraints |
| --- | --- |
| StoreMemberships | GUID ID, issuer (500), subject (200), tenant/store GUIDs, edit/approve flags; unique issuer+subject+tenant+store |
| UserProfiles | GUID ID, issuer (500), subject (200), CreatedAt (UTC timestamp with time zone); unique issuer+subject using exact PostgreSQL C collation |
| SellerProfiles | GUID ID; unique UserProfileId FK with restrict delete; verification-state check; UTC creation |
| Tenants | GUID ID; unique SellerProfileId FK for initial onboarding tenant; 160-character business display name; UTC creation |
| TenantMembers | composite TenantId/UserProfileId PK, restrict-delete FKs; Owner role check; filtered unique TenantId for one owner; UTC creation |

The additive `SharedUserProfiles` migration creates the profile table/index without changing memberships. Provisioning uses parameterized conflict-safe insert plus read at default Read Committed/autocommit, returning the persisted winner's ID and creation time. Email/client ID/roles are not stored or used for matching. An identity profile is global across stores; it grants no business access. See [ADR 0003](architecture/decisions/0003-shared-profile-provisioning.md).

The additive seller-onboarding migration creates the three business tables and constraints without changing profiles or legacy StoreMemberships rows. Explicit onboarding transactionally creates exactly one pending seller/initial tenant/owner; unique seller identity prevents concurrent duplication. Default Read Committed snapshots read the winning committed graph on retries. Existing/revoked memberships are never auto-repaired. Business name changes require another workflow. See [ADR 0004](architecture/decisions/0004-explicit-seller-onboarding.md).

Remaining entities include CustomerProfile, Store, StoreMember, policy/configuration and subscription. StoreMemberships is still the legacy issuer/subject/tenant/store authorization skeleton with no store-parent FKs or external grant endpoint; reconcile it deliberately during store creation rather than silently adopting old rows. Tenant metadata requires both seller-founder identity and explicit Owner membership, even if an invalid foreign-owner row exists. Invitations, other roles, transfers and multiple-business creation are not supported by this initial one-tenant-per-seller model.

Drafts are in-memory domain objects only. JSON provenance persistence, optimistic concurrency and media references remain later work. PostgreSQL migration/concurrency/isolation tests require a running database; SQLite fixtures verify deterministic behavior, including rollback on a forced owner insert failure. Readiness checks five required tables and selected unique/owner indexes plus migration history, not a complete schema fingerprint.
