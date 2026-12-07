# store-management

Planned delivery: Phase 1. See the authoritative [roadmap](../DEVELOPMENT_ROADMAP.md).

Current state: tenant creation and explicit owner membership now exist through seller onboarding; owner-scoped tenant metadata reads enforce founding ownership plus membership. The legacy StoreMemberships access probe remains; store creation and staff/member management are not implemented.

Next work: implement Store and profile-linked store memberships under authorized tenants, globally unique public slug, policies, country/currency/locale, publication/verification gates and staff permissions. Reconcile legacy membership references with parent FKs deliberately. Tenant ownership does not automatically grant access to an arbitrary store. Additional businesses, invitations and ownership transfer need dedicated workflows and schema changes.

Owner [agreement](../PROJECT_AGREEMENT.md) governs scope. Validate authorization, tenant/store isolation and affected documentation whenever this module changes.
