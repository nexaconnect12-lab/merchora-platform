# ADR 0021: Isolated Admin authentication and verification reads

Accepted 2026-12-16 for the owner's explicit request after [ADR 0020](0020-disposable-administrator-browser-mfa.md). This implements isolated .NET authentication and two read-only API routes. Shared administrator activation, BFF, real reviewers and decision commands remain separate.

## Authentication and activation

`VerificationAdministration:Enabled` defaults to false. Enabling it requires the **VerificationTesting** host environment, a reviewed HTTPS administrator Authority and Client, and a distinct HTTPS public `Identity:Authority`. URI aliases of the same realm are rejected through the existing policy constructor. No shipped configuration enables this switch or changes a provider/client/secret. Attempts to enable it in Development/Production fail startup rather than activate an unreviewed Admin surface.

The named `VerificationAdmin` JWT scheme is explicit in the Admin authorization policy. Its issuer is never added to the public Seller scheme. Admin paths skip default public authentication and authenticate solely through the explicit Admin scheme; public paths keep their existing public scheme. Rate-limit identity partitions now use issuer plus subject, preserving separate principals across realms.

Require HTTPS metadata, normal TLS validation and RS256 signatures. Discovery/JWKS GETs are restricted to the exact configured Keycloak realm's `.well-known/openid-configuration` and `protocol/openid-connect/certs` URLs; redirects are disabled and requests time-bounded. No token-selected issuer/key URL is fetched. The platform's separate-scheme behavior follows [ASP.NET Core's scheme guidance](https://learn.microsoft.com/en-us/aspnet/core/security/authorization/limitingidentitybyscheme?view=aspnetcore-10.0).

After cryptographic issuer/audience/lifetime validation, parse bounded raw header/payload JSON to reject duplicate names, including escaped aliases. Require exact issuer, `merchora-admin-api` audience, configured authorized party, JWT/Bearer types, `urn:merchora:admin:mfa`, integer `auth_time`/`iat`/`exp`, bounded lifetime/freshness and existing thirty-second tolerance. Require a signed session ID and openid scope. Only the API client's `resource_access` roles count; realm roles, ID tokens, arbitrary clients and caller headers do not supply permission. `verification.read` is required in addition to current database permission. Unknown roles add no permission; malformed/duplicate role arrays deny.

These claims are accepted only within the reviewed provider/client browser profile from ADR 0020, where direct/service-account grants are disabled and every authorization requires both factors. An arbitrary signed claim cannot independently establish a human authentication method if its trusted provider/client is misconfigured. No shared enrollment/recovery or production activation is established here.

## Reads, privacy and consistency

| GET route | Contract |
| --- | --- |
| `/api/admin/seller-verifications` | Page size 1–50 (default 20), optional opaque `after`; no other or duplicate query fields. |
| `/api/admin/seller-verifications/{sellerId}` | Minimal eligible/conflict-free case by seller UUID; no query fields. |

Both routes reject request bodies and return no-store responses. Projections contain only seller/case IDs, business display label, status, verification revision and seller creation time. They exclude tenant/public-profile IDs, reviewer identity, grants/conflict links, authentication evidence, ledger entries and store/private policy data. GETs never provision profiles, cases, reviewers, memberships or grants, repair coverage, insert audit events or alter publication/status/revisions. No decision service is registered and no command route is mapped.

Every valid read loads active exact issuer/subject grants plus independently reviewed current conflict coverage. Missing, withdrawn, self-reviewed or mismatched coverage denies the request. Filter founding-owner, submitter, related-business and ineligible cases in SQL **before** ordering/taking a page. Direct conflicted, ineligible and unknown targets share 404. Invalid privileged authentication/profile yields 401; valid authentication without current database coverage yields 403; malformed pagination/body/cursor yields 400. Only authorized minimal data is returned.

PostgreSQL uses a repeatable-read, READ ONLY transaction covering authorization facts and target rows. Each request sees a consistent snapshot; a revocation committed before its first database read is observed, while an already in-flight read may serialize before concurrent revocation. This does not claim instantaneous cancellation of an authorized response already in progress. SQLite test hosts use serializable transactions. The read adapter has no SaveChanges or write path.

Keyset ordering uses seller UUID. Cursor contents are encrypted/authenticated by an ephemeral in-memory Data Protection key, purpose versioned and bound to exact reviewer identity, current grant/declaration revisions, last UUID and five-minute expiry. Tampering, another reviewer, expiry or process restart invalidates a cursor; current coverage/revisions are still rechecked on continuation. Changed revision/revocation denies continuation; clients should explicitly restart discovery. No cursor or token is logged. This is isolated single-process pagination, not a production shared-key/retention design.

An explicit operator helper provisions a fresh SELECT-only reader on grants/conflicts/seller/case/tenant tables. It grants no UPDATE, lock-marker write, ledger access, private profile/configuration access, schema creation or membership management. No role is automatically provisioned, no schema migration is added and no shared database is accessed. The earlier decision writer remains unregistered and independent.

## Evidence and next work

Release build: zero warnings/errors. All 122 deterministic tests pass (18 new), including scheme/profile/duplicate/signature/time/role bounds, configuration/backchannel scope, privacy, pagination, malformed bodies/queries, conflict filtering and current coverage/revision denial. Eight real PostgreSQL tests pass, including the new SELECT-only reader and actual UUID continuation query. EF reports no model changes.

`run-admin-mfa.mjs --api` passes nine real browser/provider scenarios and a separate `ADMIN_READ_API_PASS`: genuine MFA tokens traverse actual .NET HTTPS discovery/JWKS, JWT authentication, read endpoints, privacy/pagination, public/Admin scheme isolation, current grant revocation and zero business write assertions. Provider tokens are transferred only through stdin; .NET trusts the owned fixture CA in its test handler, never a host trust store. Business assertions in that bridge use isolated SQLite; PostgreSQL query/privilege validation is a separate executed gate. No hosted, gateway/Kestrel/full-PostgreSQL browser pipeline or production readiness result is claimed.

Initial checks exposed a non-translatable record projection (changed to a mapped member projection), a console test-host content-root assumption and a public negative-control token with the wrong audience. These were corrected before delivery. See [runbook](../../deployment/admin-verification-reads.md), [acceptance mapping](../../testing/seller-verification-administration.md) and [status](../../IMPLEMENTATION_STATUS.md).

Next recommended slice: isolated Admin web BFF/read-only review UI with server-held tokens, deliberate browser sign-in/logout, protected session actions and integration through the gateway. Review criteria, commands, real managed enrollment, activation, shared session/key architecture, operational recovery/retention and publication remain separate gates.
