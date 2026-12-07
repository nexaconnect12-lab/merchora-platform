# Local dependency smoke checklist

Status: startup checks partially executed on 2026-12-07. Compose services started, both PostgreSQL containers healthy, public realm discovery/JWKS responded, EF migration applied and repeated without changes, membership schema/index inspected, API liveness/readiness/OpenAPI and gateway liveness returned 200, and anonymous protected access returned 401 directly and through YARP. Full authenticated token/membership checks, DB-outage behavior and admin MFA remain unexecuted. See IMPLEMENTATION_STATUS.md for evidence.

1. Start local Compose with private passwords; verify no externally bound ports and healthy platform/identity databases.
2. Apply the EF migration to PostgreSQL; verify schema and unique membership constraint. Repeat update to confirm no pending migration.
3. Inspect public realm and API audience mapper. Configure one exact PKCE callback and enable only that development client. Set SMTP for verification/recovery tests.
4. Obtain an access token through system-browser Authorization Code + PKCE. Check signature, issuer, audience, expiry and JWKS rotation. Reject tampered, expired, wrong-issuer/audience and admin-realm tokens on the public API.
5. Through a trusted local fixture, add scoped test membership. Validate 200 for the member, 401 anonymous, 403 other subject/issuer/tenant/store, and denial after revocation. Remove fixtures afterward. There is no fixture grant API.
6. Run gateway and API bound to loopback; verify routed access and direct API authorization are identical. Verify DB outage makes readiness 503 and liveness remains 200.
7. Keep the admin realm disabled until secure hostname/TLS, default OTP enrollment and login MFA enforcement are verified. Do not expose the development bootstrap administrator remotely.

Record executed commands, sanitized results and any defects in IMPLEMENTATION_STATUS.md. Never include tokens or passwords in evidence.
