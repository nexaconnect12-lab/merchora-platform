# store-management

Planned delivery: Phase 1. See the authoritative [roadmap](../DEVELOPMENT_ROADMAP.md).

Current state: authenticated founding tenant owners can create multiple private Unpublished stores with globally unique canonical slugs. Strict POST accepts only name/slug; an atomic transaction creates the store and profile-linked StoreMember with explicit Studio edit/approve permissions. Same-input retries return the stable store without restoring removed grants or changed flags. Store reads and Studio access require current tenant ownership and store membership. Cross-tenant metadata is not disclosed. See [ADR 0005](../architecture/decisions/0005-store-creation-and-profile-memberships.md).

Legacy StoreMemberships rows are preserved but inactive; there is no automatic grant conversion or parent invention. StoreMembers has profile and composite tenant/store FKs. Tenant ownership alone never grants access to an arbitrary store.

Next work: owner-scoped store configuration (country/currency/language, description and policies), then application foundations and later verification/publication gates. Staff, invitations, additional businesses and ownership transfer need dedicated workflows and schema changes. No public storefront, publishing, store rename/delete or membership administration endpoint exists yet.

Owner [agreement](../PROJECT_AGREEMENT.md) governs scope. Validate authorization, tenant/store isolation and affected documentation whenever this module changes.
