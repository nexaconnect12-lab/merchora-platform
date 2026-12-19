# ADR 0031: Versioned review/lifecycle API and authority integration design

Date: 2026-12-16. Status: accepted as design only; no runtime or operator activation approval.

Progression: [ADR 0032](0032-pure-v2-wire-authority-contracts.md) delivers the first pure validator/mapping/typed-port layer with 88 synthetic cases. It adds no runtime/schema/provider registration and closes no whole VRI row. Statements below retain this design's delivery-time evidence; current partial coverage is in the [VRI matrix](../../testing/versioned-review-lifecycle-api.md).

## Context

The owner requested the next design slice after [ADR 0030](0030-disposable-review-lifecycle-persistence.md). The [unregistered store](../../../services/platform/Merchora.Infrastructure/PostgresReviewStore.cs) accepts trusted authentication/proof objects, supports completion/input/lifecycle persistence and has no completion-bound decision writer or public context loader. The [current verifier](../../../services/platform/Merchora.Api/VerificationAdminAuthentication.cs) maps only four legacy verification roles. Current operator/input roots are disposable owner fixtures. Reconciliation is an audit obligation, not an outbox/dispatcher. None can safely become an API merely through DI registration.

## Decisions

1. Specify `/api/admin/v2` review and security resources with closed, bounded, lossless contracts and separate default-off isolated profiles. Keep legacy routes, DTOs, sessions and audiences unchanged; an old flag cannot expose v2.
2. Separate business review, security management and candidate MFA attestation clients/audiences. Map exact signed roles into typed capabilities, then intersect current database authority, finite scope/generation, conflicts and independent human mappings under locks. Existing numeric permission masks cannot be cast to new capabilities. Security management does not imply business Read, and decision suspension does not imply authority suspension.
3. Derive tenant/scope/actor/case relationships from current server data. Context, proof references and prepared bindings are advisory/preconditions, never capabilities. Return only authorized minimal projections; do not expose persisted JSON snapshots, human/conflict mappings, provenance internals or raw audit.
4. Require server-resolved, operation-bound identity/MFA attestations for lifecycle transitions. Candidate MFA uses a restricted proof ceremony with no reviewer/management authority. No caller-supplied `ReviewCaller`, `ReviewerIdentityProof`, `VerificationAuthentication`, grant or trusted evidence snapshot is accepted as wire input.
5. Design a new transaction-bound decision writer/audit and explicit new signed/granted Suspend/Reopen semantics before v2 decisions. Do not route approval through the legacy boolean-readiness writer. Fence legacy writers for managed cases and deny legacy reads unless deliberately reauthorized through the new read boundary. Global operation reservations and historical original-actor receipts remain preserved.
6. Keep input projection behind a scoped authenticated internal supplier port, and record denial reconciliation in a transactional outbox before external work. No public evidence-upload, provider-management or input-replacement endpoint is proposed. A worker can only remove access for an exact generation and must never reactivate anything.

The [API contract](../../security/versioned-review-lifecycle-api.md), [authority integration](../../security/review-authority-integration.md), [planned VRI matrix](../../testing/versioned-review-lifecycle-api.md) and [delivery gates](../../deployment/versioned-review-lifecycle-api.md) specify the proposal. Every VRI case is planned/unexecuted. Existing 233 deterministic, 12 review-persistence and 16 legacy PostgreSQL results remain historical foundation evidence, not v2 validation.

## Alternatives and consequences

Reject broadening the existing Admin audience/client or interpreting old `Decide` as Complete/ManageEnrollment. Reject trusting role names or a proof JSON object without validating signatures, current authority and provenance. Reject management endpoints backed by ordinary business Read, browser-selected tenant/scope, arbitrary provider URLs, SQL/owner fallback and reusing the BFF decision upstream as a control-plane proxy.

The current store/schema are insufficient: context projections, immutable attestation consumption, typed expanded decision grants, a completion-bound decision/audit writer, legacy scope fencing, kind-specific receipt projections and transactional denial outbox/worker authority require separately delivered code/migrations/privileges. Existing `ReviewOperations.Kind` permits only 0–3; new decision kind 4 is proposed, not supported today. New v2 decisions use a distinct immutable decision table/reservation rather than inserting through the fixed legacy kind-0 reservation trigger. Cutover must prevent both writers from advancing the same seller independently.

Initial implementation remains generated-only, `VerificationTesting`, owned PostgreSQL and scoped HTTPS. Shared migrations, real clients/reviewers/criteria/evidence, external provider actions, hosting/release and publication remain separate. Policy and grant issuance stay owner-fixture roots until separately designed/approved management workflows exist. A later real rollback disables writes and preserves audit; migration Down is not operational rollback.

Next recommended implementation: pure closed v2 wire/revision/role-map validators and typed authority/attestation/supplier ports with deterministic synthetic tests, no registration, token acquisition, migrations or provider changes. Subsequent isolated runtime slices must close their specific persistence/proof gates first. Phase 1 remains open.
