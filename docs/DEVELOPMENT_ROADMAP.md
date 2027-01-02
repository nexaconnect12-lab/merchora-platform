# Authoritative development roadmap

## Current stage

**Production Integration · Stage 17 · Slice 5.** [Private promotions and multi-store checkout pricing](modules/promotions.md). Phase 9 launch remains on HOLD pending owner approval. Paid AI, publication and managed scopes remain disabled.

## Earlier stages

**Production Integration · Stage 16 · Slice 8.** [Replenishment and supplier management](modules/replenishment.md). Phase 9 launch remains on HOLD pending owner approval. Paid AI, managed scopes and publication remain disabled.

**Production Integration · Stage 15 · Slice 3.** [Recover interrupted Android Chrome setup on the dedicated manual emulator](modules/manual-development.md). Phase 9 remains on HOLD. Paid AI, publication and managed scopes remain disabled.

**Phase 2 delivery summary.** [Private Seller draft capture](modules/product-studio.md) is delivered. [Private original storage and retrieval](modules/product-studio.md#phase-2--private-originals) are delivered. The [private Studio Gallery](modules/product-studio.md#phase-2--private-studio-gallery) supports paging, combined name search and filters, name ordering and authorized previews. [Multi-selection and read-only batch review](modules/product-studio.md#phase-2--read-only-batch-review) are delivered. [Structured draft facts](modules/product-studio.md#phase-2--structured-draft-facts) include brand, category, model, description and individual seller confirmation. [Seller and manufacturer SKU management](modules/product-studio.md#phase-2--product-identification) supports separate confirmation and store-scoped duplicate detection. [Manual barcode entry](modules/product-studio.md#phase-2--manual-barcode-entry) validates GTINs and detects equivalent codes within a store. [Local barcode scanning](modules/product-studio.md#phase-2---local-barcode-scanning) adds camera and photo review. [Phone acceptance](modules/product-studio.md#phone-acceptance) has Android emulator evidence. Both physical browsers remain pending. [Local English label OCR](modules/product-studio.md#local-label-ocr) supports individual approval of product name, brand, model and SKU suggestions. [Unified identification review](modules/product-studio.md#unified-identification-review) combines local readings with draft edits and explicit conflict choices. [Identification readiness](modules/product-studio.md#identification-readiness) provides advisory checks in the private editor. [Gallery readiness](modules/product-studio.md#gallery-readiness) includes saved status filters, missing facts and read-only batch summaries. [Phase 1](PHASE_1_ACCEPTANCE.md) remains complete. [Admin approvals](deployment/admin-s6-operations.md) remain open and managed scopes stay disabled.

## Earlier progress records

2026-12-21 — Phase 1 Seller P1-C3 awaits owner closeout. Admin [S6 owned consumer acceptance](deployment/admin-s6-operations.md) passed. Next is independent review of the outstanding operational artifacts before any shared integration decision. Recovery and managed activation stay blocked.

2026-12-21 — Seller Phase 1 P1-C3 awaits owner closeout. Admin [S5 owned browser acceptance](deployment/admin-s5-consent.md) is complete. Next is S6 external consumer acknowledgment, quiescence and operational readiness. Keep managed scopes disabled and require separate authorization for external integration.

2026-12-21 — Phase 1 Seller P1-C3 awaits owner closeout. Admin [S4 disposable guarded/fenced acceptance is complete](deployment/admin-s4-closeout.md). Next is S5 genuine owned identity and informed consent browser acceptance, including withdrawal and uncertainty recovery. Keep managed scopes disabled. S6 and shared activation remain separate.

2026-12-21 — Seller Phase 1 P1-C3 awaits owner closeout. Admin [S4-B](deployment/admin-s4-closeout.md) exercises authenticated withdrawal. One S4 slice remains, S4-C observed fences and revision-bound closeout. Managed scopes stay off.

2026-12-21 — Seller Phase 1 P1-C3 awaits owner closeout. Admin [S4-A](deployment/admin-s4-closeout.md) inventory verification is implemented. Two slices remain in order, S4-B authenticated withdrawal sweep followed by S4-C observed fences and closeout.

2026-12-21 — Phase 1 Seller P1-C3 awaits owner closeout. Separate Admin S4 remains open. The [fixed S4 plan](deployment/admin-s4-closeout.md) supersedes earlier next-slice recommendations. S4-A verifies the executable inventory, S4-B exercises authenticated withdrawal against participating paths and S4-C proves residual fences and records closeout. Keep managed scopes off.

2026-12-21 — Phase 1 Seller P1-C1/C2 evidence remains pinned. P1-C3 awaits owner closeout. Separate Admin S4 validation now covers a continuous generated reviewer lifecycle in disposable PostgreSQL. See [ADR 0069](architecture/decisions/0069-source-lifecycle-flow.md).

2026-12-21 Admin S4 progression. [ADR 0068](architecture/decisions/0068-source-step-consumption.md) ties proof consumption to disposable ValidateMfa, Review and Activate operations. Runtime activation and other lifecycle paths remain separate. Seller Phase 1 closeout is unchanged.

2026-12-21 Admin S4 progression. [ADR 0067](architecture/decisions/0067-stored-step-eligibility.md) covers disposable stored-step eligibility. Proof consumption, lifecycle mutation and managed activation remain separate. Seller Phase 1 closeout is unchanged.

2026-12-21 Admin S4 progression. [ADR 0066](architecture/decisions/0066-source-candidate-steps.md) adds private proof-step derivation for the reserved operation. Step consumption, lifecycle writes and activation remain separate from this work and Seller Phase 1 closeout.

2026-12-21 Admin S4 progression. [ADR 0065](architecture/decisions/0065-source-candidate-roots.md) adds disposable source-bound candidate MFA proof roots. Proof-step issuance, lifecycle writes, genuine callbacks and activation remain separate. No change to Seller Phase 1 closeout.

2026-12-20 Admin S4 progression. [ADR 0064](architecture/decisions/0064-claimed-callback-eligibility.md) covers disposable read-only post-claim MFA checks. Provider acquisition, proof persistence and activation remain separate. Seller Phase 1 closeout is unchanged.

2026-12-20 Admin progression. [ADR 0063](architecture/decisions/0063-candidate-operation-consent.md) adds operation-specific consent and a single claim per candidate challenge. Next recommended slice is a disposable, read-only check of claimed challenge eligibility against generated candidate MFA callback facts. Keep actual provider exchange, proof creation, token release, lifecycle writes, BFF, workers and managed activation off.

2026-12-20 Admin progression. [ADR 0062](architecture/decisions/0062-source-challenge-reservations.md) adds private challenge reservation and exact candidate cancellation. Next recommended slice is disposable operation-specific candidate consent and one-shot challenge claim with withdrawal-order and rollback tests. Keep provider exchange, proof creation, token release, lifecycle writes, BFF, workers and managed activation off.

2026-12-20 Admin progression. [ADR 0061](architecture/decisions/0061-source-bound-candidate-challenge.md) covers private read-only challenge binding and eligibility. Next recommended slice is disposable challenge reservation and deny-only cancellation under participant dependency locks, with withdrawal-order and rollback tests. Keep consent capture, broker callbacks, proof creation, token release, lifecycle writes, BFF, workers and managed activation off.

2026-12-20 Admin progression. [ADR 0060](architecture/decisions/0060-source-bound-candidate-sessions.md) covers isolated candidate sessions and local denial. Next recommended slice is a disposable candidate challenge binding and read-only eligibility check using issued operator and candidate sessions. Keep proof creation, lifecycle commands, token release, BFF, workers and managed activation off.

2026-12-20 Admin progression. [ADR 0059](architecture/decisions/0059-issued-security-session-lifecycle-reads.md) connects issued operator sessions to the three guarded security projections. Next recommended slice is disposable source-bound candidate session issuance, validation and deny-only revocation with withdrawal-order tests. Keep proof acquisition, token release, lifecycle writes, BFF, workers and managed activation off.

2026-12-20 Admin progression. [ADR 0058](architecture/decisions/0058-source-bound-security-session-issuance.md) covers isolated source-bound security session issuance. Next recommended slice is disposable integration of issued security sessions with the guarded lifecycle read, confirmation and known-operation receipt projections. Keep token release, lifecycle mutation, broker, BFF, workers and managed activation off.

2026-12-20 Admin progression. [ADR 0057](architecture/decisions/0057-source-bound-security-sessions.md) covers isolated security session validation and deny-only local revocation. Next recommended slice is disposable source-bound security session issuance with admission and withdrawal ordering. Keep token release, lifecycle mutation, broker, BFF, worker dispatch and managed scopes off.

2026-12-20 Admin progression. [ADR 0056](architecture/decisions/0056-source-bound-lifecycle-reads.md) covers disposable security lifecycle projections under current participant and session checks. Next recommended slice is disposable source-bound security session validation and revocation with withdrawal-order tests. Keep lifecycle mutation, broker, BFF, worker dispatch and managed scopes off.

2026-12-20 Admin progression: [ADR 0055](architecture/decisions/0055-source-bound-decisions.md) adds unregistered source-bound decisions with independent actor/completer union locks, encrypted original source receipt pins and disposable withdrawal-order/rollback/migration/privilege validation. Other nonparticipating paths remain fenced and scopes remain off. Next recommended bounded request: source-bound security lifecycle read/confirmation and known-operation receipt projections in disposable resources; retain mutation/broker/BFF/worker fences. Full workflow/external/operator acceptance and P1-C3 owner closeout remain separate. Earlier entries retain historical scope.

2026-12-20 Admin progression: [ADR 0054](architecture/decisions/0054-source-bound-completions.md) adds unregistered source-bound completion writes/replay/receipts, canonical source locking, encrypted immutable original receipt/admission linkage and disposable withdrawal-order/rollback/migration/privilege validation. All other paths remain fenced and managed scopes remain off. Next recommended bounded request: source-bound decision writes/replay/receipts with current independent actor/completer dependencies, both withdrawal orderings and atomic rollback in disposable resources. Runtime APIs/BFFs/workers, real source/consent approval, external/operator gates and P1-C3 owner closeout remain separate. Earlier entries retain historical scope.

2026-12-20 Admin progression: [ADR 0053](architecture/decisions/0053-staged-source-cutover.md) delivers fence-first S4 staging in disposable resources: immutable off-state/participant/DEP records, SELECT-only source-bound actor/completer read validation, exact generated credential revocation and drain, and owned route fences across DEP-01–15. No managed scope can be enabled. Active completion/decision/lifecycle/BFF/worker integration and real S5/S6/operator gates remain separate. Next recommended bounded request: source-bound completion-write/replay/receipt integration with canonical dependency locking and withdrawal-order/audit-rollback tests; preserve all nonparticipating fences. The fixed Phase 1 Seller boundary and P1-C3 owner closeout are unchanged. Earlier entries retain delivery-time scope.

2026-12-20 Admin progression: [ADR 0052](architecture/decisions/0052-genuine-source-provider-acquisition.md) completes the requested genuine owned-provider credential gate: three actual Keycloak browser MFA/PKCE/nonce ceremonies, a separate service-account grant, independent scoped discovery/JWKS/TLS, exact database session/purpose bindings and integrated admission/confirmed deny-only withdrawal. Eight genuine phases/cleanup, 615 deterministic .NET and eight Node contract cases pass with Release/EF checks. Next recommended request: S4 staged all-path dependency guarding and managed-source cutover in disposable resources; keep managed scopes off until every applicable DEP path is guarded/fenced. Actual human/source/consent approval, BFF/external/operator gates and P1-C3 owner closeout remain separate. Earlier entries retain historical scope.

2026-12-20 Admin progression: [ADR 0051](architecture/decisions/0051-authenticated-source-admission-withdrawal-service.md) delivers the requested generated authenticated service portion of S3: separate default-off private host, operator/candidate/source/incident JWT/mTLS purposes, persisted current scopes/sessions/known references and locked dependency-aware admission/deny-only withdrawal. Twenty new owned service cases and 592 deterministic tests pass with Release/EF checks. Next recommended request: genuine generated Keycloak human MFA/source-service credential acquisition for this boundary. Full S3/S4 all-path cutover, S5/S6 real workflow/external/operator gates and P1-C3 owner closeout remain separate. Earlier entries retain historical scope.

2026-12-20 Admin progression: delivered the S3 generated acquisition portion under [ADR 0050](architecture/decisions/0050-generated-source-acquisition-provenance.md): independent pinned mTLS/RS256 assertions, owner-known one-shot requests, encrypted immutable provenance and integration with locked S2 admission. Twenty new network/PostgreSQL cases and 573 deterministic cases pass. Next separately requested boundary: authenticated private admission and deny-only withdrawal service; full S3–S6/DEP coverage and owner activation remain open. The approved Phase 1 Seller boundary and pending P1-C3 closeout are unchanged.

Latest Admin delivery: [ADR 0049](architecture/decisions/0049-disposable-source-admission-persistence.md) completes unregistered S2 encrypted source/consent/admission/dependency/tombstone/audit/receipt/manifest persistence with narrow roles, exact event/operation reservation, actual lock ordering, atomic rollback and bounded deny-only materialization. 31 new/151 total PostgreSQL cases, 551 deterministic .NET, Release/EF checks pass locally with owned cleanup; hosted registration is not a pass. Next bounded request is S3 private generated-source identity/consent admission and withdrawal acquisition with pinned mTLS and actual signature/recipient/nonce checks. All-path S4 cutover, real workflow and external/operator gates remain separate; Phase 1 Seller acceptance is unchanged. Earlier entries retain delivery-time scope.

Latest Admin delivery: [ADR 0048](architecture/decisions/0048-offline-source-admission-withdrawal.md) completes pure offline S1 source enrollment/identity/consent admission, current dependency-epoch eligibility, source-event replay and audited withdrawal proposals. Release/EF checks and 551 deterministic .NET tests (93 new) pass; no runtime/storage/signature/all-path invalidation evidence follows. Next bounded request is S2 unregistered disposable PostgreSQL admission/dependency/tombstone/audit/manifest persistence with reservation, locking, concurrency, rollback, migration and privilege tests. S3–S6 and real source/operator activation remain separate. The fixed Phase 1 Seller boundary stays unchanged; earlier entries retain delivery-time scope.

Latest separate Admin design: [ADR 0047](architecture/decisions/0047-reviewed-source-consent-admission-withdrawal.md) reviews independent source/consent admission and audited withdrawal with 28 planned acceptance cases across 15 managed authorization paths. Atomic source epochs/tombstones, bounded fanout, current dependent-participant guards, read/write linearization, legacy/session fencing and recovery/restore are specified; no runtime invalidation or actual source approval is delivered. Next bounded request is S1 pure offline admission/dependency/withdrawal proposals with deterministic synthetic tests. Later persistence, acquisition, all-path cutover, genuine workflow and external consumer/operator gates stay separate. Phase 1's fixed Seller acceptance/closeout boundary is unchanged. Earlier entries retain delivery-time scope.

Latest separate Admin delivery: [ADR 0046](architecture/decisions/0046-isolated-security-confirmation-lifecycle-bff.md) adds a default-off security workspace, SELECT-only confirmation, private encrypted PostgreSQL sessions/intents, deliberate broker proof acquisition/confirmation and exact receipt/conflict/uncertainty recovery. Local Release/EF, 458 deterministic .NET, 120 PostgreSQL, 10 security web/45 Seller fixture/37 business Review Node tests and four security prerequisite plus nine genuine BFF phases pass with owned cleanup. Its hosted CI job is registered, not claimed passed. Next recommended Admin request is reviewed independently sourced identity/consent admission and audited withdrawal/all-path invalidation contracts. Real sources, external consumers, distributed acknowledgment/quiescence and operational activation remain separate. Phase 1's fixed P1-C3 owner acceptance is unchanged.

Latest Admin workstream delivery: [ADR 0045](architecture/decisions/0045-isolated-candidate-mfa-broker-acquisition.md) adds default-off isolated candidate consent/MFA callback, encrypted challenge/session/root persistence and private bound step issuance/replacement. 455 deterministic .NET, 110 PostgreSQL, 44 Seller web/fixture Node and nine genuine acquisition/security phases pass locally with owned cleanup. This does not extend the approved Phase 1 checklist. Full source/worker/BFF/operator gates remain open in Admin; next is separately requested security confirmation/BFF integration. See the [Seller acceptance report](PHASE_1_ACCEPTANCE.md) for the independent P1-C2 state.

The [Seller development foundation](PHASE_1_ACCEPTANCE.md) closed on 2026-12-21. Identity, Admin and device/release gates remain separate.

Phase 1 planning review, 2026-12-18: the [exit review and fixed completion plan](PHASE_1_EXIT_REVIEW.md) maps delivered Seller capabilities and open identity/Admin/device/operational work. It recommends a development-foundation exit with three remaining milestones: owner scope decision, consolidated Seller acceptance, and closeout/Phase 2 handover. **This rebaseline is proposed, not approved; Phase 1 stays open and no requirement or gate is waived.** The historical “next recommended slice” entries below do not themselves define an ever-growing exit checklist.

Latest owner-authorized slice: [ADR 0044](architecture/decisions/0044-genuine-v2-security-operator-validation.md) delivers genuine generated security-operator password/TOTP, exact purpose tokens, scoped provider discovery/JWKS and private mTLS/session-bound lifecycle validation against owned PostgreSQL. Eight genuine security phases, seven existing read-only network phases, 430 deterministic .NET, 100 PostgreSQL and 43 Seller web/fixture Node tests pass; Release/EF checks pass. Candidate roots/steps/source/consent and local sessions remain owner fixtures. Next recommended request: isolated candidate-purpose MFA attestation-broker challenge/callback/session and bound step issuance with generated source/consent fixtures against the genuine owned stack. Keep real source approval, security confirmation BFF, audited all-path source invalidation, external consumers and activation separate. Phase 1 and every full LBI/VRI/operator row remain open. Earlier entries retain delivery-time scope.

Latest owner-authorized slice: [ADR 0043](architecture/decisions/0043-isolated-v2-security-lifecycle-api.md) delivers separate generated-only private security read/transition gates, exact security-purpose JWT parsing, actual pinned Kestrel mTLS, live session/current grant binding, SELECT-only lifecycle context/receipts and transactional stored-attestation integration. Release/EF checks, 430 deterministic and 100 PostgreSQL cases pass, including 20 new private TLS API cases. Static fixture signing metadata is not genuine Keycloak/candidate MFA evidence. Next recommended request: genuine generated Keycloak security-purpose operator MFA and private TLS/session-bound lifecycle API validation against owned PostgreSQL, including purpose isolation, exact operation recovery, denial/privacy and owned cleanup; keep candidate/broker acquisition, security BFF, source workflows and external consumers separate. Phase 1 and every full LBI/VRI/operator row remain open.

Latest owner-authorized slice: [ADR 0042](architecture/decisions/0042-disposable-v2-lifecycle-persistence.md) delivers unregistered disposable lifecycle/proof/session/source/receipt/review-pin/denial-outbox persistence, narrow private profiles, atomic denial epochs/fences and bounded database-only outbox CAS. Release build, no pending EF changes, 430 deterministic and 80 PostgreSQL cases (19 new) pass with owned cleanup. No runtime/provider/shared activation follows. Next recommended request: isolated generated v2 security-purpose lifecycle authentication/context/transition/known-operation API with transaction-bound private session/attestation integration against owned PostgreSQL; keep candidate/BFF acquisition, audited source invalidation, provider/session workers and shared activation separate. Phase 1 and every full LBI/VRI row remain open.

Latest owner-authorized slice: [ADR 0041](architecture/decisions/0041-pure-v2-lifecycle-attestation-reconciliation.md) delivers pure offline v2 lifecycle target facts, session/source/authority and independent-review pins, proof-checked consumption/transaction ports, exact replay classification and bounded denial/reconciliation proposals. Release build and 430 deterministic .NET cases (71 new) pass; runtime/storage/provider activation is unchanged. Next recommended request: unregistered disposable PostgreSQL lifecycle receipt/review-pin, session/source/root/step/consumption and denial-outbox/containment persistence with locking, replay, concurrency, rollback, downgrade and privilege proof. Phase 1 and every full LBI/VRI row remain open.

Latest owner-authorized slice: [ADR 0040](architecture/decisions/0040-isolated-v2-lifecycle-broker-reconciliation-design.md) delivers documentation-only lifecycle/candidate-MFA broker and denial-reconciliation integration contracts, 24 planned LBI acceptance cases and staged delivery/operator gates. Purpose-specific target facts, transactional session/proof consumption, atomic outbox and shared-subject/generation recovery fences remain future implementation. No runtime/schema/provider/client/role activation or new runtime pass is claimed. Next recommended request: pure offline v2 lifecycle target-attestation/session/consumption-binding and denial/reconciliation state contracts with deterministic synthetic tests. Phase 1, all LBI runtime proofs and all full VRI cases remain open.

Latest owner-authorized slice: [ADR 0039](architecture/decisions/0039-isolated-v2-decision-bff-intents.md) delivers default-off decision BFF intents with explicit known-completion selection, immutable preview/confirmation and original-operation receipt/conflict/uncertainty recovery. Review check/build/audit, 37 Review/108 total Node, 359 deterministic .NET and 23 v2 PostgreSQL cases pass; genuine decision, completion-only and read-only gates are recorded in implementation status. Backend/schema/shared configuration and actual activation remain unchanged. Next recommended request: reviewed isolated v2 reviewer-lifecycle/candidate-MFA broker and authority-denial reconciliation integration design and acceptance contracts. Phase 1 and real policy/human/operator gates remain open; earlier entries retain delivery-time scope.

Latest owner-authorized slice: [ADR 0038](architecture/decisions/0038-isolated-v2-decisions-and-cutover-fences.md) delivers default-off isolated v2 decisions bound to effective independent completion, exact replay, additive narrow persistence and reviewed legacy cutover/fence contracts. 359 deterministic .NET, 61 PostgreSQL and 92 Node cases pass; eight genuine decision network phases and the independent 13 completion BFF/seven network phases pass. Shared activation, real policy/evidence/humans and Phase 1 remain open. Next recommended slice: isolated v2 decision BFF intents with deliberate known-completion selection, preview/confirmation and original-operation conflict/uncertainty recovery against the genuine owned stack. Earlier entries retain delivery-time scope.

Latest owner-authorized slice: [ADR 0037](architecture/decisions/0037-isolated-v2-completion-intents.md) adds default-off isolated completion submission and encrypted deliberate BFF intents with synthetic criteria, immutable bindings, confirmation and receipt/replay/conflict/uncertainty recovery. Generated genuine completion validation passes 13 BFF/seven network phases; 350 deterministic .NET, 47 PostgreSQL and 91 Node cases pass. Shared activation, real policy/evidence/humans and Phase 1 remain open. Next recommended request: isolated v2 completion-bound decision integration, including exact replay and reviewed legacy cutover/fence contracts and tests. Earlier entries retain delivery-time scope.

Approved 2026-12-07; scope advanced 2026-12-08. Backend account/store APIs and seller web foundation are complete. The owner authorized explicit web account/seller onboarding, store creation and configuration forms with CSRF/validation/revision conflict handling. Later slices and phases require their own authorization.

## 24. Authoritative implementation roadmap

### Phase 0 — Project foundation

Status: development foundation completed on 2026-12-07. Local validation and hosted Linux CI passed, including 17 deterministic and 8 live security/operations tests at close-out. See [implementation status](IMPLEMENTATION_STATUS.md) for subsequent slice evidence and limitations. Production/browser/MFA release gates remain tracked.

- Repository inspection.
- Consolidated project agreement.
- Architecture documentation.
- Development agents.
- Buildable .NET foundation.
- Initial bounded contexts.
- Keycloak configuration.
- PostgreSQL configuration.
- Docker Compose development infrastructure.
- API gateway foundation.
- Health checks.
- OpenAPI.
- AI provider contracts and mocks.
- Tenant isolation foundation.
- CI pipeline.
- Automated tests.

### Phase 1 — Shared accounts and seller stores

The [Seller development foundation](PHASE_1_ACCEPTANCE.md) closed on 2026-12-21. Identity, Admin and device/release gates remain separate.

Latest v2 read BFF: [ADR 0036](architecture/decisions/0036-isolated-v2-review-bff.md) adds a separate default-disabled Review app with independent encrypted sessions, genuine MFA/logout and exact three-GET known-reference UI. All nine BFF/seven network phases, Review build/check/audit, 80 Node/349 deterministic .NET/46 PostgreSQL cases pass. No business/API writes or real activation. Next recommended slice: isolated v2 completion API and deliberate encrypted BFF intents with generated criteria, exact bindings, confirmation and receipt/conflict/uncertainty recovery. Real policy/evidence/human lifecycle, shared activation/publication and Phase 1 remain open; prior entries retain delivery-time scope.

Latest genuine v2 read validation: [ADR 0035](architecture/decisions/0035-genuine-v2-review-read-network.md) delivers seven passing real Keycloak/password/TOTP/PKCE/TLS/Kestrel/YARP/SELECT-only PostgreSQL phases, purpose/privacy/no-write/owned cleanup and a focused pre-forward v2 raw-path fix. Build/349 deterministic/46 PostgreSQL/70 Node and nine legacy genuine MFA + read API checks pass. Next recommended slice: isolated v2 business-review BFF/read-only UI with independent server-held sessions and exact GET allowlist, validated against this owned stack. No writes/security/real policy/shared activation or publication follows; Phase 1 remains open. Earlier entries retain delivery-time scope.

Latest v2 read slice: [ADR 0034](architecture/decisions/0034-isolated-v2-business-review-reads.md) adds a separate default-off generated business-purpose JWT host, scoped review/known-completion contexts and original-actor receipts with SELECT-only projections. Build/349 deterministic cases, eight new API/PostgreSQL and all 38 prior database regressions pass. Generated RSA/TestServer evidence is separate from genuine provider/browser/network proof. Next recommended slice: generated real Keycloak/MFA + scoped TLS/Kestrel/YARP/PostgreSQL v2 read validation. No write/security/BFF/shared activation follows; Phase 1 and real policy/operator/release gates stay open. Earlier entries retain delivery-time scope.

Latest v2 persistence: [ADR 0033](architecture/decisions/0033-disposable-v2-reference-receipt-persistence.md) adds immutable owner-generated public-reference/completion-receipt storage and unregistered locked v2 completion/canonical-binding persistence. Ten new PostgreSQL cases, 12 existing review and 16 legacy regressions pass; build/321 deterministic cases/model consistency pass. No runtime/shared migration/provider/client or real authority activation. Next recommended slice: isolated v2 business-review authentication and read-only scoped review/completion-context/known-operation receipt API with generated identities and SELECT-only projections. V2 decisions/lifecycle proof/outbox/fences and all real operator/release gates remain separate. Phase 1 remains open; prior entries retain historical boundaries.

Latest pure implementation: [ADR 0032](architecture/decisions/0032-pure-v2-wire-authority-contracts.md) delivers bounded closed v2 wire/revision/reference validators, immutable canonical bindings, exact purpose-specific role mapping and typed authority/attestation/supplier ports. Release build and 321 deterministic cases pass, including 88 new synthetic cases. No port implementation, runtime registration, schema/provider/client or real authority change. Next recommended slice: minimal unregistered disposable v2 public-reference/kind-specific-receipt and canonical-binding persistence with privilege/replay/concurrency/rollback tests. All full VRI/runtime/operator gates remain open; prior entries retain delivery-time boundaries. Phase 1 remains open.

Latest API/authority design: [ADR 0031](architecture/decisions/0031-versioned-review-lifecycle-api-authority-design.md) specifies closed v2 review/completion/decision/lifecycle contracts, distinct signed business/security/candidate purposes, trusted proof/supplier ports, completion-bound decision/legacy fences and denial outbox/worker requirements. All VRI cases are planned; no runtime/provider/schema change. Next recommended implementation: pure v2 wire/revision/reference/canonical-role mapping and typed authority-port contracts with deterministic synthetic tests, then separately gated persistence/runtime integrations. Real policy/evidence/enrollment/activation/publication remain separate; Phase 1 stays open.

Latest persistence slice: [ADR 0030](architecture/decisions/0030-disposable-review-lifecycle-persistence.md) adds unregistered disposable policy/input/completion/lifecycle storage, atomic audit and global operation reservations, current locked evaluation and four narrow roles. SQL-only locking metadata preserves unmigrated legacy EF queries. Next recommended slice: reviewed versioned review/completion/lifecycle API, signed-capability/input-supplier authority and reconciliation contract design before runtime registration. Actual policy/evidence/enrollment, shared migration/client activation, operational recovery and publication remain separate; Phase 1 remains open.

Latest offline implementation: [ADR 0029](architecture/decisions/0029-offline-review-eligibility-lifecycle.md) adds immutable policy/input/completion contracts and pure eligibility/lifecycle proposals with deterministic synthetic tests. No runtime or real policy/authority is activated. Next recommended slice: separately requested unregistered disposable PostgreSQL policy/input/completion/lifecycle/audit persistence, reserved operation binding, coordinated invalidation/locks and narrow role/concurrency tests. Shared migrations, runtime registration, evidence collection, actual reviewers and publication remain separate. Prior entries retain historical delivery boundaries; Phase 1 remains open.

Latest design slice: [ADR 0028](architecture/decisions/0028-review-policy-completion-reviewer-lifecycle.md) specifies immutable policy/input/completion bindings, separate reviewer/security authority, enrollment/recovery/revocation and planned RC acceptance/operator gates. Actual criteria/evidence/human separation/lifetimes remain unapproved; no runtime changes or real activation. Next recommended implementation: offline eligibility/lifecycle contracts and deterministic synthetic tests only, followed by separately requested disposable persistence and isolated runtime validation. Phase 1 remains open; prior entries retain their delivery-time boundaries.

Latest validation slice: [ADR 0027](architecture/decisions/0027-real-admin-command-browser.md) adds the complete generated Keycloak/MFA/command-role → production Next/TLS/YARP/Kestrel → three-role PostgreSQL browser gate, with exact audit/business effects, concurrent revisions, explicit uncertainty recovery and revocation. Prior bullets describe their delivery-time boundaries; combined fixture validation no longer remains the next task. Next recommended slice: design real review criteria/evidence/current-revision completion and independent reviewer lifecycle/operator controls for owner review. No real activation follows from fixture results.

The [Seller development foundation](PHASE_1_ACCEPTANCE.md) closed on 2026-12-21. Identity, Admin and device/release gates remain separate.

- Shared authentication.
- User profile provisioning.
- Seller onboarding.
- Tenant creation.
- Store creation.
- Store membership and authorization.
- Seller mobile application foundation.
- Seller mobile native validation/activation gate: foundation code and automated build/unit coverage are separate from successful Android/iOS system-browser, secure-storage and signed device validation. Keep real mobile disabled while callback/logout evidence is incomplete; see ADR 0010 and implementation status.
- Verified 2026-12-11: hosted Android and iOS system-browser PKCE/private discovery/secure restoration/provider logout, Android/iOS vault runtime checks and unsigned iOS compilation pass. The iOS test also terminates/relaunches the production app, displays store 21 after pagination and relaunches signed out. Next gate: reviewed exact development activation; physical devices and signed releases remain separate.
- The dedicated iOS XCTest/HTTPS/Keycloak gate passed on `64dfdd2` and again with the accessibility follow-up on `a0e41f1`; see ADR 0011 and implementation status for observed evidence and prior failures. Its API is synthetic, with backend isolation covered separately.
- Reviewed local development activation completed 2026-12-11 with one shared HTTPS issuer/API, exact mobile callback/logout and unchanged web secrets/business counts. Templates and unrelated apps/admin remain disabled; see ADR 0012.
- Explicit mobile account/seller onboarding implemented 2026-12-11: separate user submissions, server-derived identity/ownership, pending verification, conflict readback and session-safe drafts; see ADR 0013.
- Explicit mobile private store creation implemented 2026-12-13 under the current owned tenant, with name/slug validation, conflict/uncertain-result review and private discovery refresh. Stores stay unpublished; see ADR 0014.
- Mobile private store settings implemented 2026-12-14 with supported-code/text validation, expected-revision replacement and explicit keep/discard conflict choices. Policies stay in the authorized editor; see ADR 0015.
- Native Android complete setup validated 2026-12-14 on the owned API 35 emulator against real isolated Keycloak/PostgreSQL: explicit account/business/store/settings UI, foreign isolation, revision conflict recovery, native vault restoration and provider/local logout; exact server effects verified. The read-only native gate passes independently. See ADR 0016. Native iOS complete setup also passed on 2026-12-14 against real isolated Keycloak/PostgreSQL/API/YARP, with framework completion, strict protocol counters and SQL effects verified on `081005e`. Its synthetic read-only browser gate remains separate. Next recommended slice: review isolated verification administration and privileged MFA requirements for owner authorization. Physical-device and release work remain open.
- Basic seller dashboard.

- Verification administration design documented 2026-12-14: separate admin identity/MFA, current grants, explicit self-conflict declarations, named state transitions and atomic revision/audit/idempotence requirements. See [ADR 0017](architecture/decisions/0017-isolated-seller-verification-administration.md), [design contract](security/seller-verification-administration.md) and [planned acceptance matrix](testing/seller-verification-administration.md). This is design delivery, not runtime MFA or verification readiness; admin remains disabled. Next implementation slice: pure decision/state/revision/reason contracts and deterministic policy tests, with no routes, migrations or activation.

- Offline verification policy implemented 2026-12-15 under [ADR 0018](architecture/decisions/0018-pure-verification-decision-policy.md): five named edges, exact trusted administrator facts, current permissions/conflict denial, revision bounds and explicit default-deny reason catalog. All 104 deterministic backend tests pass, including 35 new policy cases. No actual status changes, persistence or admin activation. Next implementation: separately authorized disposable PostgreSQL verification revision/operation/audit persistence and current-grant locking; real MFA and API/BFF remain later gates.

- Disposable verification persistence implemented 2026-12-15 under [ADR 0019](architecture/decisions/0019-disposable-verification-persistence.md): additive revisions/cases/grants/conflicts/ledger, unregistered locked transaction adapter, bound replay and separate runtime privileges. All 104 deterministic and 7 isolated PostgreSQL tests pass; no shared migration or admin activation. Next: disposable real-provider browser MFA/assurance/freshness and downgrade validation. API/BFF, managed enrollment and real activation remain later gates.

- Disposable administrator browser MFA validated 2026-12-16 under [ADR 0020](architecture/decisions/0020-disposable-administrator-browser-mfa.md): digest-pinned Keycloak/HTTPS/Chromium, generated realms/users, required full password/OTP, minimum ACR, signed access/ID claims and downgrade/replay/expiry denial. Nine live scenarios and all 31 Node tests pass. Shared admin and business data remain unchanged. Next: isolated .NET administrator authentication and read-only verification API with current grants/conflicts; commands/BFF/real activation remain later gates.

- Isolated .NET Admin authentication/read API implemented 2026-12-16 under [ADR 0021](architecture/decisions/0021-isolated-admin-verification-reads.md): exact separate signed-MFA/client-role scheme, current database read/conflict coverage, bounded minimal queue/detail GETs, opaque cursors and SELECT-only PostgreSQL role. Final checks pass 122 deterministic .NET, 8 PostgreSQL, 31 Node and 9 real MFA scenarios plus real-token .NET API assertions. Disabled outside VerificationTesting; no shared activation or decision routes. Next: isolated read-only Admin BFF/session/UI and gateway integration.

- Isolated Admin BFF/read-only UI implemented 2026-12-16 under [ADR 0022](architecture/decisions/0022-isolated-admin-bff-review-ui.md): separate Next.js app, server-only tokens/encrypted sessions, deliberate MFA/session CSRF and bounded queue/detail reads. Both web builds, 40 Node, 122 .NET, 8 PostgreSQL, the preserved 9-case MFA/API gate and 9 new browser phases through actual Kestrel/YARP pass. Shared Admin remains disabled. Next: disposable PostgreSQL-backed full read-stack and operational failure/privacy validation; commands/real activation remain separate.

- Disposable PostgreSQL Admin full-stack/operations implemented 2026-12-16 under [ADR 0023](architecture/decisions/0023-postgres-admin-full-stack-operations.md): generated SELECT-only request role, exact business-row snapshots, controlled database/privilege/identity/session-key failures, real provider signing rollover and owner-checked lifecycle cleanup. The BFF clears unreadable-session cookies before server-component redirects. See implementation status for executed counts and explicit Windows/production limits. Next: separately requested design of isolated decision commands/BFF and operator acceptance criteria; real reviewers, commands, activation and publication remain closed.

- Admin decision-command/BFF design delivered 2026-12-16 under [ADR 0024](architecture/decisions/0024-admin-decision-workflow-design.md): closed context/command/receipt DTOs, exact revisions, locked authorization/replay, separate reader/receipt/writer roles, encrypted intent CAS and deliberate uncertainty recovery. All 18 AD cases are planned, not executed. Next recommended request: isolated command API/context/receipt lookup with generated PostgreSQL/synthetic reasons and typed outcomes; BFF intent/forms and browser commands follow separately. No real criteria, reviewers, commands or publication are activated.

- Isolated Admin command/context/receipt APIs implemented 2026-12-16 under [ADR 0025](architecture/decisions/0025-isolated-admin-command-api.md): default-off generated profiles, three validated runtime roles, strict lossless contracts, current authorization, atomic typed results and original-actor receipt lookup. Tests use synthetic signatures/TestServer plus real disposable PostgreSQL; see status for final counts. BFF remains read-only. Next: isolated BFF intent/prepare/confirm and explicit uncertain-result recovery, then real command browser/network/provider validation. Real criteria/reviewers/activation and publication remain separate.

- Isolated Admin BFF decisions implemented 2026-12-16 under [ADR 0026](architecture/decisions/0026-isolated-admin-bff-decisions.md): deliberate preparation/confirmation, encrypted persistent intents/CAS, target/session cleanup and explicit receipt/uncertain-result recovery. Default read-only behavior remains. Controlled Next/Chromium and independent API/SQL evidence are separate; next execute real Keycloak command roles/MFA through BFF/YARP/Kestrel/PostgreSQL with exact effects and recovery. Real criteria/review completion/reviewers, production activation and publication remain closed.

### Phase 2 — Smart Product Studio

See the [ten-area gap review](PHASE_2_ACCEPTANCE.md#roadmap-reconciliation) and [Slices 17–23](PHASE_2_ACCEPTANCE.md#fixed-finish-sequence) for accepted scope, deferred work and exit tests. [Private Studio](modules/product-studio.md) retains explicit saves, confirmed-fact protection and disabled publication and paid AI.

- Camera capture.
- Gallery import.
- Product drafts.
- OCR.
- Barcode scanning.
- AI product recognition.
- Structured product information.
- Verification and editing.
- Persistent Studio Gallery.
- Offline and quick capture workflows.

### Phase 3 — Professional photo studio

Slices 1–6 deliver private source selection, crop presets, resize, rotation, PNG/JPEG/WebP formatting, edge-based segmentation with transparent or solid backgrounds, local enhancement, immutable history, authorized retrieval, comparison, explicit version approval and private restoration. Slice 7 verified the workflow on Android emulator Chrome. Slice 8 adds guided framing and product protection. Slice 9 adds listing sizes, compression controls and private thumbnails. Slice 10 integrates previews, version history and photo status filters into the Gallery. Slice 11 completed [exit validation and owner closeout](PHASE_3_ACCEPTANCE.md).

- Background removal.
- Product segmentation.
- Product-preserving enhancement.
- Image formatting.
- Media storage.
- Image versioning.
- Photo review and approval.

### Phase 4 — Product sourcing, pricing and catalog

- Source shop information (Slice 1 implemented for private Seller web).
- Purchase costs (Slice 2 implemented for private Seller web).
- Private receipts and supporting evidence (Slice 3 implemented for private Seller web).
- Ready-stock, pre-order and personal shopper configuration (Slice 4 implemented for private Seller web).
- Variants and verified counts (Slices 5–6).
- Private pricing and manual currency conversion (Slices 7–8).
- Private product snapshots, catalog and batch actions (Slices 9–10).
- Store-specific listing review and approval (Slice 11). Public publication remains disabled under the approved Slice 12 boundary.

### Phase 5 — Marketplace export

- Manual export packages.
- Marketplace category and attribute mappings.
- TikTok Shop export.
- Shopee export.
- Lazada export.
- Channel-specific image formatting.
- Listing validation.

### Phase 6 — Public storefront and customer orders

The following roadmap targets were rehearsed privately under the [approved closeout](PHASE_6_ACCEPTANCE.md). Public access and real customer ordering remain deferred.

- Public customer website.
- Shareable storefront URLs.
- Product browsing.
- Product details.
- Single-store shopping cart.
- Order requests.
- Seller confirmation.
- Ready-stock and pre-order workflows.

### Phase 7 — Dedicated customer mobile application

[Private Customer app](modules/customer-mobile.md) delivered and [validated on Android](PHASE_7_ACCEPTANCE.md) using synthetic data and temporary services. Shared activation, iOS acceptance, commercial operations and release remain separate.

- Flutter customer application.
- Shared account authentication.
- Store discovery.
- Product search.
- Shopping cart.
- Orders.
- Notifications.
- Customer account management.

### Phase 8 — Commercial integrations

Subject to explicit approval:

- Marketplace API integrations.
- Payment provider integration.
- Seller settlement architecture.
- Inventory synchronization.
- Subscription billing.
- AI credit management.

### Phase 9 — Commercial release

- Physical iPhone testing.
- Android testing.
- TestFlight.
- App Store preparation.
- Google Play preparation.
- Production deployment.
- Security validation.
- Performance validation.
- Seller beta onboarding.
- Customer feedback.
- Commercial launch.

### Phase 10 and later — Future expansion

- Standalone Merchora Studio. [Private local-first development closed](PHASE_10_ACCEPTANCE.md).
- Advanced commerce. [Phase 11 isolated development closed](PHASE_11_ACCEPTANCE.md).
- Multi-store checkout. [Phase 12 isolated development closed](PHASE_12_ACCEPTANCE.md).
- Advanced analytics. [Phase 13 isolated development closed](PHASE_13_ACCEPTANCE.md).
- 360-degree photography. [Phase 14 isolated development closed](PHASE_14_ACCEPTANCE.md).
- True 3D reconstruction. [Phase 15 isolated visual hull closed](PHASE_15_ACCEPTANCE.md).
- AR. [Phase 16 private marker AR closed](PHASE_16_ACCEPTANCE.md).
- Virtual try-on. [Phase 17 private accessory try-on closed](PHASE_17_ACCEPTANCE.md).

The seller Product Studio and marketplace export workflow may be released independently before the full customer marketplace is completed.

Begin physical-device testing as early as possible.

2026-12-14: a separate macOS CI gate now targets complete Seller setup with real isolated Keycloak/PostgreSQL/API/YARP and database postconditions. The synthetic read-only iOS browser gate remains separate. Hosted complete setup passed on `081005e`; physical devices, verification administration and release remain open. See implementation status and ADR 0016.
