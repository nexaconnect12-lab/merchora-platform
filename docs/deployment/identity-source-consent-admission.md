# Source/consent admission and withdrawal delivery gates

ADR 0049 progression: S2 [disposable persistence](source-admission-persistence.md) is delivered unregistered: 31 new/151 total PostgreSQL cases and 551 deterministic .NET tests pass with Release/EF checks and owned cleanup. This proves only the isolated trusted-fixture transaction/role layer. Next recommended request is S3 private generated-source acquisition; S4 all-path integration and S5/S6 genuine/external/operator gates remain open.

ADR 0048 progression: S1 is delivered as [offline contracts and synthetic tests](offline-source-admission-withdrawal.md): 551 deterministic .NET cases pass, including 93 new cases; Release/EF checks pass. Facts/proposals establish neither actual source authenticity nor database atomicity/all-path invalidation. Next recommended request is S2; S3–S6 and real operator/source approval remain separate. Historical design boundaries below remain applicable.

Reviewed design only under [ADR 0047](../architecture/decisions/0047-reviewed-source-consent-admission-withdrawal.md). There is no new flag, route, migration, source client, signing key, credential or worker to enable in this slice. Do not provision real source/person records or copy generated fixture trust into shared resources. The approved Phase 1 Seller checklist does not gain another exit criterion.

## Fixed sequence of bounded slices

| Gate | Separately requested deliverable | Evidence and explicit exit boundary |
| --- | --- | --- |
| S1 — offline complete | Pure offline source enrollment/identity/consent/admission and dependency guard snapshots, versioned canonical bindings, exact replay and audited withdrawal proposals | ADR 0048: 93 new synthetic cases within 551 deterministic cases pass. Proposals only; no I/O, signatures, runtime services, storage or activation. |
| S2 — unregistered complete | Unregistered disposable admission/consent/dependency/tombstone/audit/receipt/manifest persistence | ADR 0049: 31 new PostgreSQL cases pass, including actual source-guard waits, exact reservation, rollback, bounded manifests, role/migration checks and history parentage. Applied/provisioned only in fresh owned resources; no endpoints or real sources. |
| S3 | Isolated private source admission/withdrawal and independently verified assertion/consent acquisition | Default-off generated-only service profiles, pinned mTLS and exact signed assertion/nonce enrollment, replay/withdrawal/expiry/privacy tests with generated independent sources. No direct human/business purpose reuse or provider master access. No claim of all-path invalidation yet. |
| S4 | Audited all-path integration and managed-source cutover | Complete every [DEP path](../testing/identity-source-consent-invalidation.md) as guarded or observed fenced/drained/disabled; direct adapters, original receipts/replay, dependent participants, BFF instances and legacy DB/host access included. Prove real lock/read barriers, missing-guard failure and source/consent withdrawal via the audited service, not SQL toggles. No partial matrix labeled complete. |
| S5 | Genuine owned identity/consent workflow, informed confirmation and withdrawal browser acceptance | Real generated private source assertions plus genuine candidate/operator MFA and explicit policy/consent/selection, restart/uncertainty/current denial/privacy/cleanup. Add BindIdentity to BFF only if separately requested and all required guards pass; no automatic dispatch/activation. Generated source evidence is not actual human identity approval. |
| S6 | Separate external consumer/acknowledgment/quiescence and operational/owner gates | Actual least-privileged provider and multi-instance postconditions, late effects/generation reuse fences, retention/key/restore/cutover/incident artifacts. No shared/real activation follows without a separate owner request and approved evidence. |

S3 is the next recommended implementation request. S3–S6 remain separately scoped; completion of a smaller design/runtime slice does not open them automatically. Retain normal coherent slice commits/pushes after relevant checks and documentation, with environment blockers stated accurately.

## Cutover and permission boundaries

Existing generated v2 source pins/consent digests remain fixture behavior. New source-managed roots must carry an explicit compatible companion format; there is no inference that a missing mapping means legacy-authorized. Before a participating scope changes, inventory all runtime processes, source/consent dependencies, incomplete/uncertain operations, provider clients and DB/session access. Drain/fence old writers/readers and reconcile original history. Existing business session databases need an actual generation/epoch lookup/index or an observed drain; a new API flag does not upgrade their stored sessions.

Source guard locking must be integrated with every writer before enabling audited withdrawals. A mixed old/new lock order is not safe. Withdrawal must establish its tombstone independently of bounded per-target fanout; incomplete manifests/indexes remain Blocked for reconciliation. Read roles stay SELECT-only and need a fresh final guard query, not a row-lock permission expansion or stale transaction snapshot. Application service credentials remain protected boundaries; the design does not invent per-user SQL row security.

Source acquisition, admission writer, withdrawal writer, guard reader, private audit reader, manifest materializer and external consumers require separately reviewed least-privilege profiles. Acquisition cannot create its own trust roots, reviewer grants, policy or human mappings. Guard/read and BFF processes cannot clear withdrawal epochs or insert audit/history. Denial consumers cannot enable accounts/reset credentials/widen scopes. Runtime never receives owner/master connections or arbitrary provider/source URL access. Exact proposed role/client/API names are deferred until the corresponding implementation review.

## Required owner/operator artifacts before real operation

- Accountable independent source organization, verified service/key identities, human namespace/mapping procedure, source/approver independence and exact target issuer/scope/use ceilings. Bootstrap/last-operator authority is external and cannot be created by the source itself.
- Approved identity evidence/provenance procedure and consent text/policy/version/lifetime, identity-to-candidate binding, withdrawal/expiry responsibilities and incident authority. No actual personal evidence collection is authorized by these documents.
- Complete dependency/cohort/index inventory, limits, manifest/cursor plan and every participating path/old host's guarded or fenced status; actual service/client/credential/session revocation and uncertain-operation drain evidence.
- Exact containment plan for dedicated/shared subjects; bounded deny-only provider/client targets, independent service credentials, acknowledgment/quiescence semantics and same-subject restoration constraints.
- Protected audit/evidence/key custody and rotation/compromise handling, retained signature provenance, tombstone/replay high-water/manifest recovery, backup/restore/hold/deletion policy and tested forward recovery. An older backup cannot resurrect authority merely because its snapshot predates withdrawal.
- Separate DB-outage/last-operator emergency procedure, non-expanding incident permission, explicit Blocked/Pending intervention and approval of real activation. No emergency API bypass is supplied.

Every artifact remains unresolved for real operation. Real source admission cannot be approved from passing generated tests or a source-supplied `trusted` boolean.

## Validation of this slice

Review source references against the current code, validate Markdown links and unique SAI-01–28/DEP-01–15 inventories, preserve existing LBI-01–24 and VRI-01–20, and check docs-only scope, whitespace and credential patterns. No build/database/provider/browser/withdrawal scenario is introduced or claimed as executed by this documentation slice. Prior ADR 0046 execution remains historical evidence for its narrower generated workflow.
