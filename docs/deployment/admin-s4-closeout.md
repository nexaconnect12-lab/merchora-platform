# Admin S4 dependency review and fixed closeout plan

2026-12-21 · Reviewed through commit `2c5bcc6` · **S4 disposable guarded/fenced acceptance complete**

Seller Phase 1 P1-C1/C2 evidence remains pinned. P1-C3 awaits owner closeout. Admin identity readiness proceeds independently. This review changes no runtime authority.

## Decision

Finish the [S4 disposable cutover gate](identity-source-consent-admission.md) by demonstrating that every applicable entry point is guarded or demonstrably fenced, drained or disabled. Freeze the [15 paths and 47 action requirements](../../services/platform/Merchora.Application/SourceCutoverContracts.cs) below. Keep the schema quarantine, epoch 1 and managed scopes disabled throughout. A disabled path can satisfy this gate without implementing its feature. A missing observation cannot.

Four paths have guarded private operations with hosted surfaces still excluded, four combine guarded and fenced functions, and seven require fence evidence only. These are review classifications, not pass counts. The [normative DEP and SAI matrix](../testing/identity-source-consent-invalidation.md) continues to govern broader acceptance.

## Original coverage ledger

The actions column mirrors `SourceCutoverInventory.Required`. Evidence names below are modes of [the PostgreSQL driver](../../scripts/test-review-persistence.mjs). The [CI workflow](../../.github/workflows/ci.yml) lists their commands. A passing fixture demonstrates its own boundary only. The last column records the original acceptance requirements. See the S4-C report below for results.

| ID | Contract path | Actions | Current evidence | Remaining fence or check |
| --- | --- | --- | --- | --- |
| DEP-01 | BusinessReads | Read Receipt | Guarded private probe, actor and completer, fresh final snapshot and original operation. `--source-cutover` | Retest both participants after withdrawal. Exclude hosted business reads and cached fallback. |
| DEP-02 | Completion | Write Replay Receipt | Guarded actor, immutable source binding, queued waits and rollback. `--source-completions` | Recheck original operation after source and consent loss. Fence unbound writer and hosted commands. |
| DEP-03 | Decision | Write Replay Receipt | Guarded five transition edges, independent approval, original actor and completer. `--source-decisions` | Prove current required participants on write and readback. Deny old decision profiles and unbound receipts. |
| DEP-04 | LifecycleReads | Read Receipt | Guarded contexts, confirmation and same-actor receipt recovery with fresh sessions. `--source-lifecycle-reads`, `--source-lifecycle-flow` | Recheck sponsor, reviewer and target loss. Keep withdrawn-target exception and hosted fallback closed. |
| DEP-05 | LifecycleWrites | Write Replay Receipt | Mixed. ValidateMfa, Review and Activate use transactional step consumption. `--source-step-consumption`, `--source-lifecycle-flow` | Identity binding is seeded before staging. Fence new binding, other transitions, denial and recovery writers. Verify no general lifecycle role survives. |
| DEP-06 | CandidateBroker | Prepare Callback Write | Mixed. Issued sessions, reservation, cancellation, consent, claim, generated callback, root and exact step. ADRs 0060–0067 | Prove broker entry, actual provider exchange, replacement and proof release unavailable. Keep cancellation deny-only. |
| DEP-07 | SecuritySessions | Restore Prepare Dispatch Replay | Mixed. Issuance, validation and local revocation. `--source-sessions`, `--source-session-issuance`, `--source-candidate-sessions` | Check expired and revoked handles. Fence token release, intent store, private RPC, dispatch and late settlement. |
| DEP-08 | SecurityBff | Restore Read Prepare Dispatch Replay Callback | Fence only. Security web absent in source-only stack. Private profiles retired. | Account for every owned instance, session and intent store. Prove no restore, cached render, send or callback. |
| DEP-09 | BusinessBff | Restore Read Prepare Dispatch Replay Callback | Fence only. No business web process in staged fixture. | Inventory all instances and SQLite stores. Reject stale cookies, intents and pending sends, or demonstrate zero reachable instances and stores. |
| DEP-10 | LegacyReads | Read Receipt | Fence only. Legacy preflight, generated reader and receipt retirement, representative missing routes. | Verify old host, admin web, sessions, direct reads and receipt credentials cannot recover access. |
| DEP-11 | LegacyWrites | Write Replay Receipt | Fence only. Old writer and review profiles retired, connections drained. | Probe internal and legacy adapters, old connections, fresh login, raw SQL grants and old client/session routes. |
| DEP-12 | SourceAdmission | Write Replay Renew | Mixed. Strict generated admission and audited withdrawal, purpose-specific credentials. `--source-service`, `--source-acquisition`, ADR 0052 | Exercise authenticated withdrawal against participating paths. Prove stale admission replay, direct trusted fixtures, renewal and re-admission cannot reopen access. |
| DEP-13 | Supplier | Write Read | Fence only. Input role retired, supplier absent. | Verify no supplier registration, enrolled service fallback, input update or alternate read credential. |
| DEP-14 | Outbox | Claim Send Settle | Fence only. Private outbox role retired and worker absent. | Verify no worker or pending sender, lease, claim, dispatch or settlement capability. Preserve blocked obligations. |
| DEP-15 | Recovery | Renew Restore | Fence only. Off marker, retained tombstones, blocked manifests and no restore host. | Verify no renewal, restore, alternate generation, downgrade or reopened credential path. Keep recovery blocked. |

## Why the existing green suites do not close S4

- [The cutover fixture](../../tests/Merchora.Tests/Live/SourceCutoverDatabaseTests.cs) records all-fenced test observations or a source-only disposition with DEP-12 guarded. It probes 11 representative paths by GET and POST. The [lifecycle flow](../../tests/Merchora.Tests/Live/SourceLifecycleFlowDatabaseTests.cs) retains a different set of participating roles. Never reuse one fixture's dispositions to attest another.
- [Inspection](../../services/platform/Merchora.Infrastructure/DisposableSourceCutover.cs) rechecks supplied retired roles and the companion marker. The inventory accepts one disposition and digest per path. It cannot discover an omitted host, distinguish all mixed action variants or independently verify an owner-supplied digest. A 404 on the source host alone cannot establish that another listener or SQLite store is absent.
- [The lifecycle fixture](../../tests/Merchora.Tests/Live/SourceCutoverDatabaseTests.cs) uses generated service sessions and the audited store withdrawal command. The [provider gate](staged-source-cutover.md) exercises a separate owned host. S4-B now connects authenticated withdrawal to the retained adapters in a combined disposable inventory. The separate provider gate passed in the S4-C release run. No shared deployment or external quiescence is inferred.

## Fixed sequence

### S4-A — Freeze and verify the executable inventory

**Implemented.** The [test manifest](../../tests/Merchora.Tests/S4Inventory.cs) freezes version `s4-owned/1` for the combined-admin fixture. It expands 47 requirements into 162 variants, with 25 named surfaces and 41 generated role profiles (22 retained and 19 retired). Its [snapshot test](../../tests/Merchora.Tests/OfflineS4InventoryTests.cs) detects drift in the surface, producer, action, disposition or role declarations. Review any change against the DEP contract before updating the version and fingerprint.

The [verifier](../../tests/Merchora.Tests/S4Coverage.cs) requires the exact roster, an off marker and per-variant evidence issued by a successful probe in the same run and revision. Each mixed path requires both guarded and fenced observations. Probe implementations are trusted test code. The synthetic success case tests only verifier behavior. No serialized digest or path summary can substitute for issued evidence.

The [PostgreSQL census](../../tests/Merchora.Tests/Live/SourceInventoryDatabaseTests.cs) checks all generated profiles with the owned suffix in both directions, then verifies the exact drained role list and retained profile privileges. It creates no path observations. Host, client, store and worker counts are expected values for S4-C, not observations of running processes. Run the [inventory gates](../testing/identity-source-consent-invalidation.md#admin-s4-a-executable-inventory).

**Original scope.** Enumerate every action and its direct, hosted, private, legacy and background variants. Name the owned fixture, allowed roles, retired roles, host/client/store inventory and expected evidence producer for each variant. Enumerate actual generated roles and compare both directions with the declared set. Require all variants to pass before summarizing a mixed path. Retain the existing off-only ledger and reject any summary that hides an unverified variant.

**Exit** — CI fails on missing, extra, duplicate, stale, blocked, incorrectly classified or unobserved entries. Negative tests remove a role, instance, variant and evidence item and substitute another run's evidence. All 47 action requirements have an explicit disposition per variant. No self-declared digest alone can pass.

### S4-B — Run the guarded withdrawal sweep

Implemented in the [seven-case disposable gate](../testing/identity-source-consent-invalidation.md#admin-s4-b-authenticated-withdrawal). The guarded subset covers 59 variants. The remaining 103 require fence evidence. No full-coverage claim or activation is issued.

Use S4-A's inventory in owned PostgreSQL with the authenticated source service. Exercise candidate consent and source-generation withdrawal via the audited service, including a non-acting participant. Cover guarded functions of DEP-01–07 and DEP-12. Retain previously valid credentials, references and receipts. Verify allowed behavior first, then denial of fresh use, replay and disclosure after withdrawal. Verify unrelated authority still works, deny-only operations remain bounded, history stays intact and no extra effects occur. Include missing guard, stale epoch, expiry during waits, both actual lock orderings and a withdrawal between read snapshots. Reuse existing barrier and rollback cases where the manifest binds the same variant and build.

**Exit** — Every guarded variant has an assertion-backed result tied to the tested revision and fixture. Record withdrawal audit, operation and manifest counts, unchanged unrelated business snapshots and cleanup. Missing evidence, raw SQL withdrawal substitutes, leaked private data or a surviving unauthorized action fail the gate.

### S4-C — Prove fences and issue the closeout report

**Complete for the disposable fixture.** The [report](../testing/admin-s4-coverage.json) contains 59 guarded and 103 fenced results across all 15 paths and 47 action requirements. The [combined gate](../../tests/Merchora.Tests/Live/SourceFenceDatabaseTests.cs) verifies the observed roster and retained history, then writes a digest for each complete path and rechecks privileges, quarantine and the off marker. Mixed path summaries retain per-variant dispositions in the report.

The [release runner](../../scripts/test-admin-s4-closeout.mjs) passed the nine genuine provider phases and all 21 PostgreSQL modes. See the [execution record](../IMPLEMENTATION_STATUS.md) and [verification instructions](../testing/identity-source-consent-invalidation.md#admin-s4-c-release-candidate). The next separate gate is S5 informed identity and consent browser acceptance.

**Original scope**

Exercise every residual fence in DEP-01–07 and DEP-12 and every variant of DEP-08–11 and DEP-13–15. Compare process, route, client, store, job and role inventory before and after staging. For absent components capture explicit zero-instance and unreachable-store evidence. For present retired components prove drain, old-session and fresh-login rejection, no queued work or callback dispatch, and no surviving grants. Check missing companion, role reopening, omitted instance, partial retirement, exact resume and downgrade refusal. Do not start an active BFF or worker to satisfy an absence claim.

**Exit** — Run the existing [cutover and genuine provider commands](staged-source-cutover.md), S4-A/B gates and all source persistence CI modes on the release candidate. Publish a sanitized revision-bound report with each variant, test ID, result, evidence digest, ownership and cleanup status. Require 15/15 paths, 47/47 action requirements, every variant accounted for, zero unknowns, skips or failures, and `ManagedEnabled=false` before and after. Invalidate affected evidence on revision or inventory drift. Update status to **S4 disposable guarded/fenced acceptance complete** only after this gate passes.

## Stop rule and handoff

Resolve failures inside the owning slice. Do not add further S4 feature slices or count a blocked check as passed. A newly discovered entry point blocks its parent path until classified and tested. Any expansion to enabled workflows needs a separate owner decision. S5 owns genuine informed identity and consent browser acceptance. S6 owns external delivery, multi-instance acknowledgments, recovery, restore and operational approval. Full SAI/LBI/VRI acceptance, shared activation, publication and Seller P1-C3 are separate decisions.
