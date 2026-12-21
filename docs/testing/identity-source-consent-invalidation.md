# Planned source/consent admission and all-path invalidation acceptance

## S6 external consumer acceptance

Run the [S6 procedures](../deployment/admin-s6-operations.md). The [live coordinator](../../apps/seller-web/tests/source-consumers.mjs) covers the dedicated generated session subset of SAI-20–23 and SAI-26–28. Require a committed withdrawal with one instance offline, denial against a stale local index, one exact materialized member, signed instance receipts and no change to the independent operator. A dropped reply must survive coordinator and consumer restart without a second send. A mismatched generation, late insert or forged credential must fail. Both session indexes must retain the fence after restarting.

The [negative cases](../../apps/seller-web/tests/source-delivery.test.mjs) independently exercise roster, scope, ticket, stale lease, missing evidence, wrong key, old backup, uncertain provider, bounded probe and audit failures. A synthetic postcondition cannot supply live evidence. A generated pass does not close shared SAI/LBI/VRI or operator approval rows.

## Admin S5 browser acceptance

Run the [owned consent gate](../deployment/admin-s5-consent.md) and require nine phases plus confirmed cleanup. The [browser scenario](../../apps/seller-web/tests/source-consent-browser.mjs) supplements SAI-06/07/10 with generated identity and consent evidence. Test refusal before confirmation, decline, incorrect binding, another role, absent checkbox, injected field, cross-origin request and stale form. Require one committed admission despite response loss and one confirmed withdrawal despite audit rollback. Check exact operation replay, refusal of old recovery forms, blocked current use, no extra audit or business changes, an off marker and private artifact removal. Broader human and external acceptance stays open.

## Admin S4-C release candidate

Use a clean or fully staged checkout on Windows or Linux with restored .NET packages and the [provider prerequisites](../deployment/staged-source-cutover.md). Run `node scripts/test-admin-s4-closeout.mjs` from the repository root. The runner builds the solution in Release, runs deterministic tests, verifies the provider contracts, runs the genuine provider with cutover and executes all 21 source PostgreSQL CI modes one driver at a time. Every driver needs its expected case count, no skips and positive cleanup. Failed runs leave any previous report unchanged.

The runner writes [admin-s4-coverage.json](admin-s4-coverage.json) only after 162 distinct variant keys, 47 path/action pairs, 15 paths and the 59/103 split pass. Each row follows the report's column list. The shared fixture ID, build, inventory version and owner apply to every row. The scenario's test ID includes the fence producer for each excluded entry. Evidence digests cover the in-process observation including its stamp. Per-mode digests cover sorted test names. The genuine Keycloak fixture has separate ownership and cleanup. Its results do not supply combined-fixture observations.

`inputSha256` covers the NUL-delimited Git index entries for all tracked inputs except documentation and AGENTS.md, avoiding a self-reference to the report. To check it from the tested checkout, run

```sh
node -e "const b=require('node:child_process').execFileSync('git',['ls-files','-s','-z','--','.',':(exclude)docs',':(exclude)AGENTS.md']);console.log(require('node:crypto').createHash('sha256').update(b).digest('hex'))"
```

Check for unstaged or untracked inputs too. The assembly SHA-256 and module version bind the run to its compiled tests. The informational version may name the base commit when testing staged changes. Use the input digest for revision comparison. Any input or inventory change requires fresh evidence. An enabled marker, unexpected process, missing companion, reopened role, partial retirement, failed cleanup or absent case prevents closeout. No report grants activation.

## Admin S4-B authenticated withdrawal

Run `node scripts/test-review-persistence.mjs --source-withdrawal-sweep` with Docker. Require seven passes, zero skips and removal of the owned PostgreSQL fixture. The combined scenario matches the independent S4-A guarded inventory for DEP-01 through DEP-07 and DEP-12. Each observation shares the fixture ID, assembly revision, compiled module version ID and successful scenario. Missing and foreign evidence fail. The full verifier still requires all fenced observations.

- SwbCombined exercises eight admissions and three authenticated withdrawals. Expect 11 source operations, audits and receipts, three blocked manifests and three withdrawn guards. Review history retains ten operations and audits, one completion receipt, four lifecycle receipts and five decision receipts. Check unrelated business state and the retired role roster. Withdrawing the completer between read snapshots must suppress buffered results.
- SwbCompleterWithdrawnBeforeApproval checks a still-authorized decision maker against a withdrawn completer. SwbUnfinishedChallenges stops at each proof stage, withdraws the source generation and compares private state before deny-only cleanup.
- SwbWithdrawalFirst and SwbCompletionFirst observe both PostgreSQL queues. SwbExpiryDuringWait advances fixture time after observing the wait. SwbMissingGuard uses a disposable row visibility policy to hide one consent guard from non-owner roles. All withdrawals go through the service.

Use generated signed requests and scoped certificates only. Genuine provider validation and the full revision-bound report remain S4-C work.

## Admin S4-A executable inventory

Run `dotnet test tests/Merchora.Tests/Merchora.Tests.csproj -c Release --filter FullyQualifiedName~OfflineS4InventoryTests` and `node scripts/test-review-persistence.mjs --source-inventory` with Docker. Require ten deterministic cases and three disposable PostgreSQL cases. Missing, unknown, duplicated, stale, blocked, misclassified and unobserved variants, changed role or instance rosters, wrong producers, foreign runs and an enabled marker must fail verification. The database gate compares actual role names, login and schema access before and after retirement and validates retained grants. It leaves all 15 ledger paths unobserved.

The [2026-12-21 S4 review and fixed plan](../deployment/admin-s4-closeout.md) tracks all 15 paths and 47 action requirements against the inventory below. Its classifications describe disposable evidence only. Keep broader SAI/LBI/VRI rows open until independently satisfied.

## Consolidated disposable reviewer lifecycle

Run `node scripts/test-review-persistence.mjs --source-lifecycle-flow`. Require five passes and owned cleanup. Use one identity-bound enrollment per case and only guarded operations for ValidateMfa, Review and Activate. Rotate operator and candidate sessions, discard command responses and recover original receipts under fresh same-actor sessions. Deny self-review and cross-actor recovery. Withdraw candidate or proposer before review and candidate or independent reviewer before activation. Verify prior history survives, protected reads close and the prepared step remains unconsumed.

## Transactional proof-step consumption

Run `node scripts/test-review-persistence.mjs --source-step-consumption`. Exercise exact concurrent replay for all three actions, eight withdrawal orderings, reference and session isolation, denied missing, cancelled and expired proofs, revocation, least privilege and rollback at operation, audit, receipt and deferred consumption writes. Hold the consumption insert across expiry and verify no partial effects. Confirm owned cleanup and disabled managed scope.

## Stored candidate proof-step eligibility

Run `node scripts/test-review-persistence.mjs --source-step-reads`. Require 17 passes and owned cleanup. Cover repeated reads of three actions, missing and substituted evidence, a foreign envelope, privilege drift, four participant withdrawals, both session revocations, cancellation, isolated step expiry, root and step withdrawal and a fixture consumption marker. Verify no proof derivation or lifecycle changes from the reader.

## Candidate proof-step derivation

Run `node scripts/test-review-persistence.mjs --source-candidate-steps`. Require 17 passes and owned cleanup. Exercise both withdrawal orders for four participant roles, concurrent derivation, exact decrypted operation and reference binding, substitution and cancellation, absent or expired roots, root withdrawal, both session revocations, privilege drift and rollback at insert and commit. Assert unchanged root, session and lifecycle counts and disabled managed scope.

## Source-bound candidate MFA root consumption

Run `node scripts/test-review-persistence.mjs --source-candidate-roots`. Require 15 passes and owned cleanup. Observe both lock orders for the operator, candidate, separate proposer and independent reviewer. Verify concurrent single consumption, ciphertext isolation and exact bindings, suppression between callback snapshots, missing consent-chain completion, expiry, cancellation, invalid facts, privilege denial and retry after both immediate and deferred insert failures. Check unchanged session, step and lifecycle counts and disabled managed scope.

## Claimed callback eligibility

Run `node scripts/test-review-persistence.mjs --source-claimed-callback`. Require all 14 cases and owned cleanup. Exercise repeated reads across ValidateMfa, Review and Activate, missing and premature evidence, wrong purpose/profile, cross-operation and session substitutions, privilege drift, four dependency withdrawals, both session revocations, cancellation and exact callback expiry. Use generated facts only. No provider exchange or proof creation.

## Operation-specific consent and one-shot claim

[ADR 0063](../architecture/decisions/0063-candidate-operation-consent.md) adds `--source-challenge-consent`. Require both withdrawal orders for each applicable participant at both writes. Verify one concurrent claim winner, exact consent retry, cancellation, expiry during insert, forced rollback, immutable history, migration round trip and separated privileges. Provider and proof gates remain open.

## Candidate challenge reservation and cancellation

[ADR 0062](../architecture/decisions/0062-source-challenge-reservations.md) adds `--source-challenge-reservations`. Require 26 passing cases. Observe both withdrawal orders for every reservation participant and for candidate cancellation. Verify original-operation replay and irreversible cancellation. Force insertion and cancellation failures with and without a queued withdrawal, then check the exact retry outcome. The challenge reader now sees reservation rows to enforce cancellation. Broker callback and proof paths remain fenced.

## Read-only candidate challenge eligibility

[ADR 0061](../architecture/decisions/0061-source-bound-candidate-challenge.md) adds the 18-case `--source-candidate-challenge` gate. Verify both issued sessions inside the same fresh snapshot, reject substitution and stale or used commands, observe participant withdrawals and session revocation, and compare unchanged private history. This covers only the read-only part of DEP-06.

## Candidate sessions

[ADR 0060](../architecture/decisions/0060-source-bound-candidate-sessions.md) adds the 21-case `--source-candidate-sessions` gate. Observe both withdrawal orderings for issuance, validation and denial. Verify sibling and purpose isolation, rollback, expiry, concurrent revocation, admission limits and the absence of new proof or secret rows. Provider authentication and broker dispatch remain separate.

## Issued-session lifecycle reads

[ADR 0059](../architecture/decisions/0059-issued-security-session-lifecycle-reads.md) supersedes the original 14-case lifecycle projection gate below. The same `--source-lifecycle-reads` mode now requires 22 cases with issued sessions. Reject legacy hashes and stored digests, prove revocation before release on all three projections, preserve sibling sessions and verify exact history and private-field isolation.

## Disposable security session issuance

[ADR 0058](../architecture/decisions/0058-source-bound-security-session-issuance.md) adds the 14-case `--source-session-issuance` gate. Require observed queues for both withdrawal orders, no handle on rollback, expiry during insert, bounded concurrent issuance, local validation and revocation, unchanged secret counts and retired nonparticipating credentials. This covers generated private sessions only.

## Disposable security sessions

[ADR 0057](../architecture/decisions/0057-source-bound-security-sessions.md) adds the 16-case `--source-sessions` gate. Observe both PostgreSQL queue orders for validation and revocation against withdrawal. Require sibling isolation, no secret reads, exact epoch movement and unchanged business history. Session issuance and browser behavior remain separate.

## Disposable lifecycle projections

[ADR 0056](../architecture/decisions/0056-source-bound-lifecycle-reads.md) adds the 14-case `--source-lifecycle-reads` gate. Require positive context, confirmation and original receipt controls, deny unrelated provenance and foreign operations, and discard buffered data on withdrawal, session loss or expiry. Verify unchanged history, retired logins, SELECT-only privileges and owned cleanup. This gate supplies no evidence for mutation, broker, worker, BFF or live provider integration.

ADR 0055 progression: [25 source-bound decision cases](../deployment/source-bound-decisions.md) exercise independent actor/completer withdrawal before writes/replay/receipts and both observed SQL queue orderings, all five transition edges, immutable encrypted original pins, rollback, raw obligations and privilege/migration fences. DEP-03 has an unregistered guarded SQL adapter only; API/BFF hosts remain absent, scopes off, and other nonparticipating paths fenced. No full SAI/LBI/VRI or deployment DEP row closes.

ADR 0054 progression: [20 source-bound completion PostgreSQL cases](../deployment/source-bound-completions.md) exercise actual queued withdrawal-first/completion-first waits, encrypted original pin linkage, exact replay/receipt current-source denial, raw commit obligations, rollback, migration and privileges. DEP-02 has an unregistered guarded SQL adapter; its public host/BFF stays absent and every other nonparticipating path stays fenced. No scope is enabled and no full SAI/LBI/VRI/deployment DEP row closes.

ADR 0053 progression: [disposable staged cutover](../deployment/staged-source-cutover.md) adds an off-only ledger and unregistered source-bound business-read probe, then retires/drains generated old review/private/legacy/source-reader profiles and leaves nonparticipating hosts/workers absent. Its DEP-01–15 dispositions apply only to the owned source-only stack. They are not full active BFF/session/worker/provider recovery or real deployment acceptance. All full SAI/LBI/VRI cases remain open; no scope is enabled. See the [staged disposition matrix](../architecture/decisions/0053-staged-source-cutover.md#dep-dispositions-in-the-owned-source-only-stack) for the exact guard/fence boundary.

ADR 0052 progression: [the genuine provider gate](../deployment/genuine-source-provider-acquisition.md) passes eight actual Keycloak human MFA/source-credential/TLS/Kestrel/PostgreSQL phases and owned cleanup. 615 deterministic .NET and eight Node provider-contract tests also pass. This proves only the isolated generated credential boundary; real identity/consent approval and every full SAI/LBI/VRI/DEP row remain open. Executed portions are appended below.

ADR 0051 progression: [the generated authenticated service gate](../deployment/authenticated-source-service.md) executes 20 new Kestrel mTLS/JWT/PostgreSQL cases; 592 deterministic tests pass. It covers only this isolated scoped service, with fixture-signed MFA claims and owner-provisioned grants. Genuine provider/browser credential acquisition, informed real consent and every full SAI/LBI/VRI/DEP row remain open. Executed portions are appended below.

ADR 0050 progression: the [generated source acquisition gate](../deployment/generated-source-acquisition.md) executes 20 new private mTLS/signature/PostgreSQL cases; 573 deterministic tests pass. It establishes only the requested S3 acquisition portion. Authenticated operator/withdrawal APIs, real informed consent and every full SAI/LBI/VRI/DEP row remain open. Detailed executed portions are appended below.

[ADR 0047](../architecture/decisions/0047-reviewed-source-consent-admission-withdrawal.md) and the [security contract](../security/identity-source-consent-admission.md) define this plan. **All full SAI cases remain Planned.** ADR 0048 adds only the pure portions recorded below. Existing ADR 0046 tests establish generated MFA/BFF/proof behavior, not independently sourced identity/consent or all-path withdrawal. No full LBI/VRI row closes here.

## Enumerated authorization paths

This inventory is a required future implementation checklist, not a claim that current code implements the guard. Every shipped participating path must either enforce the guard or be fenced/unregistered and have its old access drained/revoked. New surfaces require inventory review before enablement. Source guard failures must occur before ordinary receipt lookup or dispatch; current caller authorization cannot be inferred from a historical result.

| Path ID | Existing source / future acceptance obligation |
| --- | --- |
| DEP-01 | [Business reads](../../services/platform/Merchora.Infrastructure/PostgresReviewV2Reads.cs): review/current-completion contexts and known original receipts require current acting reader source/consent; completion eligibility also checks the completer and dependency set. |
| DEP-02 | [Completion adapter](../../services/platform/Merchora.Infrastructure/PostgresReviewV2Store.cs): new completion, exact replay and original receipt require current actor dependencies; post-wait validation cannot accept a stale source snapshot. |
| DEP-03 | [Decision adapter](../../services/platform/Merchora.Infrastructure/PostgresReviewV2Decisions.cs): all five decision edges, exact replay and readback; acting actor/completer/required independence dependencies remain current without changing historical decisions. |
| DEP-04 | [Lifecycle reads](../../services/platform/Merchora.Infrastructure/PostgresReviewV2LifecycleReads.cs): transition and confirmation contexts and original actor receipts; current operator source is mandatory. A separately current deny-only operator may still inspect a withdrawn target minimally under scoped coverage. |
| DEP-05 | [Lifecycle writer](../../services/platform/Merchora.Infrastructure/PostgresReviewV2Lifecycle.cs): new/recovery transitions, exact replay, target identity/MFA consumption and proposer/reviewer dependency checks. Withdrawal never forces a target to cooperate with an authorized denial. |
| DEP-06 | [Candidate broker](../../services/platform/Merchora.Infrastructure/PostgresReviewV2CandidateBroker.cs): challenge/start/callback/root issuance and derive/replace check operator, target identity and both consent layers. Candidate cancellation remains strictly deny-only and cannot mint/disclose facts after eligibility loss. |
| DEP-07 | [Security session/intent store](../../services/platform/Merchora.Infrastructure/PostgresReviewV2SecurityWeb.cs) and [private RPC](../../services/platform/Merchora.Api/ReviewV2SecurityWebRpc.cs): session-create/load/token release, intent create/get/CAS and late callback settlement; local revoke remains deny-only after expiry/loss. |
| DEP-08 | [Security BFF](../../apps/security-web/lib/workflow.ts): restore/render, known receipt, selection/preview/proof/confirm and uncertain recovery must not use cached authority or adopt old-session work. Browser cookie clearing alone is insufficient. |
| DEP-09 | [Business BFF](../../apps/review-web/lib/server.ts): private session restoration/render, context/receipt, completion/decision intents, recovery, late senders and all process instances. Existing SQLite private session/intents need an explicit guard/index integration or drain/rejection; no selective invalidation is presumed. |
| DEP-10 | [Legacy read API](../../services/platform/Merchora.Api/VerificationReadEndpoints.cs) / [read adapter](../../services/platform/Merchora.Infrastructure/VerificationReads.cs) and `apps/admin-web`: contexts/receipts/session restore cannot become a managed-source fallback. Integrate exact managed-source checks or fence and revoke legacy access. |
| DEP-11 | [Legacy commands](../../services/platform/Merchora.Infrastructure/PostgresVerificationDecisions.cs), [internal review/lifecycle paths](../../services/platform/Merchora.Infrastructure/PostgresReviewStore.cs) and old binaries: direct application calls and raw legacy SQL write paths must be fenced. Old DB reader/writer credentials and provider clients/sessions require actual cutover evidence, not a new gateway rule alone. |
| DEP-12 | Future identity/consent admission/resolver and source credential renewal: current source/policy epochs before admission, step issuance, admission replay/readback or re-admission; assertion/callback cannot activate authority or resurrect a tombstone. |
| DEP-13 | Future input supplier and other enrolled services: explicit service/source/use dependencies, current source/input ownership and no business privilege inferred from identity-source enrollment. Unimplemented paths remain off, never permissive stubs. |
| DEP-14 | [Denial outbox](../../services/platform/Merchora.Infrastructure/PostgresReviewV2Outbox.cs) and future provider/local-session consumers: parent event/generation/cohort and stale work fences before claim/send/settle; current deny-only service identity, durable counters and no expansion. Database CAS alone is not external invalidation proof. |
| DEP-15 | Future renewal/recovery/expiry processing and restore/cutover tooling: no alternate source/new generation, stale backup, omitted index or expired cache reopens withdrawn authority. Public/Seller sign-in, ownership and store permissions sharing a subject remain unchanged unless separately authorized. |

The inventory covers managed application authorization, direct domain/persistence entry points and fenced legacy access. It does not claim per-human row security for arbitrary queries made with a trusted service's database credential or owner credential. Those credentials remain protected host boundaries; retired service credentials must actually lose access. Any design that requires SQL-level per-human reads needs a separately proved mechanism, not a claim that the existing SELECT role supplies it.

## Acceptance matrix

Each case needs synthetic positive and negative fixtures, exact effect/no-effect assertions and its stated later evidence layer. For coverage rows, execute against **every applicable DEP path**, not one representative endpoint. Mocks cannot close database/provider/browser portions. IDs extend, rather than renumber, [LBI-01–24](isolated-v2-lifecycle-broker-reconciliation.md) and [VRI-01–20](versioned-review-lifecycle-api.md).

| Case | Required proof / expected result | Existing portions |
| --- | --- | --- |
| SAI-01 | Flags absent/unsafe/mixed profile, missing policy/budget or owner credentials: no admission/withdrawal runtime registration. Existing generated modes remain separate; no shared client/root is modified. | LBI-01; VRI-01/20 |
| SAI-02 | Independent external source enrollment, approved human mappings and exact kinds/issuers/scopes: valid source accepted; target/proposer/self-source/alternate-account self-approval, circular provenance and a second key without independent human evidence deny. | LBI-03/08; VRI-04/11 |
| SAI-03 | Actual private source transport and source signature/recipient/nonce/key binding. Wrong/unregistered/revoked key, unapproved metadata URL, service identity mismatch and all human/business/candidate/input tokens deny. Human clients never gain service grants. | LBI-02/08; VRI-02/03/11 |
| SAI-04 | Closed bounded source/consent/withdrawal schemas: duplicate/escaped keys, malformed UTF-8, unknown reason/use, raw evidence/URL, over-limit scopes/references, >2^53 and Int64 overflow, ambiguous dates/digests reject before effects. | LBI-08/23; VRI-05/20 |
| SAI-05 | Different source generation 17, reviewer generation 4, two issuers/scopes and same-human alternate accounts. Exact intended tuple works; swapped generations, email/display aliasing, ambiguous human namespaces or unsupported v2/companion formats deny without relabeling history. | LBI-03/09/12; VRI-04/11/12 |
| SAI-06 | Identity only, consent only, candidate MFA only and operator approval only each fail incomplete admission. Valid independent identity + scoped versioned candidate consent produce one eligible bundle, zero grants/Active transitions/business effects. | LBI-05/08; VRI-06/11/13 |
| SAI-07 | Consent is unchecked and bound to approved text/version/digest, mapped candidate, identity digest, scope/use/action ceiling and finite times. Copied/general/prechecked/stale consent, same cookie for another identity and automatic renewal deny. Existing per-operation consent remains required. | LBI-06/09/23; VRI-11/13/19 |
| SAI-08 | One-shot acquisition and exact source-event replay across processes/restart: identical verified event has one admission/audit; changed payload/version conflict, out-of-order events cannot replace newer state, callback/GET cannot dispatch. | LBI-06–08/11; VRI-06/12/19 |
| SAI-09 | Identity/MFA step derivation and consumption pin current source/admission/consent epochs plus exact operator/session/action/operation; wrong purpose, withdrawn bundle, copied reference and altered binding deny. Current proof replacement never rebases semantic operation fields. | LBI-09–13; VRI-11–14 |
| SAI-10 | Withdrawal of one consent, one identity admission and a whole source generation by their exact authorized principals. Wrong-source/foreign-human/body scope override denies; target cooperation is unnecessary for authorized denial. Challenge cancellation affects only its own proof. | LBI-08/15/17; VRI-04/11/17 |
| SAI-11 | Concurrent exact withdrawal gives one tombstone/epoch advance/reservation/audit/receipt/manifest. Same operation with changed target/reason/cutoff conflicts; identity-source events cannot collide with existing operation families or reinterpret old receipts. | LBI-11/12/16; VRI-09/10/17 |
| SAI-12 | Inject failure at tombstone, epoch, audit, receipt, manifest/fence and outbox writes: all effects roll back and no success. Kill/lose reply after real commit: current guard still denies; authorized original-operation recovery has no second withdrawal or new UUID. | LBI-11/13/16; VRI-09/17/19 |
| SAI-13 | **DEP-01–15 sweep:** retain valid JWTs/Active grants/cached source snapshots and call every applicable path after withdrawal commit. Current guard denies new authorization, replay, receipt disclosure and session/proof creation; no v1/legacy/direct adapter fallback. Mark unimplemented/disabled paths explicitly. | LBI-03/08/16/24; VRI-04/10–12/16/18–20 |
| SAI-14 | Actual shared/exclusive dependency locks: hold before guard, commit withdrawal, then release writer/proof/session/admission contenders. They deny with zero new effects. Reverse ordering permits only the operation that committed before withdrawal; record exact linearization, not wall-clock guesses. | LBI-10/11/16; VRI-09/12/17 |
| SAI-15 | Actual read barriers: a read held before final current check denies after withdrawal; a read authorized before the commit may finish. Stale RepeatableRead/cache cannot authorize a later read. SELECT-only privilege remains; buffering cannot leak discarded private results. | LBI-03/23; VRI-04/06/20 |
| SAI-16 | Withdraw completer, proposer or independent reviewer rather than acting caller. New Approve/Activate relying on that participant denies; independent unrelated authority still works. Historic completion/decision/consumption/receipt stays unchanged. | LBI-04/08; VRI-07/08/14 |
| SAI-17 | Expire identity/consent/source/policy during a real lock wait and without an expiry worker. All applicable current calls deny at the effective cutoff. Refreshing JWT/assertion/handle cannot extend original observation/auth time. Expiry audit retains the original cutoff. | LBI-10; VRI-02/11/14 |
| SAI-18 | Late/reordered signed assertions, consent callbacks, pending BFF sends and worker deliveries arrive after withdrawal/re-admission. Tombstones/epochs survive; no old proof/session/intent/grant is revived and late external work fences same-subject recovery. | LBI-07/14/19; VRI-12/14/17/19 |
| SAI-19 | Independent security/business/legacy BFF instances, restart and an offline instance. Restore/render/token release/intents/known receipt fail current guards, old cookies cannot migrate work. Exact persistent enrollment/generation indexes are proved or affected paths stay drained/disabled. | LBI-14/21/23; VRI-18/19 |
| SAI-20 | Source-wide withdrawal with more dependents than one materialization batch: root tombstone denies all immediately, including new arrivals. Immutable manifest/cursor resumes without omission/duplication or scope expansion; partial/index failure blocks reconciliation, not denial. | LBI-16–18/21/22; VRI-17/18 |
| SAI-21 | Source/provider/cache/database outage and lost broker replies. No positive-cache/Active/owner fallback, fake receipt, false missing or retry-induced new operation. Current committed denial persists through worker outage; unavailable DB is not an acknowledged in-memory denial. | LBI-13/16/22; VRI-17–20 |
| SAI-22 | Dedicated versus shared provider subject across two scopes and Seller/public purpose. Only approved covered cohort allows broad effect; otherwise scoped denial + Blocked obligation. No unrelated login/profile/membership/store/verification/publication mutation. | LBI-17/20/24; VRI-17/18/20 |
| SAI-23 | Genuine deny-only provider and multi-instance consumers, stale leases/acks, lost/late sends and favorable probes. Local DB receipt, fanout materialization and actual postconditions remain distinct; Confirmed needs every required acknowledgment plus safe delivery/quiescence semantics. This remains a separate external-consumer gate. | LBI-18–22; VRI-17/18/20 |
| SAI-24 | Exact ordinary original-actor receipt/replay after source loss denies, including self-withdrawal lost response. An independently current operator sees only authorized minimal state; incident audit requires its own authority. No special receipt token or new-session adoption bypass. | LBI-13/15; VRI-10/19/20 |
| SAI-25 | Runtime roles cannot admit their own source, change policy/human mapping, update tombstones, delete history, read evidence/tokens or bypass managed-source fences. Empty migration cycle preserves old data; populated downgrade and unsafe-role startup refuse. Old hosts/readers/writers/clients are actually drained/revoked before cutover. | LBI-12/24; VRI-16/20 |
| SAI-26 | Re-admission/alternate source/key rotation/new generation and restored old backup: monotonic denial/operation/fence state survives; fresh source/consent/independent review is required, never automatic activation. Missing restore high-water/index/retention evidence keeps activation blocked. | LBI-19/24; VRI-14/17/20 |
| SAI-27 | Source/consent identity privacy across HTML/storage/URLs/referrers/logs/errors/artifacts/audit projections: no raw subject/human/evidence/text/token/credential leakage. Exact current confirmation/minimal receipt and protected private audit retain traceability without exposing provenance. | LBI-23/24; VRI-05/20 |
| SAI-28 | Independent business/security/candidate/legacy regressions and complete unrelated-table snapshots. Owned labels/markers/paths/PIDs constrain cleanup; failure is reported. Generated passes never authorize actual source/human policy, production custody or real activation. | LBI-24; VRI-01/16/20 |

## Evidence required before a pass

Record source commit and contract format/profile, gate layer, exact case/path/action coverage, authenticated principal purpose and private fixture ownership, actual transaction/barrier ordering and clock boundaries, expected effects/no-effect snapshots, role/old-host fence evidence, fixed sanitized failure categories and cleanup. Record schema/API/BFF/provider versions only when executed. Keep canonical/pure-fact tests, real SQL/role/concurrency tests, signature/private network tests, genuine candidate/browser tests and external postcondition/restore evidence separate.

An SAI-13 all-path pass requires a matrix of every DEP ID, each applicable read/new write/replay/receipt/restore/prepare/dispatch path, participant withdrawn, process/entry point and evidence reference. A disabled path needs observed rejection and credentials/route status; it is not a passed enabled integration. No direct SQL owner update or fixture-only grant toggle counts as audited source withdrawal. Owner/DB-outage/real-person approval and full external reconciliation remain open until their own artifacts and tests exist.

## Executed pure portions — ADR 0048

The [offline synthetic suite](../../tests/Merchora.Tests/OfflineSourceAdmissionTests.cs) adds 93 cases within 551 passing deterministic .NET cases, zero skips. Release build and EF model consistency pass. No source signature, private acquisition, SQL transaction, all-path API/BFF, genuine consent, worker or restore gate was run for S1.

| SAI portions | Executed offline coverage and remaining proof |
| --- | --- |
| 02/04/05/06/07 | Trusted bootstrap independence/ceilings, separate source versus target generations, exact identity/policy/consent/use/action and bounded typed fields. No external approval, raw JSON/body parser, actual candidate ceremony or signature is established. |
| 08/09/11 | Pure source-event version/replay comparisons, consumed acquisition replay, unchanged canonical bindings and initial dependency facts. No unique database reservation, step issuance/consumption or audit transaction is established. |
| 10/12/24 | Source/candidate/incident withdrawal proposal scope, current credential/caller eligibility, seven required transaction obligations, original/tampered receipt and self-denial replay checks. No tombstone/receipt is actually committed and no response/transaction loss is exercised. |
| 13/16/17/18/21 | Evaluation of supplied participant sets, epoch/digest/revision/withdrawal/expiry, missing/unavailable, closed connected graphs and immutable admission horizon. No DEP path integration, actual post-wait clock/read barrier, cache/BFF invalidation or late provider effect is proved. |
| 25/26/27/28 | Overflow, canonical order/culture/UTC stability, immutable input preservation and redacted fact diagnostics. No SQL role/migration/restore, real privacy sink, owned runtime cleanup or source/operator activation evidence follows. |

Every full row remains open. S2 must establish actual persistence/uniqueness/locking/atomicity; S3 acquisition and S4 all-path guarded/fenced integration cannot be inferred from successful pure evaluation.

## Executed disposable persistence portions — ADR 0049

The [source PostgreSQL suite](../../tests/Merchora.Tests/Live/SourcePersistenceDatabaseTests.cs) adds 31 passing cases, zero skips. The 120 existing PostgreSQL cases also pass (151 total), as do 551 deterministic .NET cases and Release/EF checks. Fixtures alone seed source approvals, signed-fact substitutes and deny-only permits. No provider/source network or genuine consent ceremony is inferred.

| SAI portions | Executed S2 evidence and remaining proof |
| --- | --- |
| 08/11/12 | Actual transaction-bound acquisition/event version/operation reservation, exact concurrent replay, two-way legacy/review family fence, immutable audit/receipt parents and injected audit/receipt/manifest rollback. No private assertion authenticity or transport response-loss scenario is established. |
| 10/13/16/17/24 | Parented source/candidate/incident withdrawal, isolated current dependency and latest-event denial, independent caller loss, real shared/exclusive queue ordering, post-wait expiry, timeouts/cancellation and exact incident replay. This is the new private adapter only, not any complete DEP path matrix or existing BFF integration. |
| 18/20/21/22/23 | Durable immutable cohort selection, stale cohort conflict, recovery-blocked manifests, CAS progress/child history rollback, nineteen members across two batches and full 128-admission capacity/withdrawal. No provider delivery, multi-instance session acknowledgment or quiescence is implemented; recovery never clears. |
| 25/26/27/28 | Separate actual role/overgrant/loss tests, owner-only roots, protected private envelopes, missing parent/cursor tampering, empty migration cycle and populated downgrade/history/epoch refusal; unchanged business snapshots and owned cleanup. No real key custody/backup restore, runtime privacy surface, old-host activation cutover or actual source approval follows. |

S2 completes its unregistered disposable boundary. Every full SAI/LBI/VRI row remains open; S3 actual private source acquisition, S4 all-path integration and S5/S6 genuine/external/operator evidence are still required.

## Executed generated acquisition portions — ADR 0050

The [acquisition suite](../../tests/Merchora.Tests/Live/SourceAcquisitionDatabaseTests.cs) executes 20 new cases using two actual generated loopback Kestrel sources with independent signing/TLS identities, exact mTLS caller pins and owned PostgreSQL. The 573 deterministic cases include 22 new signature/canonical/profile cases. These are generated service statements, not actual identity evidence or informed candidate consent.

| SAI portions | Executed acquisition evidence and remaining proof |
| --- | --- |
| 02/03/04/05 | Actual pinned client/server TLS and independent RS256 verification; key/type/service/recipient/metadata/nonce/generation/scope denials, no redirect or metadata fetch, strict canonical UTF-8/Int64/UTC/duplicate/unknown/size handling. Real external bootstrap, accountable human mapping and authenticated operator service remain open. |
| 06/07/08 | Signed independent identity and consent facts bind exact identity/policy/text/use/actions and requester session; immutable encrypted acquisition/evidence pair feeds S2 admission with one audit/receipt. Concurrent preparation preserves nonce; concurrent delivery/reconstructed adapters preserve original pair. No real candidate consent browser/MFA or process-kill result is inferred. |
| 12/14/17/18/21/24 | Evidence/admission audit rollback, cancellation/exact retry, actual source-guard wait/expiry, audited source withdrawal while source HTTP is paused and current acquired/original admission replay denial. No locks span source HTTP. Other DEP paths, signed withdrawal API, BFF instances, final read guard and provider effects remain unimplemented. |
| 25/26/27/28 | Exact acquisition DB role/overgrant/loss tests, owner-only trust, encrypted provenance, raw acquisition-parent refusal, immutable history, retained request budget, empty/populated migration behavior, unchanged business snapshots and owned cleanup. Original signature archival/custody, real runtime log sinks, old-host cutover and restore/activation artifacts remain open. |

The requested acquisition portion is complete; full S3 and every full SAI/LBI/VRI/DEP row remain open. See [ADR 0050](../architecture/decisions/0050-generated-source-acquisition-provenance.md) for the next authenticated private service boundary.

## Executed authenticated service portions — ADR 0051

The [20-case service suite](../../tests/Merchora.Tests/Live/SourceServiceDatabaseTests.cs) exercises actual generated Kestrel mTLS/RS256 authentication and PostgreSQL for independent operator/candidate/source/incident purposes. All 171 existing PostgreSQL cases also pass (191 total), together with 592 deterministic .NET cases, Release/EF checks and owned cleanup. Signed fixture MFA claims are not genuine provider/browser credential-acquisition evidence.

| SAI portions | Executed isolated service evidence and remaining proof |
| --- | --- |
| 01/03/04/05 | Absent/dangling/mixed profile denial, pinned purpose-specific client TLS and JWT signature/key/issuer/audience/client/role/certificate/session/time validation; closed claims/body/raw-route handling and generated source acquisition. Genuine provider issuance/MFA, real source bootstrap and all unimplemented host modes remain separate. |
| 06/08/10/11/12 | Deliberate known-operator preparation/acquisition/admission, confirmed exact candidate consent/source generation/incident denial, concurrent exact incident replay/conflict and audit-failure rollback/exact retry. No real person/evidence/consent collection or implicit grant/activation occurs. |
| 13/14/17/18/21/24 | This service's current actor dependencies, immutable server-held scope/root references, actual session revocation/token expiry after observed root waits, incident dependency loss, late source-response rejection and original replay denial. Candidate consent expiry does not remove independently authenticated denial authority. No other DEP path, BFF instance, legacy host, final business read or provider consumer is guarded by this evidence. |
| 25/26/27/28 | Actual SELECT-only authentication, startup overgrant rejection, encrypted immutable session history, no epoch/grant reset, empty/populated migration behavior, minimal no-store responses, bounded purpose rates, unchanged business snapshots and owned cleanup. Real custody/retention/restore/cutover and external postconditions remain open. |

The requested generated authenticated service portion is complete. Every full SAI/LBI/VRI/DEP row remains open pending its full stated layers/paths. Next recommended gate is genuine generated Keycloak human MFA/source-service credential acquisition for this isolated boundary; see [ADR 0051](../architecture/decisions/0051-authenticated-source-admission-withdrawal-service.md).

## Executed genuine provider portions — ADR 0052

The [owned provider gate](../deployment/genuine-source-provider-acquisition.md) passes eight phases using actual Keycloak 26.4.7, PostgreSQL 17.7 and Chromium 159.0.8154.6, followed by owned cleanup. Its four realms have separate signing/client/audience/role/certificate purposes; three actual human password/TOTP/PKCE/nonce ceremonies and a dedicated service-account client-credentials grant produce original provider tokens, never fixture-minted replacements. The .NET fixture independently validates scoped discovery/JWKS/pins and signatures before seeding private authority.

| SAI portions | Executed genuine credential evidence and remaining proof |
| --- | --- |
| 01/03/04/05 | Actual provider/client purposes, scoped discovery/JWKS/TLS, password/TOTP/minimum assurance, PKCE/nonce/state/code replay, disabled password/human service grants, wrong source secret, ID/tampered/cross-purpose/peer/trust denials and exact bounded provider references. Real source accountability/identity evidence, actual human mapping approval and key rotation/custody remain separate. |
| 06/08/10/11/12 | Genuine operator tokens drive one verified admission/exact replay; genuine incident tokens drive audit-failure rollback/exact retry/replay; genuine candidate/source tokens perform mapped consent/source-generation denial. Assertions and private scopes/grants/permits remain generated owner fixtures, not informed real consent or actual reviewer activation. |
| 13/18/21/24 | Fresh actual provider login/service-token issuance cannot adopt old database authority; real Authentication-role read loss, session revocation and source dependency loss deny original replay. Self-denial returns only its initiating response. These checks cover only the isolated source service, not all DEP paths, old BFF sessions or provider logout/quiescence. |
| 25/27/28 | Original tokens stay in private memory/IPC, browser storage/HTML/errors and diagnostics are checked, complete business snapshots remain unchanged, recovery stays Blocked and browser/host/schema/role/container/artifact ownership/cleanup is verified. Real retention/restore/cutover/external/operator artifacts remain open. |

The genuine credential-acquisition gate is complete; every full SAI/LBI/VRI/DEP row remains open until all its stated paths/layers pass. S4 staged all-path dependency guarding and managed-source cutover is the next recommended request; managed scopes remain off pending the complete guarded/fenced inventory. See [ADR 0052](../architecture/decisions/0052-genuine-source-provider-acquisition.md).
