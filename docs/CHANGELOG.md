# Changelog

## 2026-12-23 - Phase 2 private Seller web development closed

Recorded conditional owner approval and passing [Slice 23 evidence](PHASE_2_ACCEPTANCE.md). Extended the runner with candidate checks, required recovery and recognition cases, mock registration and EF checks, and a local exit summary. No application or deployment change.

## 2026-12-23 - Phase 2 integrated Studio Gallery

Filter by capture, transfer, recognition and review status. Continue a saved draft, retry pending private delivery or revisit local recognition. Batch review remains read-only.

## 2026-12-23 - Phase 2 extended specifications and evidence

Seller drafts support measured dimensions, weight, category-specific fields, sales units, tags and evidence-backed claims. Private history records changes, seller confirmations and corrections across revisions.

## 2026-12-23 - Phase 2 local QR and mock recognition

Review checked GTINs from QR images and compare selected identification evidence with two synthetic references. Stage individual mock suggestions for seller review. Unknown and conflicting inputs request more evidence.

## 2026-12-22 - Phase 2 guided capture and photo editing

Quick capture adds camera framing, local quality warnings, retakes, separate-product batch import and reversible layout edits. Select a primary photo and sync new bindings without replacing stored originals.

## 2026-12-22 - Phase 2 resumable Studio sync

Sync one local product with up to six private angles. Resume interrupted transfers, recover committed results after lost replies, and compare stale revisions before retrying. Requires the PrivateStudioSync migration.

## 2026-12-22 - Phase 2 offline quick capture

Prepare a private store online, capture multiple products and angles offline, and reopen encrypted local drafts after a browser restart. Local saves are separate from online drafts. No automatic uploads.

## 2026-12-22 - Phase 2 consolidated acceptance

Added a repeatable private Studio acceptance runner, cumulative evidence for slices 1–15, a roadmap gap assessment and a proposed seven-slice finish plan. No runtime features activated.

## 2026-12-22 - Phase 2 gallery readiness

Filter saved drafts by identification status, inspect missing details and review readiness across selected pages without editing products.

## 2026-12-22 - Phase 2 identification readiness

The private Seller editor shows missing facts, identifier issues, pending confirmations and server conflicts. Sellers can review the current summary without modifying the draft.

## 2026-12-22 - Phase 2 unified identification review

Combine local barcode and label readings with saved facts and unsaved edits. Resolve each difference before applying selected values together.

## 2026-12-22 - Phase 2 structured label suggestions

Review product name, brand, model and SKU suggestions together. Correct and approve individual values before applying them to the private editor. Saving and confirmation remain separate.

## 2026-12-22 - Phase 2 local label OCR

Seller web reads English label photos locally. Sellers compare, correct and apply one field before choosing whether to confirm and save. Existing confirmed facts remain protected.

## 2026-12-22 - Phase 2 scanner phone checks

Added a synthetic loopback phone fixture, permission recovery guidance, inline preview during startup, optional continuous focus and camera interruption handling. Recorded Android Chrome emulator results and pending physical checks.

## 2026-12-22 - Phase 2 local barcode scanning

Seller web can read EAN-8, UPC-A, EAN-13 and ITF-14 from a camera frame or gallery photo locally. Sellers review a preview and explicitly apply the digits before a separate private draft save. Store duplicate protection and confirmed-field locks remain in force.

## 2026-12-22 - Manual barcode and GTIN management

Added optional GTIN entry, check-digit feedback, individual confirmation and duplicate detection across equivalent zero-padded formats within each store.

## 2026-12-22 - Private Studio SKU management

Added seller and manufacturer SKU fields, explicit confirmation and duplicate feedback that retains unsaved edits. A scoped unique index protects competing saves.

## 2026-12-22 - Structured product facts

Added four optional private draft fields with server-derived provenance, individual confirmation and protected replacement or clearing. Existing draft saves can omit these details.

## 2026-12-22 - Studio Gallery batch review

Added cross-page selection, selection summaries and a private read-only review that rechecks access and every selected revision before returning saved facts.

## 2026-12-22 - Studio Gallery filters and sorting

Seller web can combine name search with confirmation and preview filters, browse in either name order and clear all choices without changing drafts.

## 2026-12-22 - Phase 2 private Studio Gallery

Added paginated name search, confirmation indicators, private thumbnails and larger capture previews in Seller web. Gallery browsing preserves unsaved editor input.

## 2026-12-21 - Phase 2 private originals

Added [immutable original uploads and authorized downloads](modules/product-studio.md) for saved Seller drafts, including private S3-compatible storage and disposable MinIO browser acceptance.

## 2026-12-21 - Phase 2 private Seller drafts

Added [Product Studio](modules/product-studio.md) to Seller web with optional camera or library preview capture, confirmed names, revision checks, private storage and a deterministic color suggestion.

## 2026-12-21 - Seller foundation closeout

Closed [Phase 1 P1-C3](PHASE_1_ACCEPTANCE.md) and reviewed [five open Admin approvals](deployment/admin-s6-operations.md). Managed scopes remain disabled.

## 2026-12-21 — Admin S6

Added an isolated provider logout and two session consumers with durable receipts, bounded lost-reply recovery, stale-restore rejection and selective session denial. Added CI coverage, the [readiness report](testing/admin-s6-readiness.json) and [operational procedures](deployment/admin-s6-operations.md). Managed scopes remain off.

## 2026-12-21 — Admin S5

Added a disposable informed-consent browser scenario and CI command using genuine provider MFA, generated signed source evidence, explicit admission and withdrawal, an encrypted pending-operation journal and browser-host restart tests. Managed scopes stay disabled.

## 2026-12-21 — Admin S4-C

Closed disposable S4 acceptance across all 162 variants. Added observed fences to the combined withdrawal fixture, an [all-mode release runner](../scripts/test-admin-s4-closeout.mjs) and a [revision-bound report](testing/admin-s4-coverage.json). Protected staged schemas against partial downgrade and reduced owner connection churn. No activation or runtime registration.

## 2026-12-21 — Admin S4-B

Added a CI gate for authenticated candidate, incident and source withdrawals across guarded review, lifecycle, proof, session and admission operations. The disposable fixture checks both lock orders, expiry, missing dependencies and denial without extra effects.

## 2026-12-21 — Admin S4-A inventory verification

Added a versioned test manifest, a run-bound verifier, negative coverage tests and a disposable generated-role census. Added the inventory gate to CI. No runtime or schema changes.

## 2026-12-21 — Admin S4 coverage review

Mapped all 15 dependency paths and 47 required actions to current evidence and remaining checks. Fixed three closeout slices in [the S4 plan](deployment/admin-s4-closeout.md). No runtime changes.

## 2026-12-21 — Consolidated Admin S4 lifecycle validation

Added five disposable flow cases spanning fresh sessions, independent review, activation, original receipt recovery and withdrawal between actions. Added phase and stage reporting to the project instructions. No runtime or schema changes.

## 2026-12-21 — Transactional candidate proof consumption

Added a private source-bound step consumer and disposable PostgreSQL gate. The consumer shares lifecycle state, audit and receipt staging with the isolated v2 store. Exact authorized retries return the original receipt. No migration or runtime registration.

## 2026-12-21 — Stored candidate MFA step eligibility

Added a private SELECT-only reader and a 17-case disposable PostgreSQL gate. The reader reopens the stored step in both snapshots and denies consumed references. No migration or runtime registration.

## 2026-12-21 — Source-bound candidate MFA proof steps

Added private derivation from the sealed source-bound root and a 17-case PostgreSQL gate. Reused the reserved MFA reference and existing step primary key. No schema or runtime registration changes.

## 2026-12-21 — Source-bound candidate MFA proof roots

Added an unregistered root writer, consumed-claim filtering for callback reads and a 15-case PostgreSQL gate. Reused the unique challenge constraint without a migration.

## 2026-12-20 — Claimed candidate challenge eligibility

Added a SELECT-only projection and a 14-case disposable PostgreSQL CI gate for generated candidate MFA callbacks. No runtime registration, schema or provider changes.

## 2026-12-20 — Candidate operation consent and claim

Added an unregistered consent recorder, a separate one-shot claim writer, immutable PostgreSQL history and a disposable CI gate covering withdrawal races, rollback and privilege isolation.

## 2026-12-20 — Candidate challenge reservation and cancellation

Added a private reservation writer and a separate deny-only cancellation adapter. Eligibility now rejects cancelled operations and competing bindings. Added a disposable PostgreSQL CI gate for withdrawal ordering, rollback and privilege separation.

## 2026-12-20 — Candidate challenge eligibility

Added a short-lived encrypted binding for issued operator and candidate sessions, a SELECT-only PostgreSQL reader and a disposable CI gate covering substitution, expiry, revocation and withdrawal.

## 2026-12-20 — Source-bound candidate sessions

Added an unregistered candidate session adapter and dedicated PostgreSQL roles for issuance and validation with local revocation. Added both withdrawal orderings for all three operations to CI.

## 2026-12-20 — Issued security sessions for lifecycle reads

The disposable lifecycle reader now derives the scoped session lookup from a private issued handle on both snapshots. The PostgreSQL gate now exercises all three projections with issued sessions in 22 cases.

## 2026-12-20 — Source-bound security session issuance

Added private local session issuance with source locks, bounded expiry, an enrollment limit and a 14-case disposable PostgreSQL gate in CI.

## 2026-12-20 — Source-bound security sessions

Added an unregistered session validation and revocation adapter, an isolated PostgreSQL privilege profile and a CI gate for withdrawal ordering and session isolation.

## 2026-12-20 — Security lifecycle projections

Added an unregistered SELECT-only reader with source and scope checks for context, confirmation and original receipts. Added a disposable withdrawal and privilege gate to CI.

## 2026-12-20 — Source-bound disposable decisions

- Added independent actor/completer union dependency locking and current source/authority checks for decision writes and original replay.
- Added encrypted immutable participant/admission/receipt linkage, raw commit obligations and guarded SELECT-only receipts across managed read probes.
- Added 25 owned PostgreSQL cases covering all transition edges, both participants and withdrawal orderings, rollback/retry, privileges and migration fences. Other nonparticipating paths remain fenced and managed scopes remain off.

## 2026-12-20 — Source-bound disposable completions

- Added unregistered completion writes with coordinated admission/dependency locks and current source/authority checks before exact replay.
- Added encrypted immutable source receipt/admission bindings, atomic audit linkage, raw commit obligations and guarded SELECT-only original receipts; historical unbound completions cannot be adopted.
- Added 20 owned PostgreSQL cases for both withdrawal orderings, rollback/retry, expiry, privileges and migrations. Other paths remain fenced; managed scopes remain off.

## 2026-12-20 — Staged disposable source cutover

- Added off-only immutable scope/participant/DEP evidence storage and serialized owner-only quarantine/credential retirement with exact replay, privilege revocation and connection drain.
- Added unregistered SELECT-only actor/completer dependency guards with fresh final read snapshots, receipt checks and fail-closed encrypted binding handling.
- Fenced nonparticipating generated review/private/legacy/supplier/outbox/recovery paths while retaining strict source admission/deny-only withdrawal; extended owned PostgreSQL and genuine provider gates. No shared rollout or scope activation.

## 2026-12-20 — Genuine source-provider credential acquisition

- Added four owned Keycloak purpose realms with actual operator/candidate/incident browser MFA and dedicated source service credentials, scoped discovery/JWKS/TLS and no fixture token signing in genuine mode.
- Added an independent closed provider-token profile, exact opaque session/token binding and real admission/denial/replay/rollback/current-authority/privacy/cleanup acceptance.
- Eight genuine phases/cleanup, 615 deterministic .NET, eight Node contract and 191 existing PostgreSQL cases pass with Release/EF checks. All-path cutover, real identity/consent approval, BFF/external/operator activation remain separate. See [ADR 0052](architecture/decisions/0052-genuine-source-provider-acquisition.md).

## 2026-12-20 — Authenticated source admission and deny-only withdrawal service

- Added a separate default-off generated private host with independent operator/candidate/source/incident RS256/mTLS purposes and five closed known-reference commands.
- Added encrypted current session grants, SELECT-only authentication, canonically locked actor dependencies and exact scoped admission/confirmed denial/replay integration; runtime cannot provision or expand authority.
- Twenty new/191 total PostgreSQL cases and 592 deterministic .NET tests pass, with Release/EF checks and owned cleanup. Genuine provider/browser acquisition, all-path cutover, actual human consent, external effects and activation remain separate. See [ADR 0051](architecture/decisions/0051-authenticated-source-admission-withdrawal-service.md).

## 2026-12-20 — Generated source acquisition and provenance

- Added unregistered owner-bound one-shot acquisition, independently signed RS256 assertions over pinned mTLS and strict closed canonical source-purpose validation.
- Added encrypted immutable request/provenance tables, narrow acquisition privileges, exact persisted-pair admission and current withdrawal/expiry/rollback guards.
- Twenty new/171 total PostgreSQL cases and 573 deterministic .NET tests pass, with Release/EF checks and owned cleanup. The requested S3 acquisition portion stays separate from authenticated service/BFF, real human consent, all-path cutover and activation. See [ADR 0050](architecture/decisions/0050-generated-source-acquisition-provenance.md).

## 2026-12-19 — Disposable source admission and withdrawal persistence

- Added thirteen private source tables, encrypted trusted facts, independent narrow roles, exact source-event/acquisition/operation replay and symmetric cross-family UUID fencing.
- Added parented monotonic withdrawal/audit/receipt/manifests, current dependency projection, bounded CAS materialization and fixture capacity protection; no runtime routes/DI or external effects.
- 31 new/151 total PostgreSQL cases, 551 deterministic .NET, Release/EF checks pass locally with owned cleanup. Registered a separate CI gate; actual source authenticity, all-path cutover and activation remain open. See [ADR 0049](architecture/decisions/0049-disposable-source-admission-persistence.md).

## 2026-12-19 — Offline source admission and withdrawal contracts

- Added immutable redacted source/bootstrap/identity/consent/admission/dependency facts, separate canonical formats, source-event replay comparison and bounded dependency graph/epoch eligibility.
- Added deny-only audited withdrawal proposals with exact source/candidate/incident scope, current credential checks, immutable original replay and seven required transaction obligations; no runtime state/effects are applied.
- Release/EF checks and 551 deterministic .NET cases pass, including 93 new synthetic cases. Actual signatures, persistence/atomic audit, all-path integration and external/operator activation remain separate. See [ADR 0048](architecture/decisions/0048-offline-source-admission-withdrawal.md).

## 2026-12-18 — Reviewed identity/consent source admission and withdrawal design

- Specified independent source bootstrap, exact identity/consent provenance, separate source/target generations and policy/withdrawal epochs, bounded private acquisition and no automatic grant/activation.
- Reviewed atomic audited tombstones/manifests, immediate current-guard denial, read/write races, dependent participants, original receipt/replay, multi-instance sessions and legacy cutover; added 15-path inventory and 28 planned acceptance cases.
- Defined staged delivery and unresolved real source/operator artifacts. Documentation-only review adds no runtime invalidation claim and preserves the fixed Phase 1 Seller boundary. See [ADR 0047](architecture/decisions/0047-reviewed-source-consent-admission-withdrawal.md).

## 2026-12-18 — Isolated security confirmation and lifecycle BFF

- Added a separate default-off security workspace with safe SELECT-only confirmation, genuine operator MFA, private PostgreSQL-backed encrypted login/session/intent storage and immutable CAS bindings.
- Added deliberate selection, broker challenge/derivation/replacement, unchecked confirmation, exact original-operation receipt/conflict/uncertainty recovery and session-denial/logout handling. Candidate callbacks remain proof-only; identity binding is unavailable in the BFF.
- Added narrow privileges, additive history-protecting migration, deterministic/disposable/genuine owned-stack validation and an independent hosted CI job. Actual source/human approval, all-path invalidation and worker/operator activation remain separate Admin gates. Phase 1 Seller acceptance is unchanged. See [ADR 0046](architecture/decisions/0046-isolated-security-confirmation-lifecycle-bff.md).

## 2026-12-18 — Isolated candidate MFA broker, separate Admin workstream

- Added default-off dual-listener consent/OIDC/private acquisition, exact candidate access/ID verification, encrypted PostgreSQL challenge/session/root/step storage and narrow acquisition privileges.
- Preserved callback no-dispatch, exact operation/session/source bindings, explicit replacement/withdrawal and consumed history. Added 25 signed/profile and 10 database cases plus genuine browser acquisition; local 455 .NET/110 PostgreSQL/44 Node and nine genuine phases pass.
- Registered an independent CI gate; actual source/human/operational/Admin activation remains separate from the approved Phase 1 foundation checklist.

## 2026-12-18 — Approved Phase 1 foundation boundary

- Recorded owner approval and fixed the Seller acceptance checklist; retained identity, Admin and device/release requirements in separate workstreams.
- Began the [consolidated acceptance report](PHASE_1_ACCEPTANCE.md) with exact hosted source/job evidence and unresolved native results; no phase-completion or physical-device pass is implied.

## 2026-12-18 — Phase 1 exit review

- Mapped original Phase 1 Seller capabilities to recorded delivery evidence and identified open identity, Admin/lifecycle, device and operational gaps.
- Proposed a bounded three-milestone development-foundation closeout; scope approval remains pending and existing requirements/gates remain open. See [exit review](PHASE_1_EXIT_REVIEW.md).
- Documentation-only checks; no new runtime validation or phase-completion claim.

## 2026-12-18 — Genuine security operator/private lifecycle validation

- Added optional independently authenticated generated security operators and genuine Keycloak MFA/discovery/JWKS validation of the private TLS/session-bound lifecycle API.
- Eight security and seven existing read-only network phases, 430 deterministic .NET, 100 PostgreSQL and 43 Seller web/fixture Node tests pass; Release/EF checks and owned cleanup pass.
- Kept candidate/source acquisition, BFF, external workers, actual enrollment/decisions and shared activation gated; see [ADR 0044](architecture/decisions/0044-genuine-v2-security-operator-validation.md).

## 2026-12-17 — Isolated private v2 security lifecycle API

- Added independent generated security read/transition gates, strict security JWT/pinned mTLS/current-session binding, SELECT-only context/receipt projections and transactional stored-proof transitions.
- Added 20 real loopback TLS API/PostgreSQL cases and verified-caller audit bindings; 430 deterministic/100 PostgreSQL cases, Release build and EF consistency pass.
- Kept genuine provider/candidate/source/BFF/worker and shared activation gates open.

## 2026-12-17 — Disposable v2 lifecycle persistence

- Added versioned lifecycle receipts/review pins, encrypted private stores, single-use proof consumption, atomic denial epochs/outbox/subject fences and managed legacy lifecycle guards.
- Added separate narrow profiles and database-only outbox CAS with 19 owned PostgreSQL cases; 80 PostgreSQL/430 deterministic tests, Release build and EF consistency pass.
- Kept runtime/security/broker/provider activation closed; real source/callback/worker and operator evidence remain separate.

## 2026-12-17 — Pure v2 lifecycle and reconciliation contracts

- Added purpose-specific offline lifecycle evaluation, versioned source/session/grant/review pins, bound root/step/consumption contracts and current-authorized replay classification.
- Added canonical deny-only obligation and bounded reconciliation/quiescence proposals with 71 deterministic cases; 430 total deterministic tests and Release build pass.
- Preserved existing business formats and lifecycle behavior; no storage, runtime or provider activation.

## 2026-12-17 — Reviewed lifecycle/broker/reconciliation design

- Added ADR 0040, purpose/session/proof-consumption and atomic denial/recovery-fence contracts, 24 planned acceptance cases and staged delivery/operator gates.
- Recorded current evaluator/transaction/outbox gaps, source withdrawal, shared-subject scope and unknown external-delivery constraints without activating any runtime surface.
- Documentation validation only; prior business runtime passes remain historical. All LBI/full VRI/operator gates and Phase 1 remain open.

## 2026-12-17 — Isolated v2 decision BFF intents

- Added independent default-off decision UI/transport, explicit known-completion selection and encrypted immutable preview/confirmation intents.
- Added distinct original Decision receipt display, receipt-first identical retry/conflict/uncertainty recovery and session/lease/CAS isolation with genuine owned-stack browser tests.
- Review build/check/audit, 108 Node, 359 deterministic .NET and 23 v2 PostgreSQL cases pass; genuine decision/completion/read-only evidence is recorded in implementation status. No backend/schema/shared activation or publication change. See ADR 0039.

## 2026-12-17 — Isolated v2 decisions and legacy fence contracts

- Added a separately default-off decision API with effective independent completion, exact replay and minimal original Decision receipts.
- Added narrow grants, managed roots, atomic kind-4 history, locked completion reload and legacy application/SQL fences; documented reviewed drain/credential/history prerequisites without activating shared cutover.
- 359 deterministic .NET, 61 PostgreSQL and 92 Node cases pass; eight genuine decision network phases and the independent 13 completion BFF/seven network phases pass. See ADR 0038.

## 2026-12-17 — Isolated v2 completion API and encrypted intents

- Added a default-off generated completion-only API with exact closed bindings and original-operation receipt/replay over the existing locked narrow writer.
- Added independent encrypted Review intents, display-bound synthetic finding selection, preview/confirmation, saved restart recovery and explicit receipt/conflict/uncertainty handling.
- 350 deterministic .NET, 47 PostgreSQL and 91 Node cases pass; 13 genuine completion BFF/seven network phases pass. No shared configuration, real decisions or publication. See ADR 0037.

## 2026-12-17 — Isolated v2 business-review BFF and read-only UI

- Added a separate default-disabled Review Next app with purpose-derived encrypted sessions, independent cookies/key/database and genuine MFA/logout.
- Added bounded Origin/CSRF known-reference forms and exact three-GET closed transport/UI, current-access session clearing and distinct current/original result displays; no commands/intents or enumeration.
- Review check/build/audit, 10 new Node cases and nine genuine browser + seven network phases pass; 349 deterministic/46 PostgreSQL and 80 total Node cases pass. Shared configuration/data and real activation stay separate.

## 2026-12-17 — Genuine v2 review-read network validation

- Added owned genuine Keycloak/MFA purpose profiles and a seven-phase TLS/Kestrel/YARP/SELECT-only PostgreSQL read gate with privacy, full snapshot and verified cleanup checks.
- Fixed v2 raw-path rejection before YARP normalizes escaped aliases; other namespaces retain existing behavior.
- All seven phases, 349 deterministic .NET, 46 PostgreSQL, 70 Node and preserved nine legacy genuine MFA + read API checks pass. No shared configuration/client/data, write/BFF or real activation change.

## 2026-12-17 — Isolated v2 business-review authentication and reads

- Added a separate default-off generated read host with exact signed business JWT/MFA/role validation and actual SELECT-only privilege/scope startup checks.
- Added minimal scoped current review/known-completion contexts and original-actor receipts, bounded no-store errors/responses, raw-path/body rules and a shared rate partition; no write/business/legacy/security service registration.
- Added 28 deterministic API cases and eight disposable API/PostgreSQL cases. Build/349 deterministic cases/all 38 prior database regressions pass; no schema/shared provider/client or real activation change. Genuine provider/network proof remains separate.

## 2026-12-16 — Disposable v2 reference, receipt and canonical-binding persistence

- Added immutable public-reference and minimal completion-receipt schema, format pins, parent binding trigger and populated-history downgrade protection.
- Added unregistered locked v2 completion/public-reference/known-operation receipt methods with atomic canonical reservation/audit/receipt and current original-actor replay.
- Added ten passing disposable PostgreSQL cases and CI gate; 12 existing review, 16 legacy PostgreSQL and 321 deterministic cases pass. No runtime/shared migration/provider/client or real activation.

## 2026-12-16 — Pure v2 wire and authority contracts

- Added closed buffered v2 command/context/receipt/error validators, lossless revisions and canonical references with immutable parsed commands.
- Added versioned semantic command/current-authority/prospective-grant digests, exact eight-role purpose mapping and separate in-memory case Suspend/Reopen permissions.
- Added typed unimplemented authority/identity/MFA/supplier ports and 88 deterministic synthetic cases; all 321 deterministic cases and Release build pass. No runtime, schema/provider/client or real authority activation.

## 2026-12-16 — Versioned review/lifecycle API and authority design

- Specified closed v2 review/completion/decision/lifecycle contexts, commands and original-actor receipts with lossless bindings and private explicit intents.
- Designed distinct business/security/candidate signed purposes, trusted attestations/input supply, completion-bound decision/legacy fences and transactional denial reconciliation.
- Added 20 planned VRI cases and independent delivery gates. No code, schema/provider change, runtime registration or actual authority/activation.

## 2026-12-16 — Disposable review and reviewer-lifecycle persistence

- Added policy/input/completion/enrollment/current-authority/global-operation/audit storage and an unregistered four-role PostgreSQL adapter with locked current evaluation and atomic effects.
- Added original-actor read/replay, input revision invalidation, lifecycle denial audit/provenance and cross-kind reservation for historical/future legacy decisions; preserved unmigrated legacy EF queries with an SQL-only lock column.
- Added 12 disposable migration/concurrency/rollback/privilege scenarios and a CI runner. Shared migrations, runtime APIs/BFF, actual policy/reviewers/provider actions and activation remain separate.

## 2026-12-16 — Offline review eligibility and reviewer lifecycle

- Added immutable bounded policy/input/evidence/finding/completion and authority snapshots with deterministic versioned digests.
- Added pure completion/approval eligibility and enrollment transition proposals, current scoped independent authority, finite validity, generation binding and post-suspension MFA/review requirements.
- Added 79 deterministic synthetic cases. No runtime registration, persistence, provider changes, actual policy/reviewers or activation.

## 2026-12-16 — Review policy, completion and reviewer lifecycle design

- Specified immutable policy versions, independent input revisions, provenance-bound completion, invalidation and future versioned decision/intent bindings.
- Specified independent scoped enrollment/grant/conflict authority, finite validity, emergency denial, recovery and provider/session reconciliation without runtime changes.
- Added 20 planned acceptance cases and an open owner/operator register. Real criteria, human separation, lifetimes/evidence, enrollment and activation remain unapproved.

## 2026-12-16 — Complete real Admin command-browser fixture

- Added genuine generated Keycloak MFA/command roles through production Next/TLS/YARP/Kestrel to three-role disposable PostgreSQL, preserving ordinary read modes.
- Added exact ledger/state/business-effect verification, all transitions, concurrent claims/revisions, committed-response and Next process loss, explicit receipt/retry, current-read replay, revocation and real read-only/Seller scheme denial.
- Added four fixture contract/edge tests and a separate CI gate. Real policy/review completion, reviewer lifecycle, shared activation, operations and publication remain separate.

## 2026-12-16 — Isolated Admin BFF decision intents

- Added default-off deliberate prepare/confirm, encrypted session-bound persistent send claims, exact-binding retry and explicit authorized receipt readback.
- Added stale/uncertain comparison, local discard, known-reference lookup, session/target cleanup and responsive private forms without altering the existing read-only upstream allowlist.
- Added 20 intent/protocol/workflow cases and eight controlled production-Next browser phases; real provider/PostgreSQL command-browser validation and real activation remain separate.

## 2026-12-16 — Isolated Admin command/context/receipt APIs

- Added default-off generated-fixture-only endpoints, strict string-revision/closed JSON contracts and generic bounded failures.
- Preserved atomic decision/replay semantics with typed authorization/target/conflict results; added independent original-actor receipt reads and separate validated PostgreSQL roles.
- Added 32 deterministic cases and eight disposable API/PostgreSQL scenarios. BFF remains read-only; real reviewers/criteria/activation and publication stay closed.

## 2026-12-16 — Admin decision workflow design

- Specified closed command/context/receipt contracts, lossless revisions, current authorization/replay mapping and separate database roles.
- Designed deliberate encrypted BFF intents, persistent send claims, conflict handling and explicit uncertain-result readback/retry.
- Added 18 planned acceptance cases and open operator activation criteria; no runtime command, fixture/real decision, production reason or client activation.

## 2026-12-16 — Disposable PostgreSQL Admin full stack and operations

- Added generated PostgreSQL/SELECT-only Kestrel fixtures through the existing real Admin BFF/YARP/browser gate, with exact business-row snapshots.
- Added database/privilege/identity/session-key failures, provider signing rollover, invalid-request/rate-limit privacy checks and explicit recovery.
- Added owner-checked container/artifact cleanup helpers and real success/assertion/deadline/cooperative-interruption tests. Shared Admin, decisions and publication remain closed.

## 2026-12-16 — Isolated Admin BFF and review UI

- Added a separate Next.js Admin app with explicit system-browser MFA, server-held access tokens, independent encrypted sessions/Secure HttpOnly cookies, Origin/action-bound CSRF and local-before-provider logout. Refresh/ID tokens are not persisted.
- Added server-rendered read-only queue/detail, opaque paging, plain-text labels, empty/unavailable/expired states and responsive layout. Every data request uses the existing protected API; no decisions, policies, publication or provisioning surface exists.
- Extracted the unchanged Seller encryption/store core into a shared server primitive with guarded session updates. Seller regressions/build pass; Admin adds nine security cases. The disposable browser gate passes nine UI/session phases through actual Kestrel/YARP/Keycloak, including restart, revocation, expiry, outage and logout. Shared admin remains disabled; no real reviewers or schema changes.

## 2026-12-16 — Isolated .NET Admin verification reads

- Added a separate HTTPS/RS256 Admin scheme with exact issuer/client/API audience, strict duplicate/type/time/MFA/client-role validation, constrained identity-document fetches and no-store read endpoints. Feature remains disabled outside explicit isolated testing.
- Added conflict-filtered queue/detail projections, bounded keyset pages and encrypted ephemeral reviewer/grant/declaration-bound cursors. Current coverage is checked per request; PostgreSQL reads use a consistent read-only transaction and a separate SELECT-only principal.
- Added 18 deterministic cases: 122 backend tests pass. All eight disposable PostgreSQL tests pass; real Keycloak MFA tokens pass through actual .NET HTTPS discovery/JWKS validation and API authorization with isolated SQLite business fixtures. No migration, shared configuration, actual approval or publication change. CI includes the real-provider API gate.

## 2026-12-16 — Disposable administrator browser MFA

- Added a digest-pinned Keycloak 26.4.7/HTTPS/Chromium gate with generated administrator/public realms, confidential S256 clients and synthetic password/TOTP users. No shared provider/service/database configuration changes.
- Enforced minimum ACR and non-reusable LoA for full password plus OTP on each privileged authorization. Nine browser/provider scenarios cover enrollment blocking, incorrect/replayed OTP, SSO/ACR downgrade resistance, full renewal, signed token/nonce boundaries, public/client isolation, disabled grants and actual short-token expiry.
- Added seven deterministic JOSE/claim/TOTP/fixture tests: all 31 Node tests pass, along with web type checks, production build and zero-vulnerability production dependency audit. CI includes a separate disposable MFA job. Runtime .NET authentication and Admin API/BFF remain separate gates; real admin stays disabled.

## 2026-12-15 — Disposable verification persistence

- Added verification revisions, current cases, exact-identity reviewer grants/conflicts and a constrained decision ledger under ADR 0019. Migrations preserve existing statuses; onboarding initializes revision zero.
- Added an unregistered PostgreSQL adapter with current row locks, in-transaction policy evaluation, expected revisions, bound replay/readback, atomic status/audit and microsecond-stable receipts. Reopened cases require review of the current revision.
- Separate explicit role grants restrict meaningful authorization edits and audit UPDATE/DELETE/TRUNCATE. Seven real PostgreSQL tests pass in a fresh container; 104 deterministic tests and Release/model checks pass. CI includes the disposable gate. No shared migration, real approval, provider/admin activation or API route.

## 2026-12-15 — Pure seller verification decision policy

- Added the five-edge Domain transition table and offline Application contracts/evaluator for exact administrator facts, assurance/freshness, read plus operation permissions, current independent conflict coverage, self-decision denial, target/revision validation and explicit reason configuration.
- Return proposals without modifying SellerProfile or business permissions; the default reason catalog denies all commands. No endpoints, DI registration, migrations, provider changes, real approvals or publication.
- Added 35 deterministic policy cases; the full suite passes 104 with zero skips. Release build has zero warnings/errors and EF reports no model changes. Real MFA, persistence/audit/idempotence and admin activation remain separate gates.

## 2026-12-14 — Isolated verification administration design

- Documented ADR 0017, separate privileged identity/MFA/current-grant requirements, explicit self-conflict declarations and five named verification transitions preserving current enum storage.
- Specified revision/operation-bound decisions, atomic append-only audit, minimal private review surfaces and a 19-case disposable acceptance matrix with separate domain/database/provider/browser gates.
- Updated scope, architecture, roadmap, module/status and risk documentation. Design only: no runtime routes, migrations, provider/client activation, real approvals or publication. Provider assurance, hidden-identity conflicts and operational/evidence policy remain unverified limitations.

## 2026-12-14 — Native iOS real-backend setup gate

- Added a separate macOS setup gate with fresh PostgreSQL 17, generated Keycloak identities, actual API/YARP and simulator-scoped HTTPS trust. Shared production widgets exercise explicit setup, foreign isolation, settings revision recovery, secure restoration and provider logout; SQL independently checks exact effects.
- Added an XCTest-owned integration entrypoint whose bounded loopback result channel requires Flutter's actual post-teardown result. Corrected the fixture frontend origin, replaced the competing Flutter-CLI/XCTest attachment after startup failure and replaced a failed screen-marker observation. Preserve the separate read-only native gate and privacy-safe diagnostics.
- Local protocol/API/SQL preflight, Flutter analysis, 49 Flutter tests, 24 Node tests, backend build and 69 deterministic .NET tests passed. Native iOS setup passed on `081005e` in run `49263972717`, including all 13 phases, actual framework success, exact OAuth/logout counters and independent SQL postchecks; owned cleanup passed. Physical-device/signing/release and verification/publication remain separate.

## 2026-12-14 — Complete native Android Seller setup validation

- Passed the complete production-widget setup flow on the owned Android API 35 emulator with real Keycloak/PostgreSQL/API/YARP, including foreign slug/access denial, settings concurrency, retained draft recovery, secure restoration and provider/local logout.
- Independently verified exact owned database effects and unchanged foreign grants; the separate read-only native gate also passed with unchanged business counts. Main development business data stays empty.
- Added the opt-in setup case to CI and strengthened the companion's single-submit/event reporting with delayed-response checks. Added privacy-safe native diagnostics, a loading-frame draft regression and ADR 0016/runbook/status evidence. iOS write-flow and physical/signing/release gates remain separate.

## 2026-12-14 — Mobile private store settings

- Added a private settings editor with supported country/currency/language choices and bounded description/policies, using the existing authorized revision-checked configuration API.
- Added explicit current-value comparison and keep/discard choices after conflicts or uncertain results, with no automatic retry or silent draft replacement. Private policies clear on exit, session end and access denial; stores remain unpublished.
- Added bounded native PUT, controller/API/widget/HTTP tests, HTTPS denial coverage, ADR 0015 and runbook/status updates. Native write-flow, verification administration and release validation remain open.

## 2026-12-13 — Seller mobile private store creation

- Added explicit store-name/slug submission under the current seller's owned tenant using the existing authenticated API; stores remain unpublished.
- Added bounded validation, private response checks, conflict/uncertain-result review, ephemeral drafts and session-safe completion. Confirmed creation refreshes discovery and remains distinct from a later read failure.
- Added controller/API/narrow-layout regression tests and invalid-token HTTPS store-command coverage, ADR 0014 and runbook/status updates. Mobile settings, verification approval, publication and native/device release gates remain separate.

## 2026-12-11 — Seller mobile account and seller onboarding

- Added explicit account provisioning and seller business creation from a separate signed-in setup screen, using existing authenticated APIs and server-derived ownership. Sign-in/status reads remain read-only; new businesses stay pending verification.
- Added bounded native POST transport, business-name validation, existing-business readback, conflict/uncertain-result handling, duplicate submission guards and logout/expiry protection. Unsaved names stay in form memory and clear on leaving/sign-out.
- Added controller/transport/widget regression coverage, ADR 0013 and runbook/status updates. Mobile store creation/settings, staff, verification approval and publication remain separate.

## 2026-12-11 — Seller mobile development activation

- Enabled only the reviewed local Seller mobile client beside Seller web after the recorded native gates. Exact Code/S256 callback/logout, narrow scopes and disabled unrelated apps/admin are verified; import templates stay disabled.
- Added shared loopback HTTPS, project-scoped development trust, guarded issuer transition and strict API issuer/backchannel validation. Preserved web secrets, session database and business counts; no real seller users or stores seeded.
- Added preview/apply/enable and owned-process start/stop tooling, Flutter debug public-CA configuration, TLS/authorization guard tests, ADR 0012 and runbooks. Local executed results and remaining physical-device/mobile-setup/release gates are recorded in implementation status.

## 2026-12-11 — iOS browser gate verified

- Passed the full production iOS simulator AppAuth/Keychain/HTTPS scenario on `64dfdd2`: private detail, visible paginated store 21, real process restoration, provider-confirmed logout, local deletion and signed-out relaunch. Fixed actionable-row and pinned-provider logout selectors and synchronized browser return on the surviving app.
- Recorded observed native evidence and remaining physical-device/activation/release gates. Real mobile stays disabled. The targeted Android DDS-startup retry passed, making all six jobs green for `64dfdd2`, without relaxing test assertions.
- Continued initial WebKit accessibility stabilization after a duplicate attempt delivered the form without exposed fields: bounded native viewport swipes and fixed diagnostic flags, with no authorization reload or HTML injection. Its hosted result is tracked separately from the passing `64dfdd2` run.
- Passed the full native gate again on `a0e41f1`, exercising two viewport swipes before secure input and completing all restoration/logout/relaunch assertions and cleanup. The same commit's PR Android native test also passed without skips.
- Confirmed the independent `a0e41f1` PR iOS run also passed after three viewport swipes; all six PR workflow jobs are green. Closed the simulator validation slice with real mobile still disabled and later activation/device/release work explicit.

## 2026-12-11 — iOS provider transport follow-up

- Confirmed all five established jobs pass on `06a9069`; its targeted iOS retry reached real credentials before an upstream response timeout. Expanded bounded fixture/UI waits and added fixed transport-delivery flags. Fifteen Node tests and real Keycloak/TLS protocol preflight pass; the full native iOS gate remains pending.

## 2026-12-10 — iOS secure-field test and CI dependency repair

- Observed real iOS credentials, code callback, S256 exchange and authenticated HTTPS reads; repaired the subsequent private-screen accessibility handoff. Added stricter single-login restoration and provider-confirmed logout counters; full native gate remains pending.

- Continued the real iOS browser gate with focused-browser typing after secure-field tap, keyboard readiness and allowlisted interaction/provider-page counters. Native execution results remain explicit in implementation status; real mobile remains disabled.
- Pinned the vulnerable transitive Microsoft.Bcl.Cryptography dependency to the advisory's patched 10.0.16 without suppressing audit. Local Release build and 59 deterministic tests passed; host runtime patching remains a separate deployment requirement.

## 2026-12-09 — iOS browser validation infrastructure

- Added a separate XCTest UI target and hosted macOS gate for the production AppAuth browser, HTTPS private discovery, process-restored Keychain session and provider-confirmed logout.
- Added a disposable real Keycloak/TLS fixture with a signed-token, synthetic read-only API; no main client or business data is changed. Trust is confined to the job-owned simulator and credential output is suppressed.
- Added two fixture security tests and a real local HTTPS/PKCE/logout protocol preflight. Executed results and pending native evidence are recorded in implementation status; release and real-client activation remain separate gates.

## 2026-12-09 — Native mobile validation gates

- Confirmed all prior hosted jobs, including unsigned iOS compilation, passed for aa65112.
- Added real platform storage runtime coverage and a job-owned iOS simulator gate, plus a pinned Linux/KVM Android job for real system-browser PKCE/private discovery/logout fixtures.
- Updated native driver ownership checks for a fresh API 35 AVD, cross-platform CI paths, Chrome preparation, fixed phase diagnostics and CDP connection reuse. Runtime results and remaining activation gates are recorded separately in implementation status; real mobile activation remains conditional.
- Verified all five hosted jobs for 35df653: real Android AppAuth/Chrome/Keycloak login, private store reads, secure restoration and logout; actual Android/iOS platform vault checks; Android and unsigned iOS builds; established backend/web/live regressions. Fixed Android fixture form submission, added a separate credential-safe companion preflight and corrected iOS simulator compatibility. Real iOS browser/provider flow and physical-device/release gates remain open; the real mobile client is still disabled.

## 2026-12-08 — Seller mobile native session and discovery foundation

- Added separate pinned Flutter Android/iOS Seller app with AppAuth system-browser PKCE, environment-bound short secure sessions, expiry/restore/logout and private dashboard/list/detail screens. Reuses existing read APIs; no business provisioning, permission grant, policy fetch or publication on login.
- Added fail-closed configuration/storage behavior, serialized credential deletion, stale-operation guards, bounded nonredirecting HTTP reads, Android backup/transfer exclusions and debug-only loopback cleartext. Release is unsigned and HTTPS-only; iOS uses device-only Keychain and an app-specific access group.
- Added Flutter security/widget tests, opt-in disposable Android/Chrome/Keycloak integration harness, Android and unsigned iOS CI builds, ADR 0010 and a local runbook. Exact executed results, failed attempts and remaining native/platform gates are recorded in implementation status. Real mobile activation is gated on native evidence; other app/admin activation is unchanged.

## 2026-12-08 — Explicit seller web onboarding and store setup

- Added dedicated account setup, pending seller onboarding, private store creation and owner configuration forms. Sign-in/GETs stay read-only; tenant selection for creation comes from the authenticated seller, and all stores remain unpublished.
- Added closed command/method/path allowlists, exact-Origin plus session/resource-bound CSRF, streamed form limits and strict field validation. No tokens reach browser requests; private policy text appears only as escaped owner settings fields.
- Added encrypted five-minute session/action-bound form drafts for validation/conflict feedback, original-revision preservation, comparison/discard/reload and safe integer revision handling. Added explicit field labels and responsive settings layout.
- Extended web security tests from 5 to 12 and the existing real Chromium scenario for fresh explicit setup, forged requests, collisions/idempotence, stale tabs, new-session draft isolation, plain-text markup and revoked writes. Added ADR 0009 and updated setup/security/testing documentation. Final build/live/CI evidence is recorded in implementation status.
- Verified [hosted Linux CI for 612af5e](https://github.com/nexaconnect12-lab/merchora-platform/actions/runs/48030476235): 59 deterministic .NET, 12 web security and 15 live tests passed, including the expanded Chromium setup scenario. Builds/types, migration/Compose checks, production audit (zero vulnerabilities) and stack cleanup passed. The web setup slice is complete; Phase 1 remains in progress.

## 2026-12-08 — Seller web sign-in and private dashboard foundation

- Added a separate pinned Next.js seller application with confidential Authorization Code + S256/state/nonce sign-in, ID-token signature verification, server-only encrypted SQLite sessions, opaque HTTP-only cookies and exact-Origin POST logout/login. Refresh/ID tokens are discarded; no tokens or policy text enter browser props/storage.
- Added responsive private dashboard/store selection, bounded pagination, read-only authorized store details and empty/error states. Existing backend authorization remains authoritative; sign-in creates no account/business/grant and all stores stay unpublished.
- Added five web security tests and a real Chromium live scenario covering callback attacks/replay, session expiry/cookies, pagination, layout, outage, revocation and logout. Extended verification/CI for Node, web types/build/audit and browser installation. Added ADR 0008/local runbook and scoped client setup/start scripts.
- Configured only local seller-web after fixture validation, with exact loopback callback/logout and private generated secrets; repeated configuration converged. Other five public clients/admin remain disabled. Local app health and real client login-page navigation passed without submitting real credentials. Final local/hosted evidence is recorded in implementation status.
- Verified [hosted Linux CI for b1af038](https://github.com/nexaconnect12-lab/merchora-platform/actions/runs/48019758118): 59 deterministic .NET, 5 web security and 15 live tests passed, including real Chromium/Keycloak/Next.js. Builds, types, migration/Compose checks, production audit (zero vulnerabilities) and stack cleanup passed. The seller web foundation is complete; Phase 1 remains in progress.

## 2026-12-08 — Private owner store discovery and dashboard summaries

- Added authenticated self-scoped store listing with bounded slug-keyset pagination and minimal configuration-state summaries, plus a single-query dashboard aggregate for accessible total/configured/unconfigured stores.
- Reused current founding-owner/store-member authorization; revoked/foreign stores are excluded from pages and counts. No policy text, locale, profile identity or member flags appear in summaries; empty accounts are not provisioned. Added ADR 0007 and updated API/security/module docs.
- Local Release build passed with zero warnings/errors; 59 deterministic and 14 live tests passed. Verified SQL pagination, cursor continuation after grant removal, independent product flags, no policy leakage and current tenant/store revocation. No migration/dependency was added; model consistency and Compose validation passed.
- Activated the tested API; health/OpenAPI and anonymous denial checks passed on direct/gateway paths. Real profiles/stores/configurations remain empty, public clients disabled and generated resources cleaned. Hosted CI is observed after push.
- Verified [hosted Linux CI for 68be2ff](https://github.com/nexaconnect12-lab/merchora-platform/actions/runs/48013801153): 59 deterministic and 14 live tests passed, zero build warnings/errors, migration consistency, Compose validation and stack cleanup passed. The discovery/dashboard API slice is complete; Phase 1 remains in progress.

## 2026-12-08 — Versioned owner store configuration

- Added private owner-scoped configuration GET/full-replacement PUT for description, business country, default currency, preferred language and delivery/return/cancellation policies. Strict code/text bounds and unknown-field rejection preserve store metadata, memberships, verification and Unpublished state.
- Added optional composite-parent StoreConfigurations with positive revisions and supported-code checks. Initial reads write nothing; compare-and-swap inserts/updates reject stale writes without overwrites. Current owner/member locks serialize writes against revocation. Added ADR 0006 and updated API/security/data documentation.
- Local Release build passed with zero warnings/errors; 50 deterministic and 13 live tests passed, including concurrent first/subsequent writes, revoked/cross-tenant access, optional-text clearing and native constraints. Applied the additive migration, verified a no-op repeat and activated the tested healthy API. Real configuration/store/member tables remain empty; public clients disabled and test resources cleaned. Hosted CI is recorded after push.
- Verified [hosted Linux CI for d35797f](https://github.com/nexaconnect12-lab/merchora-platform/actions/runs/48011946135): 50 deterministic and 13 live tests passed, zero build warnings/errors, migration consistency, Compose validation and stack cleanup passed. The configuration slice is complete; Phase 1 remains in progress.

## 2026-12-08 — Unpublished stores and profile-linked authorization

- Added strict owner-authorized store creation and private store reads with canonical globally unique slugs. Atomic insert/member creation, stable same-input retries, multiple stores, generic collision conflicts and revoked-grant preservation are implemented.
- Added profile-linked StoreMembers with composite tenant/store and profile FKs. Authorization joins exact identity, current founding tenant ownership, store and explicit Studio edit/approve flags. Legacy StoreMemberships is retained unchanged but inactive; no grants are silently converted.
- Added store migration, Unpublished-only/slug constraints, readiness projections/index checks and ADR 0005. Local Release build passed with zero warnings/errors; 42 deterministic and 12 live tests passed, covering rollback, concurrent global slug claims, cross-tenant privacy, revocation, legacy denial and native constraints.
- Applied the additive development migration and verified a no-op repeat; activated the tested API and verified health/OpenAPI/anonymous denial. Real store/member/legacy counts remain zero, public clients disabled and generated resources cleaned. Hosted CI is recorded separately after push.
- Verified [hosted Linux CI for 8ed62f7](https://github.com/nexaconnect12-lab/merchora-platform/actions/runs/47909584927): 42 deterministic and 12 live tests passed, Release builds had zero warnings/errors, and migration consistency, Compose validation and stack cleanup passed. The store slice is complete; Phase 1 remains in progress.

## 2026-12-07 — Explicit seller onboarding and tenant ownership

- Added pending SellerProfile, initial Tenant and Owner TenantMember creation in one idempotent transaction, using the existing authenticated shared profile and server-assigned IDs/status/role.
- Added strict self-only seller onboarding/profile and owner-scoped tenant reads. Changed names conflict; retries never restore revoked ownership, approve a seller or grant store access. Unknown body fields and binding errors return generic client errors.
- Added parent FKs, uniqueness/state constraints, owner-index readiness, atomic rollback and real concurrent/cross-tenant/revocation/corrupt-membership tests. Added ADR 0004 and module/security/API documentation.
- Applied the additive development migration and verified a no-op repeat; activated the tested API, verified health/OpenAPI/anonymous denial, and confirmed real seller/tenant/member counts remain zero with clients still disabled.
- Verified [hosted Linux CI for a3fbd12](https://github.com/nexaconnect12-lab/merchora-platform/actions/runs/47859455626): 32 deterministic and 11 live tests passed, Release builds had zero warnings/errors, and migration consistency, Compose validation and stack cleanup passed. The slice is complete; Phase 1 remains in progress.

## 2026-12-07 — Phase 1 shared user profiles

- Owner authorized the next slice after Phase 0 close-out. Added minimal global UserProfile persistence keyed by exact issuer+subject, with UTC creation and a unique PostgreSQL C-collated index.
- Added authenticated self-only GET and bodyless idempotent POST account endpoints. Parameterized insert-on-conflict handles concurrent creation; responses expose only ID/creation time, and provisioning grants no business permissions.
- Added profile migration, readiness checks for its table/index, explicit OpenAPI responses and ADR 0003. Extended tests for claim bounds, missing/duplicate identity, self-only/body rejection, twelve concurrent real-token requests, Seller/Customer reuse, changed email, identity separation and unchanged memberships.
- Applied the additive migration locally and verified a no-op repeat; activated the tested API build with readiness/OpenAPI/anonymous-access checks. The real profile table remains empty and public app clients remain disabled.
- Verified hosted Linux CI for implementation commit 663eb0a: 26 deterministic and 10 live tests, Release builds without warnings/errors, migration consistency and Compose cleanup passed. The profile slice is complete; remaining Phase 1 work is tracked separately.

## 2026-12-07 — Additive realm upgrade and dependency readiness

- Added a local-only identity setup CLI and PowerShell wrapper: preview/apply, missing scope/mapper/default-link creation, full conflict preflight, disabled-client guards and zero-change repetition. Custom settings are preserved.
- Upgraded the existing development realm with three scopes and eighteen default links, then verified a repeat made no changes. All six app clients remain disabled.
- API readiness now checks migration history, required membership columns/index, and fresh issuer-bound discovery/signing keys; bounded failures return generic 503 and liveness remains independent.
- Added isolated upgrade, schema and controlled TCP/HTTP failure/recovery tests plus deterministic privacy/timeout/redirect/invalid-key tests. Extended fixture admin-token refresh to support longer runs and cleanup.
- Restarted only the verified owned development API from a separate ignored runtime copy; API readiness/liveness/OpenAPI and gateway liveness return 200.
- Verified hosted Linux CI for implementation commit 03a5896: 17 deterministic tests, 8 live tests, migration/Compose checks and Release builds passed without warnings/errors. Closed the Phase 0 development foundation; Phase 1 remains unstarted pending owner authorization.

## 2026-12-07 — Live identity and authorization security slice

- Added five opt-in real Keycloak/PostgreSQL integration tests, an isolated runner and a Linux CI job. Tests launch their own API/YARP hosts, use generated realms/schema, clean up owned resources and retain public app/admin client states.
- Covered Authorization Code + S256 PKCE, challenge/verifier errors and replay; real JWT discovery/signature/issuer/audience/expiry; tenant/store/subject/permission isolation, revocation and PostgreSQL uniqueness through direct and gateway paths.
- Fixed missing subject/profile/email token claims by explicitly defining and assigning the built-in scopes in the realm import. Existing realms are unchanged and require an additive scope migration before enabling clients.
- Set JWT clock tolerance explicitly to 30 seconds. Test HTTP user-agent handles Secure cookies only for validated localhost realm login actions; production SSL policy is retained.
- Allowed up to two minutes for cold Keycloak realm import after hosted CI exposed an insufficient initial startup wait; authentication checks remain unchanged.
- Verified the corrective commit on hosted Linux CI: Release builds passed without warnings/errors, all six deterministic tests and all five live security tests passed, and the job-owned stack was cleaned up.

## 2026-12-07 — Local services started and verified

- Started PostgreSQL and Keycloak using ignored, randomly generated local credentials; applied the initial migration and verified repeated application was a no-op.
- Started API and gateway on loopback; verified health/readiness/OpenAPI and anonymous access denial directly and through YARP. Verified public realm discovery and signing keys.
- Resolved the Docker-engine blocker and recorded remaining authenticated integration checks. Prevented development-guide setup from overwriting an existing local environment file.

## 2026-12-07 — Commit and push workflow

- Owner authorized a clear scoped commit and normal GitHub push after every completed implementation slice, with no repeated permission request.
- Updated root and role instructions, the agreement and development guide. Delivery includes relevant checks, documentation updates, staged-content review and remote-commit verification. Separate approval remains required for merging; force-pushes and unrelated user changes are excluded.

## 2026-12-07 — Phase 0 foundation

- Adopted the owner master agreement, with one authoritative roadmap and explicit 3D/AR/Object Capture deferral.
- Added role instructions, architecture/security/requirements documents and module/environment/integration documentation.
- Added modular .NET 10 platform, independent Studio domain/contracts, deterministic recognition and membership-based authorization.
- Added YARP gateway, health checks, development OpenAPI, local PostgreSQL/Keycloak configuration, schema migration tooling, deterministic tests and CI.
- No mobile/web applications, live providers, public hosting, payments, billing or publication implemented. See implementation status for executed validation and remaining blockers.
