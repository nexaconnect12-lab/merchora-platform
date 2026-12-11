# ADR 0012: Shared HTTPS Seller development activation

Accepted 2026-12-11 for the owner's Seller mobile activation slice. Native callback, secure-session and provider logout evidence is recorded on `a0e41f1` in [implementation status](../../IMPLEMENTATION_STATUS.md); this decision does not approve production deployment.

## Decision

Enable only `merchora-seller-mobile` alongside the reviewed Seller web client in the persistent local realm. Mobile remains public Code/S256 with exact `dev.merchora.seller:/oauthredirect` and `dev.merchora.seller:/logout`, no password/implicit/service-account grants, no web origins, no full scope and no optional scopes. Default scopes remain basic/profile/email/API audience. Customer/Studio clients and the administration realm stay disabled. Import templates keep mobile disabled.

Use one canonical issuer, `https://localhost:8443/realms/merchora`, and API origin `https://localhost:5443`. A project-owned TLS frontend binds IPv4 loopback and forwards only reviewed public identity/API paths to existing loopback services. It rejects path traversal, spoofed Host/forwarding headers and API redirects. The opt-in Compose overlay advertises the HTTPS issuer; clean CI retains the base HTTP profile. No public binding is introduced.

Issuer plus subject is the identity key. Tooling refuses an HTTP-to-HTTPS issuer transition if account, legacy membership, seller, store or tenant records exist. This development instance had zero rows in all five inventories. Keycloak users/subjects and the existing web client secret, session key/database are preserved. Existing HTTP-issuer sessions require reauthentication; no identity rows are rewritten. A populated instance requires a separately reviewed migration.

The API accepts only its configured issuer, including when obtaining discovery/JWKS through the internal loopback backchannel. An optional metadata override is constrained to Development, an HTTPS localhost realm issuer and that exact realm on HTTP localhost:8080. Readiness checks canonical issuer and exact backchannel origin/realm. Production cannot select this override.

## Development trust

Generate a private project CA and localhost leaf in ignored, access-restricted artifacts. Reuse existing complete keys; reject incomplete sets and near-expiry certificates rather than silently rotating. Private keys never enter Flutter defines, source control, logs or devices. No host-wide CA installation occurs.

Seller web receives the public CA through process-only `NODE_EXTRA_CA_CERTS`. Debug Flutter accepts a public base64 PEM define only for this exact loopback profile; Dart API connections validate chain/name/dates against a connection-scoped CA. iOS uses its selected simulator/device trust store. Android debug permits an explicitly installed user CA only for localhost; release policy is unchanged and release rejects the custom CA define. Install only the public CA on an owned device selected for development.

An optional isolated Chromium profile uses a leaf SPKI exception confined to that process after strict Node chain/name/expiry preflight. This narrow certificate-key exception is a development convenience and is not browser production-TLS proof. Never use a blanket certificate-error bypass or change global host trust.

## Operations and limits

Preview and explicit Apply/Enable modes validate bindings, grants, scopes, certificates and HTTPS readiness. Readback verifies the enabled client, unchanged unrelated client flags and unchanged business counts. Preparation preserves an existing matching activation receipt. Start/stop scripts verify saved PID, creation time and expected command before reusing/stopping owned Windows processes. Secrets remain server-side in ignored settings; no users, permissions or stores are seeded.

See the [mobile runbook](../../deployment/seller-mobile-local.md). Local trust/denial and real web login-form checks supplement prior disposable native Android/iOS gates. No actual shared-realm seller credentials were submitted, physical devices tested or signed releases produced. Mobile onboarding, verification approval, publication, refresh/back-channel logout and production TLS remain separate work. Phase 1 remains open.
