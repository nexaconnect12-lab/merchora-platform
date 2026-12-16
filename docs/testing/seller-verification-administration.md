# Seller verification administration acceptance matrix

The matrix defines acceptance requirements. Pure policy portions now have executed deterministic coverage under [ADR 0018](../architecture/decisions/0018-pure-verification-decision-policy.md); provider/browser portions now also have nine executed disposable scenarios under ADR 0020. The persistence slice adds a migration and seven executed PostgreSQL tests. ADR 0021 now adds isolated .NET read endpoints and real-token API assertions; BFF/commands/operations portions remain planned and no real identity client is activated. Trace requirements to the [contract](../security/seller-verification-administration.md) and [ADR 0017](../architecture/decisions/0017-isolated-seller-verification-administration.md). Record exact commands, source commit, executed counts/skips and blockers in implementation status.

## Executed policy coverage, 2026-12-15

`VerificationDecisionPolicyTests` adds 35 xUnit cases to the 69 existing deterministic cases: the full suite passes 104 with zero skips. VA-01's 16 state/command pairs, enum/reason rejection and non-mutation are covered. VA-02 covers exact token lifetime, authentication-age, expiry and future-tolerance boundaries with fixed time; it does not test actual provider claims. VA-03 covers the pure grant/client-permission/current coverage prerequisites. VA-04 covers exact identity binding and known founder/submitter/related-business conflict denial, without email matching. Declaration collections are copied immutably. Malformed targets, revision mismatches/overflow, approval review completion, default-deny reason configuration and private string representations are also checked.

This closes the deterministic policy portion only. VA-04 database relationships and VA-05 through VA-19's live/persistence/browser/operational assertions are not executed by those tests. Revocation uses changed trusted snapshots; replay repeatability returns proposals without proving persisted idempotence. Production review criteria remain unconfigured.

## Executed PostgreSQL coverage, 2026-12-15

[ADR 0019](../architecture/decisions/0019-disposable-verification-persistence.md) and the [runbook](../deployment/seller-verification-database.md) map seven opt-in database tests to VA-04 through VA-09. All seven passed with zero skips on PostgreSQL 17.7: exact owner/submitter/related-business conflicts, every allowed edge, concurrent revision winners and simultaneous duplicates, original receipt readback with current read permission, changed actor/target/payload binding, revocation and authentication expiry during actual server lock waits, atomic audit/state failure rollback and runtime audit/authorization/schema privilege denial. Each test also checks existing-status migration preservation and repeatability; disposable down/up is tested separately. Foreign business graphs and unpublished stores remain unchanged by decisions.

Database fixture cases/grants are generated setup facts, not real identity/MFA evidence. No public API/BFF, reviewer-provisioning endpoint or main database migration is exercised. VA-17 has existing deterministic Seller regression coverage only, not actual Admin-token scheme validation. VA-18 operational logging/outage/abuse policy and VA-19 forced interruption/cleanup-failure cases remain open. Successful and assertion-failed runner executions removed their owned PostgreSQL containers. No hosted result is claimed in this local record.

## Executed provider/browser coverage, 2026-12-16

[ADR 0020](../architecture/decisions/0020-disposable-administrator-browser-mfa.md) and [runbook](../deployment/administrator-mfa-gate.md): nine scenarios pass on digest-pinned Keycloak 26.4.7 and headless Chromium 159.0.8154.6 with scoped HTTPS trust. VA-10 covers an unenrolled user's incomplete OTP setup, wrong/replayed OTP denial and correct two-factor completion. VA-11 covers test-verifier rejection of genuinely signed public/alternate-client/ID tokens and forged data, plus actual provider denial of disabled password/service-account grants. This does not test direct/gateway API schemes. VA-12 covers real lower/omitted ACR, a password-only SSO cookie, silent SSO denial, full reauthentication and verified signed assurance/authentication time. Actual expiry is observed on a ten-second access token beyond thirty-second tolerance.

All 31 deterministic Node cases pass, including seven new synthetic-signature/duplicate-claim/future/stale-boundary/TOTP cases. Those are not claims that Keycloak issued forged or future-time tokens. Five-minute stale assurance uses deterministic time; real five-minute waiting and provider clock tampering are not executed. API/BFF/CSRF/session/managed enrollment/recovery/operations portions of VA-11 through VA-19 remain open. Normal success/assertion-failure cleanup removed owned containers/private files; forced interruption and cleanup failure/tamper injection remain unexecuted. No shared realm, business schema or real reviewer was used.

## Executed isolated .NET read API coverage, 2026-12-16

[ADR 0021](../architecture/decisions/0021-isolated-admin-verification-reads.md) adds 18 deterministic cases, bringing the backend suite to 122 passing, zero skips. VA-11/12/17 cover exact signed issuer/audience/client/type/MFA/time/role/duplicate boundaries and separate schemes. VA-13 covers read-only unknown/duplicate queries, bodies and malformed cursors; no command schema is implemented. VA-14 covers SQL-filtered founder/submitter/related/ineligible cases, direct hidden/unknown 404s, bounded opaque-cursor traversal, exact minimal fields and no policy/public-identity/ledger exposure. Current grant/declaration/revision changes deny later requests; snapshot in-flight semantics are documented.

The eight-test PostgreSQL gate now also verifies actual UUID continuation and a SELECT-only role with no mutation, private profile/policy or ledger access. The browser runner with --api passes nine real-provider scenarios plus ADMIN_READ_API_PASS through actual .NET HTTPS metadata/JWKS and JWT/read endpoint processing, with isolated SQLite business fixtures. It checks genuine Admin and Seller token separation, ID-token rejection, current revocation, protected paging, private-data fields and exact unchanged business graph/policy/publication/audit effects. No gateway/Kestrel/full PostgreSQL browser pipeline is claimed. VA-15/16 BFF/session/CSRF, command portions, key rotation/outage recovery and VA-18/19 operational/forced-interruption/tamper cases remain open.

## Required cases

| ID | Layer | Scenario | Required result |
| --- | --- | --- | --- |
| VA-01 | Domain | Every source-state/command pair, including unknown enum/command/reason and same-state requests | Only the five documented edges succeed; every other pair denies without mutation. Preserve persisted enum values. |
| VA-02 | Domain | Freshness just inside/outside five minutes, expiry and future clock tolerance | Exact bounded policy; fake time for deterministic tests; absent/ambiguous assurance fails closed. |
| VA-03 | Policy | Missing/revoked grant, read-only grant, command grant without prerequisite read grant, mismatched client role, missing/revoked conflict declaration | No decision; read privileges cannot approve, suspend or reopen. |
| VA-04 | Policy/database | Administrator linked to founder, submitter or related business; equal subject across different issuers; same email unrelated keys | Conflicted decisions deny; issuer+subject is exact, email is never an identity/grant. No automatic account linking. |
| VA-05 | Database | Normal decision from each allowed source state | Exactly one state/revision change and one ledger event; no tenant/store/member/configuration/publication writes. |
| VA-06 | Database | Concurrent commands sharing expected revision | One winner, one conflict; losing draft retained; exactly one increment/event. |
| VA-07 | Database | Exact operation replay, same UUID with changed payload/actor/target, lost response then readback | Exact authorized replay returns original event/receipt; changed binding conflicts; readback writes nothing. |
| VA-08 | Database | Audit insert fails, state update fails, current grant/conflict changes during decision | Atomic rollback or valid serialization; no unaudited state and no stale authorization grant. Exercise defined lock ordering. |
| VA-09 | Database | Runtime role attempts ledger UPDATE/DELETE, unrelated schema access or grant/declaration editing | Database denies privileges; normal event insert works only through authorized transaction. Operators are not represented as unprivileged runtime roles. |
| VA-10 | Provider/browser | Generated admin user with no OTP, valid password only, wrong/replayed OTP and correct OTP | Enrollment alone never authorizes; required second factor succeeds only via reviewed browser flow. No secret/provider output retained. |
| VA-11 | Provider/browser/API | Public-realm token, forged issuer/audience/ACR, public/client-role token, ID token, alternate client, service-account/password grant | Denied directly at API and through gateway; no business writes or private target disclosure. |
| VA-12 | Provider/browser/API | Existing password-only SSO cookie, reduced/missing ACR, stale assurance/auth_time, future timestamp | Cannot bypass full MFA/freshness; deliberate reauthentication produces validated signed evidence before decision. Record actual provider claim semantics. |
| VA-13 | API | Forged actor, owner/tenant/old status/result status, unknown or duplicate fields, malformed UUID, invalid reason and oversized body | Closed schema rejects request; target relationships and actor are server-derived. |
| VA-14 | API | Foreign/conflicted/unknown targets and minimal queue traversal | Fresh permission/conflict checks apply on every route; no store policies, sourcing data, raw evidence or public identity references leak. Stable bounded cursor behavior. |
| VA-15 | Browser | GET/sign-in, forged/missing CSRF, foreign Origin, duplicated form submit and stale revision | Reads create nothing; deliberate protected submissions only; no automatic retry/approval; preserve uncertain/stale drafts for explicit review. |
| VA-16 | Browser/session | Browser reload, expiry, reviewer revocation, logout and IdP outage | Server-only tokens, bounded sessions, no stale write after revoke/expiry; local session deleted before provider logout. |
| VA-17 | Regression | Admin token on Seller API, Seller token on Admin API, normal Seller onboarding/store/settings | Scheme isolation; public behavior and issuer/subject ownership unchanged. All stores stay Unpublished, even after Verified. |
| VA-18 | Privacy/operations | Invalid request flood, malicious reason/text, failure responses, log/artifact inspection, audit-sink outage | Bounded generic outcomes, no credentials/OTP/private payloads or untrusted actor claims in logs. Successful decisions fail atomically if ledger unavailable. |
| VA-19 | Fixture operations | Success, assertion failure, timeout, interrupted test, cleanup error and deliberate scope tampering | Only recorded owned resources are removed; main realm/client/data counts unchanged; cleanup failure fails gate and reports fixed categories. |

## Disposable fixture design

Use the pinned provider distribution and generated, explicitly named public/admin test realms plus an isolated PostgreSQL database/schema. Never enable or modify `merchora-admin` or create reviewers in the shared development realm. Validate generated-name/ownership markers before mutations. Production client templates remain disabled.

Generate separate fixture principals: MFA-enabled reviewer, password-only/non-enrolled reviewer, reader without decision permission, revoked reviewer, conflicting reviewer linked explicitly to a generated seller, unrelated public owner and unrelated business. Scope reviewer grants/declarations to fixture data. Bootstrap credentials exist only for setup/cleanup and must not be usable as business API tokens.

Provider setup may enroll a generated TOTP seed through fixture administration; privileged authorization still requires an actual browser login with the required second factor and signed tokens. Policy tests use deterministic fake time; real TOTP/provider/browser checks use the provider's clock and record bounded timing separately. Seeds, OTP values, credentials, authorization codes, tokens and raw provider traces remain in scoped memory/private files, never command arguments, screenshots, logs or uploaded artifacts. A mocked JWT or mocked OTP does not close the live MFA gate.

Run real-provider/API tests with HTTPS trust restricted to owned processes/devices. Exercise API routes directly as well as through the gateway and BFF. Snapshot fixture/main counts before/after, including users, grants, verification revisions, decision ledger, public business graph and publication state. Keep controlled outage/privilege/concurrency assertions separate from browser readiness evidence.

Cleanup must remove owned realms, schema/database, server sessions, hosts and temporary private files even on test failure. Never enumerate and delete arbitrary realms, processes or schemas. A timeout or incomplete MFA form is a failed/unexecuted gate, not evidence that policy assertions ran. Retain only fixed phase/error categories and counts.

## Evidence and activation gates

| Gate | Evidence needed before advancing |
| --- | --- |
| Pure policy | VA-01 through VA-04 deterministic suite and complete transition table; no runtime routes or activated clients. |
| Persistence | VA-04 through VA-09 plus relevant privacy cases on actual PostgreSQL, with migration repeatability/rollback and privilege checks. |
| Identity | VA-10 through VA-12 and session cases using real isolated Keycloak/browser MFA; inspect exact trusted claim mappings without storing raw tokens. |
| Admin application | VA-11 through VA-18 directly and through BFF/gateway, with no ordinary Seller regression. |
| Local activation | All applicable gates plus VA-19; owner-reviewed endpoints, enrollment/conflict coverage, secrets, CA trust, recovery, retention and rollback plan. Real admin remains disabled until this separate gate. |

Human identity-conflict coverage, business evidence criteria, legal suitability, audit retention and production operational assurance cannot be established by fixture tests alone. Keep those limitations explicit. Signing, public deployment, verification-policy approval and store publication are independent approvals.
