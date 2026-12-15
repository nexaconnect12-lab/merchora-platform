# ADR 0018: Pure verification decision policy

Accepted 2026-12-15 for the owner's next implementation slice after [ADR 0017](0017-isolated-seller-verification-administration.md). This implements the offline policy gate only.

## Decision

Keep the existing four persisted `SellerVerificationStatus` values and `SellerProfile` constructor/setters unchanged. `SellerVerificationTransitions` defines only the five named edges from the [design contract](../../security/seller-verification-administration.md); invalid status/command pairs have no target. It does not apply a decision.

The Application-layer `VerificationDecisionPolicy` accepts an explicit clock instant and internal trusted-input snapshots for authentication, current reviewer grant, reviewed conflict declaration and eligible target case. It requires distinct exact HTTPS realm issuers, exact audience/client, human-browser/unambiguous authentication facts, the reviewed assurance value, bounded token/authentication times, read plus command-specific permission on both client and database sides, independently reviewed current conflict coverage, no linked founder/submitter/related-seller conflict, matching target/case/revision and a supported command-bound reason. Approval additionally requires completed review. Missing/corrupt facts and revision overflow fail closed.

The evaluator is synchronous and side-effect free. Success returns a proposal with operation/actor/target binding, old/new state and revision, reason, UTC decision/authentication time and grant/declaration revision. It does not update the seller or produce a persisted audit event. Re-evaluating identical snapshots yields the same proposal; this is not transactional idempotence or proof a command committed.

The immutable reason catalog is empty by default. Tests configure synthetic `fixture_*` codes only. Codes are exact lowercase ASCII identifiers of at most 64 characters, mapped to one known command; duplicate/invalid entries fail construction. The owner-reviewed production reason catalog, evidence checklist and legal/business suitability remain unspecified. Identity values are exact issuer+subject keys, not emails. Snapshot/proposal string representations omit identity, target and reason data.

## Trust and persistence boundary

These public .NET records/classes are internal use-case inputs, not HTTP DTOs, JWT validators, grants or attestations. Constructing an authentication snapshot cannot prove MFA. No API/controller/DI registration or database model references the policy. No provider template, default issuer, accepted token scheme or existing authorization behavior changes.

Future adapters must authenticate and validate unique claims against a real pinned provider, derive actor/time/permissions server-side and load current database facts. Future writes must re-evaluate inside the documented transaction with current locks and atomically persist revision/ledger effects. A previously returned proposal cannot authorize a later write by itself. Conflict declarations freeze copies of public-profile/related-seller sets; reviewed links still cannot detect undeclared human aliases. Revocation is demonstrated by re-evaluation of current snapshots, not a live revocation feed.

## Validation and next gate

The deterministic suite covers all 16 existing state/command pairs (five successes), unknown enums/reasons, default-deny catalogs, exact issuer/client/actor boundaries, permissions and revocation, conflict coverage/owner/submitter/related-business denial, missing/stale/future assurance with exact clock-tolerance edges, target/revision/overflow handling, non-mutation and private string representations. See [acceptance mapping](../../testing/seller-verification-administration.md).

No real MFA, token parsing, PostgreSQL decision concurrency/idempotence/audit privileges, reviewer management or admin activation is established by these tests. Next implement separately authorized disposable PostgreSQL persistence for revisions, operation-bound receipts and atomic append-only audit/current grant/conflict checks. API/BFF, production reason criteria and real admin activation remain later gates; stores stay unpublished.
