# Local dependency smoke checklist

Status: startup checks and the five-test [isolated live security suite](live-security-suite.md) executed on 2026-12-07. Real Authorization Code + PKCE, Keycloak tokens/discovery/audience, PostgreSQL scope/permission/revocation/constraint checks and API/YARP authorization are covered in disposable realms/schema. Development containers and host services remain separate. Actual graphical/system-browser callbacks, public client setup/realm scope migration, signing-key rotation, dependency-outage behavior and admin MFA remain open. See IMPLEMENTATION_STATUS.md for evidence.

1. Start local Compose with private passwords; verify no externally bound ports and healthy platform/identity databases.
2. Apply the EF migration to PostgreSQL; verify schema and unique membership constraint. Repeat update to confirm no pending migration.
3. Inspect public realm and API audience mapper. Before enabling its first app client, apply a reviewed additive scope migration if the realm predates the corrected explicit basic/profile/email import. Configure an exact PKCE callback and enable only that development client. Set SMTP for verification/recovery tests. The automated suite instead uses disposable realms and leaves all existing app clients disabled.
4. Obtain an access token through system-browser Authorization Code + PKCE. Check signature, issuer, audience, expiry and JWKS rotation. Reject tampered, expired, wrong-issuer/audience and admin-realm tokens on the public API.
5. Through a trusted local fixture, add scoped test membership. Validate 200 for the member, 401 anonymous, 403 other subject/issuer/tenant/store, and denial after revocation. Remove fixtures afterward. There is no fixture grant API.
6. Run gateway and API bound to loopback; verify routed access and direct API authorization are identical. Verify DB outage makes readiness 503 and liveness remains 200.
7. Keep the admin realm disabled until secure hostname/TLS, default OTP enrollment and login MFA enforcement are verified. Do not expose the development bootstrap administrator remotely.

Record executed commands, sanitized results and any defects in IMPLEMENTATION_STATUS.md. Never include tokens or passwords in evidence.
