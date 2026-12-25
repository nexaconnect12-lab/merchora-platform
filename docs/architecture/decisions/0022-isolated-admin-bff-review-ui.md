# ADR 0022: Isolated Admin BFF and read-only review UI

Accepted 2026-12-16 for the owner's explicit request after [ADR 0021](0021-isolated-admin-verification-reads.md). This delivers a separate Admin web application and disposable gateway/browser validation. Real administrator activation, reviewers and decisions remain separate.

## Application boundary

`apps/admin-web` is a separate Next.js application with independent package lock, configuration, session key/database and `__Host-merchora-admin*` cookies. It requires `ADMIN_WEB_ISOLATED_TESTING=1`, HTTPS localhost origins, a generated `merchora-mfa-admin-<uuid>` realm and the exact generated `fixture-admin-web` client. Missing configuration returns an unavailable response rather than activating a shared realm. No shared environment/template/client/secret is changed.

Extract only the existing encrypted SQLite session-store implementation into `packages/web-session`; Seller keeps its original import path via re-export and unchanged operations. Admin adds guarded UPDATE of existing live session rows, so touching an expired/deleted handle cannot recreate it. Keys, records, roles, cookies and API behavior are not shared between apps. Both Next builds use an explicit repository bundler root to resolve the shared primitive.

## Authentication and session actions

Sign-in is a deliberate POST with exact Origin, same-site checks and a signed challenge-cookie/action-bound CSRF token. Bounded URL-encoded forms reject duplicates/unknown fields. Anonymous GET creates only a short-lived HttpOnly challenge cookie, never business data. OAuth state/nonce/S256 are generated server-side; the encrypted, single-use login transaction expires after five minutes. Always request full MFA with prompt=login, max_age=0 and the reviewed assurance value.

OIDC discovery/token/JWKS URLs are restricted to exact reviewed endpoints, with HTTPS validation, redirect rejection and byte/time limits. Independently validate signed access/ID tokens, exact issuer/client/audience/type/assurance, integer issue/authentication/expiry times, nonce/subject, duplicate raw JSON names and API-client read roles. The current API grant/conflict check must succeed before session creation. Reject unexpected refresh tokens; discard ID tokens. Only access token, exact identity/profile binding and lifetime metadata enter the encrypted session record.

Session handles are random opaque browser cookies; only handle hashes and AES-GCM payloads persist. Deadlines use the earliest token expiry, five-minute authentication freshness, ten-minute idle and thirty-minute absolute cap. Activity cannot extend the original absolute/token/assurance caps. With short access tokens, those earlier limits usually win. There is no refresh or silent renewal. Explicit full MFA creates a new session handle. A valid encryption key/database restores a still-live session after process restart; expired/removed records cannot be revived by a concurrent touch.

Logout is a separate session/action-bound CSRF POST. Revoke local session/transaction before provider I/O, delete only Admin cookies and clear this origin's cache/storage. Provider logout uses client ID and exact post-logout URI, without ID/access tokens in URLs. Local logout still completes when provider discovery is unavailable. GET logout is not implemented. Replayed callbacks cannot create a session or revoke an unrelated already-live session without a pending login.

Use `strict-origin` referrer policy: paths/query strings are not sent as referrers and HTTPS form POSTs retain their Origin for CSRF checks. Initial browser validation caught that `no-referrer` can produce Origin:null on form navigation, correctly denied by the server; the Origin check was preserved. See [MDN's policy behavior](https://developer.mozilla.org/en-US/docs/Web/HTTP/Reference/Headers/Referrer-Policy). CSP uses per-request script nonces, no framing/base URL and same-origin connections; only the reviewed identity origin is added to form navigation.

## Read-only UI and privacy

Server components display the existing minimal queue/detail fields, with opaque paging, escaped business labels and read-only badges. They expose no policies, sourcing data, reviewer identity, grant/conflict links, authentication evidence or decision controls. HTML, React payloads, storage and browser requests receive no bearer/client-secret/OTP material. Browser navigation uses ordinary links and no-store responses, avoiding cached private API fetches/prefetching.

The BFF has a GET-only exact API-path allowlist; it cannot submit a business write or select an arbitrary upstream. Each queue/detail fetch rechecks API authorization. A 401/403 removes the local session, redirects to a generic sign-in state and clears its stale browser cookie/cache on the next request. A 404 hides unknown/conflicted cases uniformly. A 400 cursor response offers explicit restart; outages render a generic retry view with no old cards. Server-rendered labels remain plain text even when a generated name contains markup.

The key/database are isolated-process credentials, not a production shared-session system. Localhost cookies are host-scoped, not port-scoped; separate names and keys prevent app confusion, while all local fixture services remain trusted/owned. Clear-Site-Data deliberately omits the cookies directive so it cannot clear unrelated localhost application cookies. Real hosting/domain separation, managed enrollment/recovery, rate/abuse operations, back-channel revocation and distributed session/key storage remain deployment gates.

## Executed validation

Both Admin and Seller type checks/production builds pass. Nine Admin security cases and 31 Seller/fixture cases pass (40 total, no skips); production Admin dependency audit reports zero vulnerabilities. Backend Release build and 122 deterministic tests pass; all eight PostgreSQL tests and EF model consistency pass separately. No schema migration is introduced.

`run-admin-mfa.mjs --bff` passes nine phases on digest-pinned Keycloak 26.4.7 and Chromium 159.0.8154.6, through production Next.js, TLS edges, real YARP and a real loopback Kestrel API host. [WebApplicationFactory.UseKestrel](https://learn.microsoft.com/en-us/dotnet/api/microsoft.aspnetcore.mvc.testing.webapplicationfactory-1.usekestrel?view=aspnetcore-10.0) starts the actual API pipeline with generated SQLite business fixtures. Tests cover CSRF/invalid callback, real browser MFA, protected queue, paging/detail/conflict hiding, escaping/responsiveness/outage, process restart/restoration, revocation, injected session expiry/full renewal and local/provider logout. They assert no credentials in HTML/storage, no browser bearer/API calls and no business graph/policy/status/audit/publication writes. The separate original provider/.NET API gate is preserved. No combined PostgreSQL-backed browser run or hosted CI result is claimed.

Early failures exposed separate Playwright request-client CA trust and form Origin/referrer behavior; probes now use the owned CA without disabling TLS and normal forms retain the required Origin. Fixed categories replace private browser/provider diagnostics. Normal failed/successful runs remove their owned stack and protected key/session directory; forced interruption/cleanup failure and IdP/key-rotation recovery remain open.

Next recommended slice: disposable full-stack PostgreSQL-backed Admin read validation and remaining operational failure/privacy gates. Real review criteria, command workflows, reviewer enrollment/activation, production/release and publication require separate requests.
