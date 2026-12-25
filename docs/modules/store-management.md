# store-management

Planned delivery: Phase 1. See the authoritative [roadmap](../DEVELOPMENT_ROADMAP.md).

Current state: authenticated founding tenant owners can create multiple private Unpublished stores with globally unique canonical slugs. Strict POST accepts only name/slug; an atomic transaction creates the store and profile-linked StoreMember with explicit Studio edit/approve permissions. Same-input retries return the stable store without restoring removed grants or changed flags. Store reads and Studio access require current tenant ownership and store membership. Cross-tenant metadata is not disclosed. See [ADR 0005](../architecture/decisions/0005-store-creation-and-profile-memberships.md).

Legacy StoreMemberships rows are preserved but inactive; there is no automatic grant conversion or parent invention. StoreMembers has profile and composite tenant/store FKs. Tenant ownership alone never grants access to an arbitrary store.

Current configuration: owner-scoped GET/PUT supports description, business country, default currency, preferred language and delivery/return/cancellation policy text. The optional configuration starts at revision 0 without a database row; an explicit full replacement requires the read revision and increments it. Concurrent/stale writes conflict; missing optional text clears it. Supported code lists, text bounds and plain-text rendering requirements are in [ADR 0006](../architecture/decisions/0006-versioned-store-configuration.md). Current tenant ownership and store membership remain required even after initial configuration, independently of product edit/approve flags.

Private discovery now exposes an owner/member-scoped store list and dashboard counts. Slug keyset pagination defaults to 20, maximum 100; summaries expose configuration presence/revision without policy text. Revoked stores disappear immediately on the next read, and empty accounts are not provisioned. Counts use the same authorized set. See [ADR 0007](../architecture/decisions/0007-private-owner-store-discovery.md). These are backend APIs, not an implemented dashboard application.

Seller web foundation now consumes these APIs through server-held sessions and offers a private responsive store-selection dashboard plus authorized read-only store details. It does not expose policies or business mutations. See [local web guide](../deployment/seller-web-local.md).

Seller web setup now offers explicit shared-account setup, pending seller onboarding, private store creation and owner settings forms using the existing commands. POSTs require exact Origin and session/resource-bound CSRF; creation derives tenant ownership server-side. Settings conflicts retain edits at the original revision and require comparison/reload before another save. Owner-only settings may display policy text as plain form values; other pages do not. See [ADR 0009](../architecture/decisions/0009-explicit-seller-web-setup.md).

Next work: seller mobile application foundation with secure shared sign-in and private store discovery, while evaluating local Flutter/toolchain prerequisites. Staff, invitations, branding/contact information, policy history, additional businesses and ownership transfer remain separate workflows. No public storefront, publishing, store rename/delete or membership administration endpoint exists yet.

Owner [agreement](../PROJECT_AGREEMENT.md) governs scope. Validate authorization, tenant/store isolation and affected documentation whenever this module changes.
