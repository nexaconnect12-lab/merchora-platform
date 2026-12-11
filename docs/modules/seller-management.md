# seller-management

Planned delivery: Phase 1. See the authoritative [roadmap](../DEVELOPMENT_ROADMAP.md).

Current state: explicit authenticated onboarding creates a PendingVerification SellerProfile, one initial Tenant and its founding user's Owner membership transactionally. Existing shared UserProfile is required. Repeated same-name requests return the same persisted result; different names conflict, and revoked ownership is never restored by retry. GET seller profile is self/owner-scoped and has no writes.

The separate [store slice](store-management.md) now lets current founding owners explicitly create unpublished stores with their own profile-linked permissions. Onboarding itself still grants no store access. Next work: store configuration, verification review/approval and client onboarding UX. The business name is an unverified display label. Signing into Seller or provisioning an account does not create a seller. No Keycloak seller role, verification approval or subscription is granted. See [ADR 0004](../architecture/decisions/0004-explicit-seller-onboarding.md).

Owner [agreement](../PROJECT_AGREEMENT.md) governs scope. Validate authorization, tenant/store isolation and affected documentation whenever this module changes.
