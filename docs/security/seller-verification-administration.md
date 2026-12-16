# Seller verification administration design

[ADR 0031](../architecture/decisions/0031-versioned-review-lifecycle-api-authority-design.md) designs closed v2 review/lifecycle routes, distinct signed purposes, trusted proof/input authority, decision/legacy fencing and denial reconciliation. [VRI acceptance](../testing/versioned-review-lifecycle-api.md) is entirely planned. This adds no actual criteria, provider/client/schema change, endpoint/DI or activation; historical foundation evidence below retains its prior scope.

[ADR 0030](../architecture/decisions/0030-disposable-review-lifecycle-persistence.md) adds generated-disposable policy/input/completion/lifecycle persistence and audit/locking/privilege proof only. No shared migration, current runtime integration, real policy/evidence/enrollment, provider actions or publication follows. See the [runbook](../deployment/review-lifecycle-persistence.md) and updated [RC portions](../testing/review-policy-completion-reviewer-lifecycle.md); historical statements below retain their baseline scope.

[ADR 0028](../architecture/decisions/0028-review-policy-completion-reviewer-lifecycle.md) adds design-only [review-policy/completion and reviewer-lifecycle contracts](review-policy-completion-reviewer-lifecycle.md), [planned RC acceptance](../testing/review-policy-completion-reviewer-lifecycle.md) and an [open operator register](../deployment/review-policy-reviewer-lifecycle.md). No current runtime change or real criterion/reviewer/evidence/activation follows. ADR 0027's combined generated command-browser proof is delivered; earlier entries below retain historical scope.

[ADR 0026](../architecture/decisions/0026-isolated-admin-bff-decisions.md) implements the guarded BFF decision workflow after ADR 0025: explicit preparation/confirmation, session-bound encrypted intents/CAS, conflict comparison, exact-operation receipt/retry and lifecycle cleanup. Only generated fixture profiles may enable it. Controlled API/browser evidence does not activate real reviewers or close the combined Keycloak/PostgreSQL command-browser, production criteria/completion, operations or publication gates.

[ADR 0025](../architecture/decisions/0025-isolated-admin-command-api.md) adds default-off generated-fixture command/context/receipt registration and separately validated PostgreSQL reader/receipt/writer connections. The [workflow contract](admin-decision-workflow.md) now distinguishes implemented APIs from still-proposed BFF intents/forms. Atomic commands use synthetic reasons only in the isolated service; current read/original-actor receipt/replay checks do not create decisions. Production reasons, real criteria/review-completion authority, client/reviewer activation and publication stay closed.

[ADR 0024](../architecture/decisions/0024-admin-decision-workflow-design.md) fixes the next proposed command/context/receipt and BFF intent contracts in the [decision workflow](admin-decision-workflow.md), with [AD-01–AD-18 planned acceptance](../testing/admin-decision-workflow.md). This progression is design only: existing read endpoints and default-empty production reasons remain unchanged. Command registration/forms, independent receipt access, review-completion authority and real activation are not delivered.

[ADR 0023](../architecture/decisions/0023-postgres-admin-full-stack-operations.md) adds disposable PostgreSQL-backed full read-stack validation and named operational failures. Runtime requests hold only generated SELECT privileges; owner migration/fixture controls remain stdin-only. Business rows stay identical across reads/outages/recovery. Session-key loss discards unreadable sessions; provider rollover retains old verification keys and may require explicit fresh MFA after cache refresh. Cleanup refusal/deletion errors fail the gate. Real lifecycle/recovery, production sinks, emergency key removal, forced full-stack interruption, commands and shared activation remain separate.

Design baseline, 2026-12-14. This slice documents the next Phase 1 boundary; it implements no runtime authorization, decision endpoint, schema migration, admin client or approval operation. See [ADR 0017](../architecture/decisions/0017-isolated-seller-verification-administration.md) and the [acceptance matrix](../testing/seller-verification-administration.md).

Progression, 2026-12-15: the separately authorized [pure policy slice](../architecture/decisions/0018-pure-verification-decision-policy.md) implements offline contracts/evaluation and deterministic tests only. It adds no setter to `SellerProfile`, verification revision column, route, grant store or activated administrator client. The production reason catalog remains empty; proposed audit/database/provider behavior below is still a later gate.

Progression, 2026-12-15: [ADR 0019](../architecture/decisions/0019-disposable-verification-persistence.md) adds additive revision/case/grant/conflict/ledger persistence and an unregistered PostgreSQL transaction adapter. Seven real disposable PostgreSQL tests pass, with separate runtime privilege checks. No shared database is migrated and no real reviewer/client/route is activated. Historical design statements below describe the original baseline and future runtime workflow; the [database runbook](../deployment/seller-verification-database.md) specifies implemented persistence and remaining gates.

Progression, 2026-12-16: [ADR 0020](../architecture/decisions/0020-disposable-administrator-browser-mfa.md) records nine passing real Keycloak/HTTPS/Chromium scenarios and seven new deterministic token/fixture cases. The generated fixture uses minimum ACR, zero-age password/OTP and no cookie shortcut; signed claims, downgrade/replay and actual short-token expiry are checked. This does not configure the shared admin realm or implement .NET authentication/API/BFF. See [MFA runbook](../deployment/administrator-mfa-gate.md).

Progression, 2026-12-16: [ADR 0021](../architecture/decisions/0021-isolated-admin-verification-reads.md) implements isolated .NET Admin authentication and queue/detail GETs with current grants/conflicts, minimal projections and bound opaque cursors. It defaults off and requires VerificationTesting. Real provider tokens pass through .NET; PostgreSQL SELECT-only permissions are tested separately. No shared activation or decision/BFF surface is included. The [read API runbook](../deployment/admin-verification-reads.md) fixes implemented response/error behavior.

Progression, 2026-12-16: [ADR 0022](../architecture/decisions/0022-isolated-admin-bff-review-ui.md) adds a separate isolated Admin BFF/read-only UI, server-held tokens, independent encrypted sessions, deliberate MFA/login/logout, session-action CSRF and actual Kestrel/YARP browser evidence. Nine UI phases pass; no real realm/client/reviewer activation or decisions are included. See [runbook](../deployment/admin-bff-isolated.md).

## Current implementation at the original design baseline

`SellerProfile` starts in `PendingVerification`. The persisted enum is `PendingVerification=0`, `Verified=1`, `Rejected=2`, `Suspended=3`; the database permits these values, but there is no public status setter, decision service, verification revision or audit ledger. Existing onboarding retries preserve state. Seller sign-in and GET requests do not provision or approve businesses. Stores are constrained to `Unpublished`.

The shipped `merchora-admin` realm is disabled, has no application clients and configures an OTP enrollment required action. Enrollment configuration is not evidence that every privileged authentication enforces a second factor. The bootstrap master administrator is an infrastructure fixture/operator identity, never a verification reviewer.

## Identity and authorization contract

| Boundary | Required future behavior |
| --- | --- |
| Issuer | Accept one exact reviewed administrator issuer in an explicit admin authentication scheme. Never add it to the existing public Seller scheme's issuer list. |
| Audience/client | Require the proposed `merchora-admin-api` audience and exact reviewed Admin web authorized party. These names are design contracts, not configured clients. Reject public audiences, ID tokens, service accounts, password grants and arbitrary clients. |
| Human access | Use a separate confidential Admin web BFF with system-browser Authorization Code/S256, state/nonce/signature checks and server-held tokens. Registration, direct grants, service-account grants and offline access stay disabled. |
| Reviewer grant | Require current, explicitly provisioned database grants for the administrator's exact issuer+subject: `verification.read` plus the command-specific permission for any decision, in addition to matching trusted API-client role claims. No email matching, header-selected identity, arbitrary realm role, public Seller role or master-admin privilege grants review access. |
| Direct API | Every admin route names the admin scheme and policy explicitly. Public routes continue to accept only their public scheme. Gateway routing never substitutes for authorization. |
| Data scope | `verification.read` grants an explicit cross-tenant review queue containing minimal case metadata. `verification.decide` permits decisions only on eligible current cases. Neither permission grants store configuration, sourcing/policy access, membership repair, publication or identity administration. |
| Revocation | Check active reviewer grants and conflict declarations on every read and inside each decision transaction; no repair or automatic recreation on sign-in. A cached JWT role alone is insufficient. |

Public identity and privileged identity remain separate keys even for the same person. Equal subject strings across issuers do not imply a link. Admin sign-in must not create a public `UserProfile`, seller, tenant or store. Administrative events never grant ordinary seller access; an administrator using Seller needs their independently authenticated public identity and existing ownership checks.

## MFA and session gate

The proposed initial browser profile requires password plus TOTP for every privileged login; other second factors and recovery mechanisms need their own reviewed proof. A requested ACR value, enrolled OTP credential, realm role or client-supplied header is not MFA evidence.

Use the proposed exact assurance value `urn:merchora:admin:mfa`. Configure its trusted provider flow/mapping only in a generated test realm first. Require that value and a bounded authentication time in the signed access token, and validate the ID token separately at the BFF. Missing, ambiguous or mismatched assurance/time claims fail closed. Do not infer authentication strength from an unverified claim or merely from numeric LoA.

Proposed initial limits: access tokens at most five minutes, BFF idle timeout ten minutes and absolute session lifetime thirty minutes. Every decision needs full MFA authentication within five minutes, allowing only the existing thirty-second timestamp tolerance. Reject future authentication times beyond that tolerance and expired assurance. Step-up uses a deliberate fresh browser authentication and a newly validated token; request parameters alone do not satisfy the backend. The disposable test must prove that `auth_time` and ACR refer to the required full authentication, including SSO-cookie and password-only downgrade attempts; do not assume last-OTP freshness from `auth_time` without that proof.

Keycloak 26.4.7 documents required OTP executions and ACR/LoA step-up configuration. Its effective flow, token mapper outputs and freshness semantics still need execution against the pinned distribution. See the [versioned provider guide](https://www.keycloak.org/docs/26.4.7/server_admin/index.html#_step-up-authentication). No provider configuration is changed by this design.

Local logout deletes the server session before bounded provider logout. Cookies are Secure/HttpOnly with exact-origin, session/action-bound CSRF protection for decisions; tokens never enter browser storage, props or logs. No persistent refresh session is introduced initially. Database grant revocation is checked immediately; identity-provider session revocation alone may leave a previously issued token valid until its short expiry. Production session storage, disaster recovery and immediate IdP revocation requirements remain separate operational gates.

The session expires at the earliest of token expiry, idle limit and absolute limit; without refresh, a five-minute access token cannot silently sustain a thirty-minute session. A deliberate full-MFA browser renewal validates a new token and rotates the server session handle; it does not extend an existing absolute cap without starting a new fully authenticated session.

## Self-approval and conflicts of interest

Separate realms prevent accidental privilege sharing but cannot identify whether two accounts belong to one human. Add an explicit reviewed conflict declaration keyed by administrator issuer+subject. It records linked public profile IDs or a reviewed declaration of no public accounts, its reviewer, revision and effective/review times. Missing or withdrawn declarations deny decisions. Creating or changing one's own declaration is forbidden; grant/declaration provisioning is a separately controlled process, not a seller or reviewer command.

Inside the decision transaction, resolve the case's founding seller/public profile from persisted relationships. Reject the reviewer if their declared public identities include the founding owner, the case/evidence submitter, or a declared related business. Compare exact persisted keys, never email, display name or equal subjects across realms. A conflict declaration is deny information, not a grant to view or operate the linked public account. The queue should omit conflicted cases; a direct target request must independently deny them without disclosing private business details.

Undeclared alternate accounts or personal relationships cannot be reliably detected by this model. Require managed administrator enrollment and independently reviewed declarations before real decisions. This slice does not claim complete human-identity resolution or an automated authenticity check.

## Verification transitions

The table is the proposed minimum state machine for later domain implementation. Preserve existing enum storage values; use named commands, never arbitrary status replacement. Each valid change requires a deliberate submission, an expected revision, a supported reason code, case eligibility, current reviewer authorization and an atomic audit event.

| Current | Command | Result | Required permission and additional rule |
| --- | --- | --- | --- |
| PendingVerification | Approve | Verified | `verification.decide`; explicit completed review and conflict-free reviewer |
| PendingVerification | Reject | Rejected | `verification.decide`; supported rejection reason |
| Verified | Suspend | Suspended | Separate `verification.suspend` grant; supported restriction reason |
| Rejected | Reopen | PendingVerification | Separate `verification.reopen` grant; explicit reassessment reason |
| Suspended | Reopen | PendingVerification | `verification.reopen`; reassessment required, no direct restoration to Verified |

All other edges, same-state commands, missing/unknown reasons and direct Suspended/Rejected-to-Verified changes are denied. Reopening never reuses a prior approval as fresh evidence. No automatic state change follows login, GET, onboarding retry, elapsed time, a store edit, or a recognition suggestion. A replay of the same successful operation is readback, not a new same-state transition.

Verification concerns the seller review state only. `Verified` must not publish a store, change membership, unlock payments, attest product authenticity or make a legal/compliance claim. Suspension does not silently remove memberships or erase seller data. Any commercial restrictions or public badges require an independently specified consumer and authorization.

The business review checklist, evidence requirements, supported reason catalog and seller-facing explanations need owner review before decision commands can be activated. The initial engineering implementation must not invent legal eligibility rules or collect identity documents.

## Proposed command and persistence boundary

Future endpoint proposals, not implemented routes:

| Surface | Contract |
| --- | --- |
| `GET /api/admin/seller-verifications` | Bounded opaque-cursor queue for `verification.read`; minimal case IDs, display label, status, revision and timestamps; no provisioning or policy/evidence bodies. |
| `GET /api/admin/seller-verifications/{sellerId}` | Current eligible review projection after fresh authorization/conflict checks. Resolve tenant/owner server-side; no private sourcing or store policy text. |
| `POST /api/admin/seller-verifications/{sellerId}/decisions` | Closed schema: operation UUID, expected revision, named command and supported reason code. Actor, previous/result status, timestamp, grants and ownership are server-derived. |

Plan a verification revision on `SellerProfile` (initially zero for existing records, preserving their current status), a current review-case record, reviewer grants/conflict declarations and a separate append-only decision ledger. These are future additive migrations, not fields introduced by this slice. Never reset existing statuses during migration. The public API continues to expose only the caller's existing status projection; admin notes, conflict links and reviewer identities are not added to it.

Resolve and lock the current grant/declaration and seller/case records in a documented consistent order. Recheck grant, current conflict declaration, owner/case binding, eligible source state and expected revision inside one database transaction. Update state/revision and insert exactly one immutable decision event atomically. A database/audit failure rolls back both. Do not call Keycloak, send messages or publish an event externally inside that transaction. Future notifications require a transactional outbox in a separate slice.

Bind the operation UUID to actor issuer+subject, target seller/case and a canonical command fingerprint. A committed exact retry returns only its existing decision receipt after current read authorization; a changed payload or target conflicts. A stale revision returns 409 without altering the existing state or user's draft. A lost response requires explicit readback, never automatic command resubmission. Reads and failed authorization must not increment a verification revision or repair relationships.

Proposed errors: 401 invalid/missing authentication; 403 valid but insufficient administrator assurance/grant; 404 unknown or inaccessible/conflicted target after authenticated permission checks; 400/413/415 invalid/bounded request; 409 revision, operation or transition conflict; 429 rate limit. BFF responses remain generic, avoid target-existence leaks and render reason labels as plain text. Exact response/receipt schemas must be fixed before API implementation.

## Audit and data handling

Each successful event records event/operation IDs, exact actor issuer+subject, internal target seller/case IDs, old/new state and revision, command/reason code, server UTC time, grant/declaration revision and verified assurance/time reference. Store only the minimum authentication evidence, never tokens, passwords, OTP seeds/codes, entire claims, private policy text, identity-document bodies or arbitrary free-text notes. A replay returns the same event ID and writes nothing new.

Make the ledger append-only for the runtime database role. Deny application update/delete access and test those privileges; append-only application methods alone are insufficient. Database operators remain privileged: this is not cryptographic tamper-proof storage. Audit query/export permissions, retention, deletion/rectification duties, backup/restore and operational access require review before real personal data is collected. Identity references in this ledger are personal data and must not be copied into ordinary application logs.

Use a separate migration owner and least-privileged runtime principal. The runtime must not own the ledger, inherit its owner role, or have schema/role-management privileges that bypass its UPDATE/DELETE restrictions. Do not treat the current development database-owner connection as proof of this future runtime boundary.

Rejected authentication/authorization and malformed requests emit bounded security outcome codes/correlation IDs to the operational security sink, without untrusted actor/target strings or payloads. Do not let unauthenticated traffic create target-specific business audit records. Failure to persist a successful decision's ledger event must fail the decision; handling operational telemetry outages and abuse limits is a separately tested deployment policy.

## Delivery gates

1. **This slice:** design, traceable acceptance matrix and documented limitations only. Existing templates, issuers, client secrets, data, API behavior and unpublished stores remain unchanged.
2. **Implemented offline 2026-12-15:** pure verification command/state/revision/reason contracts and deterministic policy tests, including complete transition coverage and conflict/self-decision denial. No routes, provider changes or real approvals. Typed snapshots require future trusted adapters; successful proposals are not persisted decisions.
3. **Implemented and disposable-validated 2026-12-15:** additive migrations and PostgreSQL transaction/revision/idempotence/audit-privilege tests. No shared migration, runtime route or real reviewer activation; see ADR 0019.
4. **Disposable provider/browser proof implemented 2026-12-16:** generated realms/clients and actual required MFA/assurance/expiry/downgrade tests pass under ADR 0020. A runtime .NET token adapter, managed real enrollment/recovery and application/session integration remain later gates. Main admin realm stays disabled.
5. **Read API and BFF implemented in isolation 2026-12-16:** ADR 0021 supplies exact .NET authentication/current grants/minimal GETs; ADR 0022 adds independent encrypted sessions, action CSRF and real Kestrel/YARP browser reads. Full PostgreSQL-backed browser execution, commands, managed operational controls and real activation remain later gates. Complete all applicable acceptance cases before requesting activation.
6. Real admin activation, managed reviewer enrollment/conflict declarations, MFA recovery, audit operations and production access require a separate reviewed operational change. Verification never authorizes publication.
