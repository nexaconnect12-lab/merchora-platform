# account-management

Seller mobile foundation now uses the shared public client through native AppAuth system-browser PKCE and environment-bound, expiring platform secure sessions. It never provisions a profile/business on sign-in. Development callbacks, token-free confirmed provider logout and platform activation gates are specified in [ADR 0010](../architecture/decisions/0010-seller-mobile-native-sessions.md). Real mobile enablement remains conditional on recorded native validation.

Planned delivery: Phase 1. See the authoritative [roadmap](../DEVELOPMENT_ROADMAP.md).

Current state: JWT integration, public/admin realm templates, additive development scope upgrade and shared UserProfile persistence/provisioning exist. `GET /api/account/profile` reads only the caller's profile; bodyless `POST /api/account/profile` idempotently provisions it from validated issuer+subject. Responses contain only internal ID and UTC creation time. Concurrent creation is enforced by the database, and provisioning creates no seller role, tenant or membership.

Requirements and next work: trusted seller onboarding and customer-to-seller conversion using the same profile; actual app callbacks/sessions, verified email/recovery delivery and social federation. SMTP, Apple and Google settings remain unconfigured. Contact details, profile editing/deletion and retention workflows require later work before production onboarding. Email and app client IDs are never permanent identity references.

Owner [agreement](../PROJECT_AGREEMENT.md) governs scope. Validate authorization, tenant/store isolation and affected documentation whenever this module changes.
