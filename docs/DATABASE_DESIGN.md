# Database design

Development uses separate PostgreSQL databases/containers for platform business data and Keycloak identity data. Merchora stores no passwords. Current tables:

| Table | Columns and constraints |
| --- | --- |
| StoreMemberships | Inactive legacy table retained unchanged for review; no authorization lookup uses these string-key grants |
| UserProfiles | GUID ID, issuer (500), subject (200), CreatedAt (UTC timestamp with time zone); unique issuer+subject using exact PostgreSQL C collation |
| SellerProfiles | GUID ID; unique UserProfileId FK with restrict delete; verification-state check; UTC creation |
| Tenants | GUID ID; unique SellerProfileId FK for initial onboarding tenant; 160-character business display name; UTC creation |
| TenantMembers | composite TenantId/UserProfileId PK, restrict-delete FKs; Owner role check; filtered unique TenantId for one owner; UTC creation |
| Stores | GUID ID, tenant FK; composite TenantId/Id alternate key; name (160), C-collated canonical slug (63) with global unique index and syntax check; Unpublished-only state check; UTC creation |
| StoreMembers | composite TenantId/StoreId/UserProfileId PK; composite tenant/store FK and profile FK, restrict delete; explicit edit/approve booleans |
| StoreConfigurations | composite TenantId/StoreId PK and restrict-delete FK to Store tenant/ID; description (2000), policy texts (4000 each), supported country/currency/language checks, positive bigint revision concurrency token and UTC UpdatedAt |

The additive `SharedUserProfiles` migration creates the profile table/index without changing memberships. Provisioning uses parameterized conflict-safe insert plus read at default Read Committed/autocommit, returning the persisted winner's ID and creation time. Email/client ID/roles are not stored or used for matching. An identity profile is global across stores; it grants no business access. See [ADR 0003](architecture/decisions/0003-shared-profile-provisioning.md).

The additive seller-onboarding migration creates the three business tables and constraints without changing profiles or legacy StoreMemberships rows. Explicit onboarding transactionally creates exactly one pending seller/initial tenant/owner; unique seller identity prevents concurrent duplication. Default Read Committed snapshots read the winning committed graph on retries. Existing/revoked memberships are never auto-repaired. Business name changes require another workflow. See [ADR 0004](architecture/decisions/0004-explicit-seller-onboarding.md).

The additive `20261207201018_StoreCreation` migration creates Stores and StoreMembers without deleting or adopting legacy StoreMemberships. Legacy rows are inactive; replacement grants require explicit review rather than automatic backfill. The current development database has no real legacy grants. PostgreSQL locks the current owner row during create; unique slug insertion serializes same-slug races. Store/member writes are atomic; retries do not recreate revoked grants or reset flags. StoreMembers cannot bind a store to another tenant or reference an absent profile. See [ADR 0005](architecture/decisions/0005-store-creation-and-profile-memberships.md).

Store configuration is optional and created only by an explicit version-0 write; GET synthesizes an empty revision-0 view without inserting defaults. Subsequent writes condition on the expected revision and increment it atomically. Owner/store-member locks prevent grant revocation during a successful authorized write; stale writes change nothing. Country/currency/language support is enforced in both domain and database checks. See [ADR 0006](architecture/decisions/0006-versioned-store-configuration.md). Remaining entities include CustomerProfile and subscription; configuration policy history, branding and contact fields remain future work. Tenant and store queries require seller-founder identity and explicit Owner membership. Invitations, other roles, transfers and additional-business creation are not supported by the initial one-tenant-per-seller model.

Drafts are in-memory domain objects only. JSON provenance persistence, draft concurrency and media references remain later work. PostgreSQL migration/concurrency/isolation tests require a running database; SQLite fixtures verify deterministic behavior, including forced owner/store-member failures and rollback. Readiness checks eight required tables and selected unique/owner indexes plus migration history, not a complete schema fingerprint.

Private owner discovery adds no schema: the shared identity/owner/store-member join filters the existing Stores/StoreConfigurations read model. Slug filtering/order/page-size+1 limiting execute in SQL using the immutable unique C-collated slug; dashboard counts use one aggregate over that same authorized set. Policies are not selected. Pages/counts are independent current snapshots, with no cross-page snapshot guarantee or production query-plan/load certification. See ADR 0007.

Seller web adds a separate ignored, single-node SQLite session database, not a platform table/migration: hashed random IDs, login/session kind, AES-GCM-encrypted payload and expiry index. It contains no business grants or profile provisioning. Key/client secret stay outside that database in ignored local settings. This is a local preview store requiring OS protection and a future shared production session/retention architecture; see ADR 0008.

Setup feedback reuses that local records table with kind=form: encrypted allowed field values/message/session-action binding and a five-minute expiry, capped at 100 drafts within the 2000 total record limit. No EF migration is added. Business writes go only through existing authenticated profile/onboarding/store/configuration commands; local drafts are not grant records, durable autosave, history or audit data. See ADR 0009.
