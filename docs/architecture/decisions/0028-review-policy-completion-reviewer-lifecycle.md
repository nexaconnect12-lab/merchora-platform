# ADR 0028: Review policy, completion and reviewer lifecycle design

Date: 2026-12-16. Status: accepted as a design baseline only; business policy and operational activation are unapproved.

## Context and scope

The owner requested the next design slice after [ADR 0027](0027-real-admin-command-browser.md). Generated real-browser command proof establishes software behavior, not suitable business criteria, evidence, independent human review or reviewer enrollment. This slice documents contracts and acceptance requirements; it adds no code, migration, permission, endpoint, provider configuration, evidence collection or real reviewer/decision.

The current [case model](../../../services/platform/Merchora.Infrastructure/VerificationPersistenceModel.cs) has a boolean completion flag and reviewed seller revision. [Decision persistence](../../../services/platform/Merchora.Infrastructure/PostgresVerificationDecisions.cs) effectively requires both for approval. There is one current case per seller, a four-bit permission mask and no policy/evidence/completion history or lifecycle authority. Existing audit events do not bind a policy version or completion ID. Existing fixture flags and independent conflict snapshots must not be treated as the proposed workflow below.

## Decisions

1. Use immutable versioned policy definitions, explicit activation/retirement and a default-deny policy selection. Separate the software contract from owner-approved business criteria, evidence suitability and seller explanations. Do not invent a production reason catalog.
2. Bind an immutable completion to the exact case, seller revision, review-input revision, policy version, findings and independently authorized completing actor. A checkbox, sign-in, GET or direct `ReviewCompleted=true` setter cannot establish readiness. Completion is not a verification decision and never advances seller status/revision.
3. Recommend a distinct completing reviewer and approving reviewer for real approval. Neither may be a founder, submitter or related-business actor. This separation and its staffing consequences require owner acceptance before real activation; no one-person fallback is proposed. Rejection/suspension/reopen retain their named transitions and command permissions, with separately approved command-specific rationale requirements.
4. Separate enrollment/security administration from verification review/decisions and policy activation. Require independently authorized exact identities, least privilege, finite grant/coverage validity, MFA proof and audited revisions. Existing `Read|Decide|Suspend|Reopen` flags do not confer any lifecycle, policy or completion authority.
5. Re-evaluate current policy, inputs, authorization, conflicts, time and completion eligibility inside a common transaction/locking protocol before a new decision. Preserve immutable historical audit and original-actor/current-read replay. Do not retrofit a new catalog or expired completion onto an already committed operation.
6. Treat credential recovery/compromise as authority suspension and session invalidation, not a bypass. Bootstrap needs an externally approved accountable operator and independent second person, never self-enrollment or a web break-glass button.

The detailed [contract](../../security/review-policy-completion-reviewer-lifecycle.md), [planned RC acceptance matrix](../../testing/review-policy-completion-reviewer-lifecycle.md) and [operator checklist](../../deployment/review-policy-reviewer-lifecycle.md) define the proposed boundary. All RC cases are unexecuted. No existing AD/VA result closes them.

## Alternatives and consequences

Reject a mutable readiness checkbox: it cannot explain which facts were reviewed. Reject using seller verification revision alone: evidence/input or policy changes need not change seller status. Reject trusting JWT roles alone for lifecycle authority, auto-grants from email/login, reviewer self-approved conflicts and direct provider/database edits as a managed workflow. Reject putting evidence or enrollment secrets in the decision ledger/BFF intent.

The proposed model needs additional policy/input/completion/lifecycle records, immutable audit references, narrow database roles, independently approved bootstrap and coordinated updates to decision evaluation, intents and every review-input mutation. Existing receipt DTOs can remain minimal; a later implementation must pin immutable review bindings server-side and compare them at confirm. No schema/lock-order/privilege compatibility is inferred from this design. Existing fixture APIs remain fixture-only until those changes and their gates are separately delivered.

## Delivery and remaining decisions

Next recommended implementation: separately requested offline policy/input/completion eligibility and reviewer-lifecycle transition contracts with deterministic synthetic tests, no DI/routes/persistence/provider changes. Then separately request disposable persistence/concurrency/privilege tests, isolated APIs/BFF and complete generated lifecycle/review browser validation. Real criteria/evidence collection, enrollment and activation require the operator register to close first. Shared Admin stays disabled, production reasons empty, stores unpublished and Phase 1 open. Publication/release remains independent.
