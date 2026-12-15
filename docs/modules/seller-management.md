# seller-management

Planned delivery: Phase 1. See the authoritative [roadmap](../DEVELOPMENT_ROADMAP.md).

Current state: explicit authenticated onboarding creates a PendingVerification SellerProfile, one initial Tenant and its founding user's Owner membership transactionally. Existing shared UserProfile is required. Repeated same-name requests return the same persisted result; different names conflict, and revoked ownership is never restored by retry. GET seller profile is self/owner-scoped and has no writes.

The separate [store slice](store-management.md) lets current founding owners explicitly create unpublished stores and edit private revision-checked settings with their own profile-linked permissions. Seller web/mobile setup and native Android/iOS real-backend validation are delivered; onboarding itself still grants no store access. The business name is an unverified display label. Signing into Seller or provisioning an account does not create a seller. No Keycloak seller role, verification approval or subscription is granted. See [ADR 0004](../architecture/decisions/0004-explicit-seller-onboarding.md).

Verification review is specified in [ADR 0017](../architecture/decisions/0017-isolated-seller-verification-administration.md) and its [design contract](../security/seller-verification-administration.md). [ADR 0018](../architecture/decisions/0018-pure-verification-decision-policy.md) implements the five-edge policy and trusted-input contracts. [ADR 0019](../architecture/decisions/0019-disposable-verification-persistence.md) adds revision/case/grant/conflict/ledger schema and an unregistered PostgreSQL transaction adapter, validated by seven disposable database tests. The production reason catalog remains empty; shared databases are unchanged and no real approval, decision API or admin client is activated. Next validate real-provider browser MFA/assurance/freshness in generated realms before separately authorized application/activation gates.

Owner [agreement](../PROJECT_AGREEMENT.md) governs scope. Validate authorization, tenant/store isolation and affected documentation whenever this module changes.
