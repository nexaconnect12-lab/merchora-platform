# Local dependency smoke checklist

Status: startup checks and the eight-test [isolated live security/operations suite](live-security-suite.md) executed on 2026-12-07. Real PKCE/JWT, PostgreSQL scope/permission/revocation/constraints, API/YARP authorization, legacy scope upgrade and controlled failure/recovery are covered. The additive upgrade was applied to the existing development realm and repeated with zero changes; all app clients remain disabled. Actual graphical/system-browser callbacks, public client setup, signing-key rotation, production failure modes and admin MFA remain later application/release checks. See IMPLEMENTATION_STATUS.md for evidence.

1. Start local Compose with private passwords; verify no externally bound ports and healthy platform/identity databases.
2. Apply the EF migration to PostgreSQL; verify schema and unique membership constraint. Repeat update to confirm no pending migration.
3. Inspect public realm and API audience mapper. Preview/apply the [additive scope tool](../security/realm-scope-upgrade.md) for older environments and repeat to verify no-op behavior. The local development realm has been upgraded. In Phase 1 configure an exact app callback and secure sessions before enabling that client, and set SMTP for verification/recovery tests. The automated suite uses disposable realms and leaves existing app clients disabled.
4. Obtain an access token through system-browser Authorization Code + PKCE. Check signature, issuer, audience, expiry and JWKS rotation. Reject tampered, expired, wrong-issuer/audience and admin-realm tokens on the public API.
5. Through a trusted local fixture, add scoped test membership. Validate 200 for the member, 401 anonymous, 403 other subject/issuer/tenant/store, and denial after revocation. Remove fixtures afterward. There is no fixture grant API.
6. Run gateway and API bound to loopback; verify routed access and direct API authorization are identical. The automated suite verifies schema drift and database TCP/discovery/JWKS failure make API readiness 503 while liveness stays 200, then verifies recovery, without stopping shared containers.
7. Keep the admin realm disabled until secure hostname/TLS, default OTP enrollment and login MFA enforcement are verified. Do not expose the development bootstrap administrator remotely.

Record executed commands, sanitized results and any defects in IMPLEMENTATION_STATUS.md. Never include tokens or passwords in evidence.
