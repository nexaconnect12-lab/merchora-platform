# Security architecture

The API uses JwtBearer metadata/signing-key validation, configured issuer, `merchora-api` audience and token lifetime validation. HTTP metadata is allowed only in Development. Public identity comes from one `merchora` realm per environment; authorization remains in business data. Issuer plus subject is the permanent key.

Membership checks include requested tenant and store; invalid permissions fail closed. Client headers cannot bypass identity or scope. The test-only authentication handler lives exclusively in the test project. Draft approval is separate from publication. No customer APIs expose sourcing/private cost data.

Keycloak imports contain disabled public app clients until exact callbacks, secure web secrets and integrations are configured. Mobile uses PKCE S256, no embedded secrets; web is confidential and must use server sessions/HTTP-only cookies. No credentials are shipped. The disabled `merchora-admin` realm provides isolation and required OTP enrollment; its effective login flow/MFA must be validated before enabling. The bootstrap master administrator is local development only and is not the future Admin application identity.

Google/Apple federation, SMTP verification/recovery delivery, secure client sessions, admin MFA login testing, audit persistence, distributed rate limiting, upload validation, retention/deletion, signed media access, production TLS and security testing remain unimplemented. Production startup must not use development Compose. See [risk register](RISK_REGISTER.md).
