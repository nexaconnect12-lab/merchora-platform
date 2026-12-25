# ADR 0013: Explicit Seller mobile account and business onboarding

Accepted 2026-12-11 following the owner's request for mobile account/seller onboarding.

## Decision

Add a separate Account and seller setup screen to the signed-in Flutter app. Sign-in, restoration and store discovery retain their read-only behavior. Opening/refreshing setup reads only the caller's account and seller profiles; 404 means no accessible setup record. A missing or revoked seller graph is never repaired by the client.

Use the existing API contracts without new backend endpoints or migrations. Create account profile sends a bodyless `POST /api/account/profile`. Create seller business sends only a validated `businessName` to `POST /api/seller/onboarding`. Issuer/subject, seller/tenant IDs, owner membership and initial PendingVerification status are server-derived. Account provisioning and business creation remain distinct deliberate actions. An existing business is displayed read-only; this screen cannot rename it, approve verification, create stores or publish anything.

Native requests use the secure session's bearer token rather than browser cookies; there is no cookie session or automatic authentication credential capture in these forms. The closed API methods construct exact same-origin paths. The shared native transport sends bounded UTF-8 JSON or an explicitly zero-length profile request, disables redirects and retains existing TLS/name validation, response limits and timeouts. Raw errors, tokens and private payloads never enter diagnostics.

Serialize operations with the existing controller's busy guard. Capture the session epoch so logout/expiry/disposal wins late reads and writes; check the epoch before issuing a second read. A 401 clears the secure session; 403 withdraws cached private setup/store data. Conflicts and uncertain results disable commands until explicit readback. Validation/rate-limit failures have fixed messages and no automatic retry. Backend idempotence and unique constraints handle cross-client races; a different existing business name is never overwritten.

Business input exists only in the mounted setup form, has no restoration ID or disk persistence, survives loading/conflict/readback and is discarded on leaving setup or sign-out. Give the panel a stable widget key so inserted progress/error widgets cannot recreate it and erase unsaved input. Show pending verification explicitly without implying approval or publication.

## Validation and limits

Unit/widget/loopback-HTTP checks cover explicit commands, absent/existing profiles, duplicate taps, name/body validation, conflicts, uncertain completion, rate limits, logout races, bodyless POST and redirect refusal. Existing targeted real PostgreSQL/Keycloak tests exercise account sharing, onboarding concurrency, tenant isolation and revoked ownership independently. Fake-widget coverage does not prove native onboarding over a real browser/device session. See implementation status for executed builds/tests and outstanding native/device/release gates.

Mobile store creation/settings is the next separate implementation slice; staff, verification administration, publication and production release remain outside this decision.
