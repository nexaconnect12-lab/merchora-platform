# Versioned review/lifecycle API delivery and authority gates

Latest progression under [ADR 0033](../architecture/decisions/0033-disposable-v2-reference-receipt-persistence.md): immutable owner-generated public references, canonical completion reservations/authority pins and minimal original receipts now have an unregistered disposable adapter and ten passing PostgreSQL cases. See the [persistence runbook](v2-reference-receipt-persistence.md). No full context loader, signature validation or runtime gate below is registered. Next recommended request is isolated v2 business-review authentication and read-only scoped contexts/receipts; remaining decision/lifecycle/attestation/fence/outbox work stays separate. Earlier progression entries retain delivery-time boundaries.

Progression under [ADR 0032](../architecture/decisions/0032-pure-v2-wire-authority-contracts.md): pure closed wire/revision/reference/receipt validators, exact role mapping, versioned semantic digests and typed unimplemented ports pass synthetic tests. See the [pure validation runbook](pure-v2-wire-authority-contracts.md). No setting below is registered or enabled. Next recommended request is minimal unregistered disposable v2 public-reference/kind-specific-receipt and canonical-binding persistence with replay/privilege/concurrency/rollback tests. Larger decision/fence/attestation/outbox and runtime requirements remain separate gates.

Design checklist under [ADR 0031](../architecture/decisions/0031-versioned-review-lifecycle-api-authority-design.md), not an activation or migration runbook. No commands here change providers, shared data, secrets, clients or real authority. The [wire](../security/versioned-review-lifecycle-api.md), [authority](../security/review-authority-integration.md) and [planned VRI](../testing/versioned-review-lifecycle-api.md) documents are requirements for later slices.

## Proposed independent gates — all disabled/unimplemented

| Proposed setting / process boundary | Before a later implementation may enable it in a generated fixture |
| --- | --- |
| `ReviewV2:ReadEnabled` | `VerificationTesting`, exact generated fixture issuer/purpose/client/audience, owned migrated schema/Reader profile, actual privilege validation, scoped current authority/context/reference/receipt projections. Legacy flags do not satisfy this gate. |
| `ReviewV2:CompletionEnabled` | Read gate, Completion profile, closed new DTO/role mapping, trusted policy/input/public-reference roots, atomically rechecked eligibility and v2 operation/receipt bindings. No status writer registration. |
| `ReviewV2:DecisionEnabled` | Read gate, explicit typed action grants/rationale, effective independent completion, new kind-4 decision/audit/receipt schema and narrow Decision role, canonical multi-actor transaction, legacy writer/read fencing and exact history/collision tests. Current four profiles/store cannot supply this gate. |
| `ReviewV2:SecurityEnabled` | Separate security-purpose auth/session/client, scoped current management roots, semantic pending-grant pins, updated lifecycle immutable binding and kind-specific receipts. Denial requires atomic outbox readiness; proof-dependent transitions require the broker gate too. No implicit business Read. |
| `ReviewV2:AttestationsEnabled` / separate broker | Restricted candidate client and purpose-specific proof validator, reviewed identity source port, encrypted challenge/attestation store, single-use atomic consumption, operator/session/operation binding and genuine candidate MFA evidence. Not current trusted proof JSON. |
| Separate input-supplier process | Approved finite service identity/source/scope, authenticated private transport, ownership/provenance/public-reference projection and atomic revision/source-audit contract. No public input endpoint or registration merely because Input role exists. |
| Separate reconciliation worker | Transactional denial outbox, scoped worker identity/secret custody, exact generation/lease/idempotence/budget checks, blocked-state projection, local-session consumer and explicit recovery/re-enrollment fence. Audit flags alone are insufficient. |

These setting names are proposals, not environment variables already read by any host. Invalid values, dependencies, missing configured bounds or unsafe credentials fail startup; never silently choose a fallback or enable a related gate. Worker/broker lifetimes and finite retry/attempt/concurrency budgets must be explicitly configured and tested before running them. Real values/authority enrollment remain owner decisions. Even a complete generated profile does not authorize shared activation.

## Current source gaps to close first

- The legacy verifier/BFF accepts its legacy audience/client/roles. Add distinct signed purpose validation and typed mapping; never cast the current four-bit mask or enable a security token in the review scheme.
- `PostgresReviewStore` now has ADR 0033's disposable completion reference map/canonical binding/minimal receipt extension, but no complete public context or signature-validating authority loader. Other kind-specific receipts remain absent. Its input producer/mapping roots are configuration/owner fixtures, not authenticated caller/source ownership.
- Target MFA currently uses the same configured offline profile as the operator. A separate candidate-purpose verified attestation type/store/resolver and evaluator interface are required; no claim rewriting to make an old method accept it.
- Registry kinds are 0–3, audit flags are not an outbox, and no v2 decision/expanded permission/legacy-managed-scope fence exists. The existing legacy trigger always reserves kind 0. Those schema/role/protocol changes require new disposable proof; current roles may not be broadened as a shortcut.
- Existing BFF intent payloads, sessions, allowlists and confirmation pages are v1. Resolve uncertain old operations, keep receipt access current-authorized, and require explicit v2 preparation; no automatic intent conversion.

## Proposed delivery order

1. Pure closed v2 DTO/revision/reference/canonical binding validators, exact role map and typed trusted-port contracts with deterministic synthetic tests. No registration, JWT acquisition, persistence or provider changes.
2. Separately request minimal disposable persistence/privilege upgrades per feature: reference/receipt projections for Read/Completion first; attestation consumption/security bindings and denial outbox before lifecycle; typed decision grants/audit/global kind/fences before Decision. Do not mark the whole persistence plan passed from the earlier 12-case gate.
3. Separately request generated-only signature-validating read/completion API integration. Security/proof/supplier/decision/worker services stay off until their own contracts, dependencies and evidence are delivered.
4. Separately request the security/proof/supplier/decision integrations and private BFF workflows with real generated provider/PostgreSQL acceptance. No provider reset/disable or service credential is introduced as a side effect of ordinary review API delivery.
5. Close every applicable [operator item](review-policy-reviewer-lifecycle.md), real policy/evidence/minimization/retention, independent human/source enrollment, hosting/session/key/backup/rate/abuse and recovery gate. Request a separately scoped final activation with exact source/environment/identities/rollback evidence. No real approval or publication follows automatically.

## Cutover and recovery requirements

For generated fixtures, run legacy/v2 hosts against disjoint owned schemas with exact clients/roles and verify old paths/credentials cannot access v2 data. Future shared cutover additionally requires explicit managed-scope fences, old-host drain/revocation and read reauthorization, not merely different URLs. Preserve immutable old/new events, global reservations, original identities and known-reference receipt lookup; never replay uncertain old work as a new v2 operation.

Disable new writes independently of authorized receipt reads. During compromise commit database denial/audit/outbox first when available, then reconcile external provider/local sessions with observable Pending/Blocked state. An unavailable DB/outbox cannot honestly report revocation success; invoke only separately approved external containment. Do not use migration Down to erase new history, reset revisions/subjects or automatically restore old grants/policy/completion. Re-enrollment remains fenced while external denial is uncertain. Actual SQL commit-ack loss, hard-kill/orphan cleanup, restore/reconciliation and provider management remain unexecuted here.

Phase 1 remains open. Next recommended request is the pure v2 wire/role-map/typed authority-port slice in step 1. Shared migrations, real clients/reviewers/evidence, operational activation, release and publication remain separate.
