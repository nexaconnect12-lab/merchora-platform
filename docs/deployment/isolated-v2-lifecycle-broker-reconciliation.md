# Lifecycle, broker and reconciliation delivery gates

ADR 0042 progression: unregistered disposable lifecycle/session/source/proof/consumption/review-pin/receipt/outbox persistence and narrow private profiles now pass actual transaction/locking/replay/rollback/privilege/denial-fence tests. See the [runbook](../deployment/v2-lifecycle-persistence.md): Release/EF consistency, 430 deterministic and 80 PostgreSQL cases (19 new) pass with owned cleanup. Outbox CAS is database-only; source/consent/provider evidence is synthetic. No runtime API/callback/BFF/source workflow/provider/session worker or shared activation is delivered. Next is the isolated security-purpose API/private transactional integration; every full LBI/VRI row remains open.

ADR 0041 progression: pure application-only lifecycle target/session/source/reference checks, format-2 independent-review/grant pins, proof-checked consumption and transaction-explicit ports, original-operation classification and bounded deny-only reconciliation proposals are implemented. See the [offline runbook](../deployment/pure-v2-lifecycle-contracts.md). Release build and 430 deterministic cases (71 new) pass. No signatures, storage/atomicity, callback/BFF/worker/provider or activation proof follows; all full LBI/VRI cases remain open. Next is unregistered disposable lifecycle/proof/session/review-pin/outbox persistence. Earlier entries retain delivery-time boundaries.

Design/acceptance plan under [ADR 0040](../architecture/decisions/0040-isolated-v2-lifecycle-broker-reconciliation-design.md), the [integration contract](../security/isolated-v2-lifecycle-broker-reconciliation.md) and [planned LBI matrix](../testing/isolated-v2-lifecycle-broker-reconciliation.md). This is **not an activation, provisioning or migration runbook**. It contains no command to change shared realms/databases, create real operators or execute provider/session denial. Current business Review gates and shared configuration stay unchanged.

## Registration and privilege plan — all new gates closed

| Future boundary | Required isolated dependencies and limits |
| --- | --- |
| Security API | Exact security JWT scheme/current scoped authority; purpose-specific lifecycle evaluator; supported versioned authority/session/receipt formats; explicit transaction-bound proof/session resolver; narrow lifecycle role; canonical locks; denial outbox/fence readiness. Neither existing Lifecycle role nor a trusted JSON proof is sufficient. |
| Security BFF | Independent origin/cookies/encryption/session store/keys/client secret; four exact security routes including separately implemented confirmation-context; closed server-held-token broker calls; deliberate preparation/confirmation/recovery. No provider credential or business/legacy route. |
| Candidate broker | Independent candidate OIDC verifier/callback/session state, private authenticated operator/source channels, enrolled sources/consent roots, encrypted bound challenges/facts/steps and atomic consumption projections. No API role or Active grant required from the candidate. |
| Identity source | Independently enrolled finite service/source generation, exact scope/provenance/version and human binding, withdrawal epoch/audit/obligation transaction. No account/grant expansion or arbitrary URL/input body. |
| Provider worker | Own service identity/credential, containment roots, fixed destination/effect allowlist, one claim/target, finite lease/deadline/delivery/probe budgets, real postcondition proof and no reactivation/reset. No owner/master credentials. |
| Local session invalidator | Separate narrow service/connection; exact purpose/client/enrollment/generation/session-epoch mapping and multi-instance acknowledgment. Existing business SQLite data is not silently migrated or called invalidated. |

All flags remain independent and off by default; naming a future flag here does not implement it. Missing source/session/consumer/format/privilege/budget dependencies reject startup; no permissive stub, old internal transition, fallback connection or broader role can fill the gap. Actual scope derivation is from roots, not browser/provider claims. Proposed fixture budgets and closed data bounds are fixed in the integration contract; production values require separate abuse/retention/availability review.

Future database roles must be provisioned only by an explicit owner in fresh owned resources. Separate minimal readers/confirmation projection, security-session writer, broker/source fact writer, lifecycle/consumption/outbox writer, outbox claim/result worker and local epoch invalidator. Prove actual table/column/DDL/function/membership/owner bounds, not merely role names. Lifecycle selects session pins without token decryption keys; workers never read raw proofs/audits/session payloads. Keep business Reader/Completion/Decision and legacy credential boundaries intact. No new grant is applied by this design.

## Separately requested implementation sequence

1. **Pure contracts and deterministic tests.** Add purpose-specific target fact/evaluator, explicit versioned provider/local-session pins, canonical source/authority format, consumption/unit-of-work and reconciliation/fence state contracts. Preserve legacy/internal evaluator behavior and existing business golden vectors. No DI, I/O, schemas, provider/client changes or callbacks. Typed booleans/facts do not establish signatures, source provenance or atomicity.
2. **Disposable persistence and failure proof.** Add versioned kind-3 receipt/provenance, encrypted session/challenge/root/step and consumption storage, source/denial epochs, narrow roles and outbox/containment fences only in generated owned PostgreSQL. Prove absent-row/lock ordering, all-or-nothing failure, replay/competition, empty/populated downgrade and stale workers. Leave runtime services/clients disabled.
3. **Isolated security API and private source/broker integration.** Register only after actual signature/purpose/current authority, transaction-bound consumption, no-expand source invalidation and denial obligations pass generated API tests. A broker can record facts without activating anything; a disabled/unproved consumer must leave reconciliation Pending/Blocked and same-subject recovery fenced. No API bypass to old `TransitionAsync` is allowed.
4. **Genuine candidate/browser and operator BFF gate.** Generate exact clients/callbacks/roots and process-scoped TLS trust in owned fixtures. Verify real candidate access+ID profiles/PKCE/MFA/consent, independent operator sessions and unchecked confirmation, callback/GET no-dispatch, proof replacement/receipt/uncertainty, privacy and safe 303 POST recovery. Include minimal human-readable confirmation projection, not just a digest.
5. **Owned provider and multi-instance reconciliation gate.** Enroll least-privileged test service identities in fresh realms. Prove exact deny/logout effects, scoped/shared-subject refusal, missing/late/uncertain provider replies, bounded durable counters, multi-instance epoch denial and no same-subject recovery while old effects can arrive. Prove provider permission/postcondition semantics rather than assuming a specific vendor feature.
6. **Operational/owner review, then separate activation request.** Close actual human/source/policy/evidence/consent, credentials/hosting/key custody/retention/restore/rate/abuse, emergency/last-operator containment and accountable cutover/recovery evidence. Preserve all original history and [legacy cutover prerequisites](../security/v2-decision-cutover.md). Generated completion of steps 1–5 alone authorizes no shared or real operation.

Each code slice retains normal commit/push after its relevant checks pass and docs are updated. A limited slice may finish while the larger phase stays open. Any planned LBI portion not actually executed remains explicitly open; no hosted success or genuine provider postcondition can be inferred from compilation/mocks.

## Owner/operator artifacts — unresolved

- Accountable independent bootstrap/proposer/reviewer/denial operators, scopes and same-human mappings, including self-denial and last-operator response.
- Reviewed identity-source enrollment/provenance, candidate consent/action-use scope, confirmation labels/minimization and source withdrawal responsibilities.
- Exact provider subject/client/cohort containment plan; proof of scoped permissions, conditional/quiescent behavior, delay limits and same-subject recovery prohibition where proof is absent.
- Security/candidate session and token/key storage, source/service secret custody, per-instance epoch acknowledgment, retirement/deletion/hold/backup/restore and retention approvals.
- Finite production challenge/lease/retry/probe/admission budgets, blocked-state intervention and external DB-outage containment procedure. No guessed default can grant access.
- Auditable activation/rollback/cutover evidence, legacy uncertain-operation drain, old reader/writer/client/session denial and safe forward recovery without deleting roots/history or automatically enabling accounts.

All items are open. No real document/evidence collection, human enrollment, client activation, provider credential/reset/logout, shared migration, public deployment, native/physical-device release or publication is included.

## Validation of this design slice

Validate Markdown links, unique LBI-01–24 IDs and VRI mappings, preservation of VRI-01–20, source-baseline accuracy, docs-only scope, disabled shared Admin/empty production reasons, and credential-pattern/whitespace checks. No runtime build, PostgreSQL/provider/browser/worker scenario is added or claimed by this documentation-only change. Prior ADR 0039 results are historical business foundation evidence.

Next recommended request is step 1: pure offline lifecycle target-attestation/session/consumption-binding and denial/reconciliation state contracts with deterministic synthetic tests. Phase 1 and every full VRI row remain open.
