# Review-policy and reviewer-lifecycle operator design

[ADR 0040](../architecture/decisions/0040-isolated-v2-lifecycle-broker-reconciliation-design.md) adds the reviewed [lifecycle/broker/reconciliation delivery plan](isolated-v2-lifecycle-broker-reconciliation.md) and [24 planned acceptance contracts](../testing/isolated-v2-lifecycle-broker-reconciliation.md). No existing owner/operator item is closed and no service/role/client/provider action is configured.

[ADR 0031](../architecture/decisions/0031-versioned-review-lifecycle-api-authority-design.md) now documents the proposed [v2 API/authority delivery gates](versioned-review-lifecycle-api.md). This design closes no real policy/source/human/operator item and configures no client, role, provider action or runtime endpoint.

[ADR 0030](../architecture/decisions/0030-disposable-review-lifecycle-persistence.md) now provides disposable unregistered persistence/locking/audit/four-role proof after the offline contracts. Its [runbook](review-lifecycle-persistence.md) does not provision a real reviewer, apply shared migrations or close any operator item. New authority/session reconciliation remains separate from legacy grants/provider actions.

[ADR 0029](../architecture/decisions/0029-offline-review-eligibility-lifecycle.md) now implements the offline eligibility/lifecycle contracts with synthetic deterministic tests. The [offline runbook](offline-review-eligibility-lifecycle.md) fixes that narrow boundary. No operator decision below is closed, and no real enrollment or activation follows.

Design checklist only under [ADR 0028](../architecture/decisions/0028-review-policy-completion-reviewer-lifecycle.md). This is not an enrollment, activation or migration runbook. There are no commands here to run against shared resources. The [contract](../security/review-policy-completion-reviewer-lifecycle.md) and [planned RC matrix](../testing/review-policy-completion-reviewer-lifecycle.md) describe future implementation; all operator decisions below remain open.

## Owner decision register — all open

| Item | Required concrete reviewed artifact |
| --- | --- |
| Policy accountability | Named accountable business owner and independent policy proposer/approver/activator identities and scopes; approved version/digest/change/retirement process. No fixture criteria promoted. |
| Actual verification criteria | Exact supported business scope, criteria, allowed outcomes/command-specific reasons, seller-safe explanations, rejection/suspension/reopen rationale and review/appeal handling. This document supplies no production rules. |
| Evidence suitability/minimization | Required/optional sources and criterion mapping, authenticity/provenance responsibility, restricted access, collection/storage bounds, freshness, revocation/withdrawal and approved retention/deletion/hold plan before collection. No document uploads or external lookups yet. |
| Completion authority | Accept or revise the recommended distinct completing/approving human requirement; define staffing/coverage, completion lifetime, input projection/invalidation and who may withdraw a completion. No single-person fallback while unresolved. |
| Reviewer identity/coverage | Exact separate administrator identities and restricted human mapping; independent conflict review, coverage limits, finite grant/declaration validity and periodic renewal/review values. No email matching. |
| Enrollment/bootstrap | Two distinct accountable bootstrap humans, approved external control plane and audit, first security authority provisioning, MFA enrollment proof and custody. Bootstrap master/database owner is not a reviewer by default. |
| Recovery/emergency denial | Approved operator identities, denial-only suspension scope, credential recovery checks, provider/session containment during storage outage, last-operator loss and escalation ownership. No weak-MFA override. |
| Database/audit | Proposed schema/role/lock protocol, operation binding, append-only history, privacy-minimal event fields, backup/restore/retention, reconciliation and authorized incident audit access. Existing three-role fixture result is insufficient for new authorities. |
| Hosting/security operations | Domain/session/key isolation, scoped secrets, rate/abuse bounds, authorized sinks, emergency signing-key removal, provider outage, actual hard-kill/orphan cleanup and multi-instance session invalidation. |
| Change/activation | Exact environment/issuer/client/schema/source revisions, closed RC/AD evidence by layer, named approver, enable/disable scope, independent rollback/containment rehearsal and preserved committed audit/status. Publication/release is separate. |
| V2 authority integration | Exact business/security/candidate profiles and signed mapping; reviewed identity/attestation/input supplier service identities, versioned decision/receipt/grant compatibility, managed-scope legacy drain/fences and outbox/worker generation/quiescence proof. All VRI cases require separately recorded execution. |

No numeric lifetime, retention, evidence type, policy threshold or real person's identity is inferred from earlier generated fixtures. Unset required policy/security configuration denies activation/use. A later implementation can use conspicuously synthetic definitions only in owned disposable resources; that is still a separate request.

## Proposed execution sequence after separate authorization

1. Approve actual definitions/accountabilities and security separation; review minimal evidence/data use before collecting any real input. Record remaining decisions explicitly rather than interpreting silence as approval.
2. Deliver offline contracts first, then additive disposable persistence/privileges/concurrency. Existing fixture API cannot be repurposed by toggling current flags; all relevant input/authority/decision writers must adopt the coordinated model.
3. Deliver isolated versioned APIs/intents and real generated provider/browser lifecycle gates. Validate original receipts, old-intent uncertainty, read-only defaults and all existing Seller isolation/unpublished-store guarantees.
4. Rehearse identity/provider and database changes as independent steps with recorded convergence. Provider role/credential success never implies DB grant activation; DB denial precedes external revocation on suspension. Failed steps remain inactive or suspended with explicit reconciliation, never implicit fallback.
5. Before any real activation, collect the exact owner-approved artifacts and executed RC/AD evidence, verify migration/backups/roles/rollback and operator identities, and request the final separately scoped activation authorization.

## Disable, recovery and audit principles

Disable new completions/decisions/policy/grant expansion independently while retaining current-authorized receipt lookup and immutable audit. Deny affected reviewer authority first during compromise, then revoke provider/local sessions through durable tracked work. Do not erase audit, relabel subjects, reset revisions, reverse committed statuses or publish stores as rollback. A prior valid transaction may already have committed; use explicit receipt lookup and an authorized follow-up decision where appropriate.

Authority DB/audit outage can block a revocation transaction. Do not report revocation success; invoke only the separately approved external provider/network containment procedure and record the unresolved DB action for reconciliation. No business app receives provider master credentials. Recovery may restore infrastructure but cannot silently restore an expired/revoked enrollment, old completion, retired policy or lost private intent. Backup restoration must reconcile grant generations, revoked authority and audit before reopening writes. These are requirements awaiting implementation and executed rehearsal.

Offline contracts/persistence and the next API/authority design are delivered under ADRs 0029–0031. Next recommended request: pure closed v2 wire/revision/reference/canonical-binding/role-map validators and typed verified authority/attestation/supplier ports with synthetic tests, no registration or migration. Shared migrations, endpoints/BFF/provider/worker implementation, real criteria/evidence/enrollment and shared activation remain later slices. Phase 1 remains open.
