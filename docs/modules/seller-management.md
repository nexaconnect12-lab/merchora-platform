# seller-management

Planned delivery: Phase 1. See the authoritative [roadmap](../DEVELOPMENT_ROADMAP.md).

Current state: explicit authenticated onboarding creates a PendingVerification SellerProfile, one initial Tenant and its founding user's Owner membership transactionally. Existing shared UserProfile is required. Repeated same-name requests return the same persisted result; different names conflict, and revoked ownership is never restored by retry. GET seller profile is self/owner-scoped and has no writes.

The separate [store slice](store-management.md) lets current founding owners explicitly create unpublished stores and edit private revision-checked settings with their own profile-linked permissions. Seller web/mobile setup and native Android/iOS real-backend validation are delivered; onboarding itself still grants no store access. The business name is an unverified display label. Signing into Seller or provisioning an account does not create a seller. No Keycloak seller role, verification approval or subscription is granted. See [ADR 0004](../architecture/decisions/0004-explicit-seller-onboarding.md).

Verification review is specified in [ADR 0017](../architecture/decisions/0017-isolated-seller-verification-administration.md) and its [design contract](../security/seller-verification-administration.md). [ADR 0018](../architecture/decisions/0018-pure-verification-decision-policy.md) implements only the offline five-edge policy and trusted-input contracts for assurance/grants, conflicts, revision and explicit reasons. It returns proposals, never persisted approvals; the production reason catalog remains empty. No decision API, new schema or activated admin client exists. Next implement separately authorized disposable persistence/audit tests before provider/application gates.

Owner [agreement](../PROJECT_AGREEMENT.md) governs scope. Validate authorization, tenant/store isolation and affected documentation whenever this module changes.
