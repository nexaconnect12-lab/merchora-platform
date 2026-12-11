# Live identity and store-authorization tests

Run from PowerShell 7 on Windows or Linux with .NET 10, Node 24.19.0/npm, Git, Docker Compose and the Linux engine available:

```powershell
./scripts/test-live.ps1
# After building once, rerun the same binaries:
./scripts/test-live.ps1 -NoBuild
```

Use the ignored `infrastructure/.env` created during local startup. The script validates required settings, starts/reuses the local Compose services and waits up to two minutes for public realm discovery, allowing cold Keycloak augmentation/import on fresh CI runners. Compose's Keycloak running state is not treated as realm readiness. It builds into ignored `.artifacts/live`, avoiding DLLs locked by running Windows development hosts, and runs only `Category=Live` tests. It temporarily supplies credentials through process environment variables and restores previous values afterward; no passwords or tokens belong in command arguments, logs or Git. PostgreSQL and Keycloak must be on loopback; the fixture rejects remote hosts and sensitive PostgreSQL error/parameter logging.

The fifteen-test fixture creates uniquely named `merchora-integration-*` realms cloned from the checked-in public realm configuration, plus a generated legacy realm for scope-upgrade tests. Only those copies receive fourteen test users and enabled fixture clients, including Seller/Customer clones and a confidential web client with an exact dynamic loopback callback; registration is disabled and shipped SSL policy retained. Real clients/admin are inspected read-only. Real seller-web may be enabled only with reviewed exact callback/logout/confidential/S256 settings; the other five apps/admin remain disabled. A temporary PostgreSQL schema contains all migrated business tables; existing business data is untouched.

The suite launches the real API and gateway binaries on OS-selected loopback ports. The API uses normal JWT discovery and PostgreSQL authorization, without the offline test authentication handler or replacement signing keys. The gateway forwards to that isolated API. Child processes do not inherit the suite's `MERCHORA_LIVE_*` bootstrap settings. API clock tolerance is explicitly 30 seconds; the expiry test waits until a real one-second token has expired beyond that tolerance.

Coverage:

- OIDC discovery, S256 advertisement, audience mapping and the advertised signing key used by a real token.
- Actual login form and Authorization Code + PKCE exchange, matching callback state, missing/plain challenge, mismatched verifier and code-replay denial.
- Direct API and YARP acceptance of authorized members; denial of anonymous, other-subject, other-tenant, other-store and approval-only membership requests.
- Live membership permission changes, revocation/deletion, issuer binding and PostgreSQL unique membership constraints.
- Real Keycloak tokens with wrong audience/issuer, a modified signature, and genuine expiry, all rejected by both paths.
- Shared self-only profile provisioning across Seller/Customer clients and changed email; twelve concurrent first requests through API/YARP return one persisted ID/timestamp. Anonymous/body-spoofed requests are denied, profile responses omit identity/contact/permission fields, distinct identities remain separate, and memberships are unchanged.
- PostgreSQL exact/case-sensitive profile keys and uniqueness; profile table/index loss also makes readiness fail until restored.
- Six concurrent onboarding requests share one pending seller/initial tenant/Owner membership; unknown owner/status fields are rejected, changed names conflict, two sellers remain isolated, and revoked/corrupt ownership cannot be repaired or bypassed. Native seller/owner uniqueness and parent FKs are exercised. Tenant/owner-index loss makes readiness fail until restored.
- Six concurrent store requests share one private Unpublished store/member across Seller/Customer tokens and API/YARP. Multiple stores are supported; two tenants racing for a global slug get one winner and one generic conflict. Private reads, tenant/store revocation, unchanged permission flags on retry, inactive legacy grants, foreign-member denial, native slug/PK/FK constraints and store-table/slug-index readiness recovery are exercised.
- Configuration GET without side effects; concurrent revision-0 and revision-1 PUTs through API/YARP produce one winner/one 409 and matching persisted fields. Other stores/tenants stay unchanged; tenant/store revocation denies reads/writes, optional text clears, product flags/publication remain unchanged and native supported-code/revision/composite-FK checks are enforced. Configuration table loss fails readiness until restored.
- Private store discovery through API/YARP traverses five owned stores in slug order with bounded pages and no foreign-store or policy-text exposure. Dashboard counts/configuration revision match the accessible set. Empty reads create no profiles, invalid cursors/page sizes fail, wrong issuer and tenant selectors cannot bypass scope, product flags do not affect owner discovery, and revoked store/tenant memberships disappear even on cursor continuation.
- Real headless Chromium exercises the production seller Next.js app: altered state, nonce and PKCE rejection; real sign-in and callback replay denial; opaque HttpOnly/Lax cookies with no browser token/API bearer access; 21-store pagination and foreign-store denial; nonce CSP and desktop/mobile layout; dependency outage/recovery, grant revocation, server-side session expiry/re-sign-in and local/provider logout. Screenshots contain only fixture data; the driver emits fixed phase labels, suppresses raw browser/network diagnostics and removes its encrypted session database after stopping Next. No credentials are submitted to a real public realm during tests.
- Additive scope preview/apply/no-op repetition, valid subject/profile/email claims after a legacy upgrade, missing-mapper repair, preservation of custom/client settings, and conflict/optional-scope refusal.
- Required membership table/index and migration-history checks; database transport outage and recovery through an owned TCP relay, with liveness remaining healthy.
- Discovery/JWKS HTTP outage and recovery through a test-owned metadata endpoint; real HTTP routing/health middleware is used, but shared Keycloak is not stopped for these fault checks.

The older protocol scenarios use a simulated user-agent with cookies and the Keycloak HTTP login form. That adapter implements the [localhost exception for Secure cookies](https://developer.mozilla.org/en-US/docs/Web/HTTP/Reference/Headers/Set-Cookie), scoped only to an exact same-origin localhost login action in a generated realm, because HttpClient lacks that browser behavior. It never follows a credential-bearing redirect and is not a production cookie/TLS override. The new seller-web case uses actual Chromium instead. Mobile/system browsers, Apple/Google, email, refresh rotation, administrator MFA and signing-key rotation remain unverified. Master admin-cli password authentication is fixture administration only; public app clients keep direct password grants disabled.

On normal completion and ordinary test/setup failure, the fixture stops its own hosts/relays, drops its generated schema, deletes its generated realms and logs out its bootstrap session. Its admin access token is refreshed before expiry so longer runs and cleanup remain authorized. Cleanup failures fail the suite. A forced test-host termination or machine crash can leave isolated resources behind; inspect generated names before any manual cleanup and never delete public realms or the existing business schema. Development containers remain running locally. CI uses the same script with job-only credentials and stops its own stack afterward.

Ordinary tests remain independent of Docker:

```powershell
dotnet test Merchora.slnx -c Release -m:1 --filter 'Category!=Live'
```

The runner builds seller web and installs Chromium (including system dependencies on Linux) unless -NoBuild is supplied. That switch requires current .NET/web builds and an installed browser. Twelve independent Node security tests and TypeScript/Next build checks are covered by verification/CI. The web scenario now additionally starts a fresh identity with no implicit profile, explicitly provisions/onboards/creates, rejects CSRF/identity/status spoofing, checks slug collision/idempotence, competing settings tabs, retained original revision/edits, same-subject new-session draft denial, plain-text markup, clearing fields and revoked writes. Database control assertions verify atomic counts/pending/unpublished states and unchanged permissions. The HTTP protocol adapter remains for older tests. Production TLS, mobile system browsers, other browser engines and administrator MFA remain unverified. Live tests are skipped without MERCHORA_LIVE_TESTS=1; execution evidence belongs in [implementation status](../IMPLEMENTATION_STATUS.md).

Reference: [Keycloak 26.4.7 Admin REST API](https://www.keycloak.org/docs-api/26.4.7/rest-api/) and [OIDC application flows](https://www.keycloak.org/securing-apps/oidc-layers).
