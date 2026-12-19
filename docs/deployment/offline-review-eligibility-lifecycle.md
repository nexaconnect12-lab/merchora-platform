# Offline review eligibility and reviewer lifecycle

Scope: [ADR 0029](../architecture/decisions/0029-offline-review-eligibility-lifecycle.md). Pure application code and deterministic synthetic tests; no services need to be started or enrolled. These types are trusted internal snapshots, never HTTP DTOs, signed tokens or a way to call the existing fixture API with real criteria.

From the repository root using the pinned .NET SDK:

```powershell
dotnet build Merchora.slnx -c Release -m:1 -p:MSBuildEnableWorkloadResolver=false
dotnet test tests/Merchora.Tests/Merchora.Tests.csproj -c Release --no-build --filter "FullyQualifiedName~OfflineReview"
dotnet test tests/Merchora.Tests/Merchora.Tests.csproj -c Release --no-build --filter "Category!=Live&Category!=VerificationDatabase&Category!=AdminCommands"
```

Expect **79 new offline cases**, included in **233 deterministic .NET cases**, no skips. Build/test evidence is separate from actual provider/browser/PostgreSQL lifecycle proof. Existing command API and persistence/database regressions retain their own disposable runners and evidence. New tests run through the existing CI deterministic test command; no separate workflow/fixture activation is needed.

| Entry point | Result and required facts |
| --- | --- |
| `OfflineReviewPolicy` / `ReviewInputBundle` / `ReviewCompletionRequest` | Explicit bounded copied criteria/reasons/evidence/findings. Stable digests bind definition/bundle facts; no random ID allocation, current-clock reads or caller collection mutation. No source material, evidence URL or free-text policy is fetched. |
| `OfflineReviewTrust` | Exact configured profile against trusted authentication facts, independently scoped finite enrollment/current capability/conflict/human snapshots and explicit new signed capabilities. No JWT verification, role parsing or enrollment action. |
| `OfflineReviewEligibility.Complete` | Typed denial or immutable completion proposal. Requires exact expected binding, positive findings, suitable metadata and current Read|Complete authority/fresh MFA. No state/audit changes. |
| `CompletionState` / `Approve` | Missing/Effective/Stale/Expired/Withdrawn state; approval returns a typed denial or null eligibility error. It never applies a decision. Current completing authority and fresh distinct deciding actor are separate checks. |
| `OfflineReviewerLifecycle.Evaluate` | Typed denial or prior/next enrollment proposal with exact expected revision. Denial flags describe future disable/reconciliation effects; no work is scheduled. Scope/actor changes or re-enrollment cannot reuse an old independent review. |

Coverage includes the complete 42 enrollment-state/action combinations, copied immutable collections, canonical/UTC digests, changed bindings, >2^53 revisions, expiry/overflow, exact MFA tolerance, owner/submitter/related target conflicts, current revocation/generation changes, same-human alternate accounts, missing/unsuitable evidence/findings, pending enrollment without authority, denial without target cooperation and post-suspension MFA/review requirements. Snapshot `ToString()` methods redact private values. This is not inspection of actual sinks/browser storage or serialized API output.

Actual policy selection/approval, independent human and conflict review, evidence provenance/classification and signed authority must be established by later trusted adapters. This slice cannot prove the supplied facts are genuine. All reason names, subjects, human/scope IDs and numeric validity values in tests are synthetic. Positive completion only supports Satisfied findings; actual rejection/suspension/reopen rationale stays a separate reviewed policy requirement.

The [operator register](review-policy-reviewer-lifecycle.md) remains open. In particular, real distinct-human separation, criteria, evidence collection, lifetimes/retention and named operators are unapproved. Existing APIs, privilege roles and encrypted BFF intents remain on their prior fixture-only model; these classes are deliberately unregistered. Next: unregistered disposable PostgreSQL persistence/locking/audit/privilege proof after a separate request, followed by separately requested isolated runtime and complete real generated lifecycle/browser gates.
