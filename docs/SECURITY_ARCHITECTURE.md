# Security architecture

The API uses JwtBearer metadata/signing-key validation, configured issuer, `merchora-api` audience and token lifetime validation with an explicit 30-second clock tolerance instead of the framework's five-minute default. Keep server clocks synchronized; a token can remain acceptable for up to 30 seconds beyond its expiry. HTTP metadata is allowed only in Development. Public identity comes from one `merchora` realm per environment; authorization remains in business data. Issuer plus subject is the permanent key.

Membership checks include requested tenant and store; invalid permissions fail closed. Client headers cannot bypass identity or scope. The test-only authentication handler lives exclusively in the test project. Draft approval is separate from publication. No customer APIs expose sourcing/private cost data.

The [live suite](testing/live-security-suite.md) validates actual Keycloak-issued tokens and PostgreSQL membership decisions through the unmodified authentication/authorization pipeline. It uses cloned temporary realms, a generated schema and owned loopback processes, and never enables the public app clients. It does not establish browser/application-session or administrator MFA readiness.

Keycloak imports contain disabled public app clients until exact callbacks, secure web secrets and integrations are configured. Mobile uses PKCE S256, no embedded secrets; web is confidential and must use server sessions/HTTP-only cookies. No credentials are shipped. The disabled `merchora-admin` realm provides isolation and required OTP enrollment; its effective login flow/MFA must be validated before enabling. The bootstrap master administrator is local development only and is not the future Admin application identity.

The import is self-contained: explicit basic/profile/email scope definitions accompany the API audience mapper, and all four are default app scopes. Live tests caught missing subject claims when only the audience scope was defined. New realms receive the corrected configuration; existing imported realms need a reviewed additive scope migration before app clients are enabled. The suite intentionally leaves those existing realms unchanged.

Google/Apple federation, SMTP verification/recovery delivery, secure client sessions, admin MFA login testing, audit persistence, distributed rate limiting, upload validation, retention/deletion, signed media access, production TLS and security testing remain unimplemented. Production startup must not use development Compose. See [risk register](RISK_REGISTER.md).
