# Offline source admission and withdrawal contracts

[ADR 0048](../architecture/decisions/0048-offline-source-admission-withdrawal.md) implements S1 of the [source delivery plan](identity-source-consent-admission.md). These are pure application evaluators; there is no service to start, flag to enable, migration to apply or source credential to provision. No actual identity/consent evidence is collected.

## Run the checks

```text
dotnet build Merchora.slnx -c Release --no-restore --verbosity quiet
dotnet test tests/Merchora.Tests -c Release --no-build --filter FullyQualifiedName~OfflineSourceAdmissionTests --verbosity quiet
dotnet test tests/Merchora.Tests -c Release --no-build --filter "Category!=Live" --verbosity quiet
dotnet ef migrations has-pending-model-changes --project services/platform/Merchora.Infrastructure --configuration Release --no-build
```

Executed locally: Release build zero warnings/errors; 93 new synthetic cases within 551 deterministic cases passed, zero skips; EF model unchanged. No database/provider/browser/runtime invalidation checks were run for this application-only slice. Earlier ADR 0046 runtime evidence retains its earlier scope.

## Trusted inputs and proposal boundaries

- `SourceAdmissionRules.Enroll` validates supplied external bootstrap approval and fresh source snapshot shape/ceilings. It cannot establish who approved a source or create a service/grant.
- `OfflineSourceAdmission.Admit` checks exact identity/consent/acquisition/service/policy bindings and returns the bundle, dependency snapshots and audit/one-shot/event-reservation obligations. Future acquisition ports must verify actual signatures, private service identity, candidate consent/MFA, provenance and authenticated independent operator. A supplied digest/Deliberate flag is not that evidence.
- `SourceEventReplay.Classify` compares a supplied source-event head: Missing means an explicitly established absence, Unavailable denies, and changed/superseded events conflict. Compare only after current source authorization and reserve under the same future transaction. The classifier does not prove that a head was read atomically or that no competing admission exists.
- `SourceDependencyGuard.Evaluate` checks bounded current roots for every supplied target/use set. Callers must combine eligibility with existing current authentication/capability/conflict checks and enumerate all actor/completer/proposer/reviewer/source participants. This function does not discover omitted paths or establish fresh reads/locks, database tombstones or BFF invalidation.
- `OfflineSourceWithdrawal.Propose` returns only a tentative receipt/tombstone and seven mandatory transaction obligations. Source self-withdrawal needs current normalized source and credential snapshots. Candidate denial is bound to its exact consent owner; independent incident denial needs current permit/scope and caller dependencies. The cohort/index digest is a trusted snapshot; actual completeness, bounded materialization and provider coverage remain unproved. No target grant, Seller state, session or external account is mutated.

Initial bounds: 32 scopes/issuers per source; six unique defined lifecycle action-use codes; acquisition at most 120 seconds; assertion/underlying identity observation/consent authentication at most five minutes, with no future times or expiry grace. Admitted eligibility ends at the earliest assertion/source/policy deadline and cannot be extended by a current projection. Required dependency input is 1–32 unique participant targets, 4–6 unique roots per target and at most 256 current snapshots; graphs must be closed, connected and acyclic. Withdrawal permits/cutoffs are finite, exact cohort scopes are required, and revision/epoch increments refuse overflow. These are synthetic profile bounds, not production policy or transport/body-size enforcement.

Facts use `ImmutableArray` values, retain no tokens/passwords/evidence bodies and have sealed redacted `ToString`. They are private snapshots, not HTTP DTOs or log payloads. Canonical bindings use domain-specific formats; no shipped v2 type/mask/digest is reinterpreted. Source generations 17/19 and reviewer generation 4 in tests explicitly exercise that separation. Real source suitability, same-human mappings and policy text/retention approval are external owner artifacts.

## Remaining work

All proposed audit/receipt/tombstone/epoch/reservation/fence/manifest/outbox writes must eventually commit atomically in S2, with old-source/current-guard locks, monotonic restore state, immutable history, exact uniqueness and no owner fallback. No result here proves those properties. Replayed outcomes must not repeat writes/consumption. Persistence must resolve current heads/roots and reject mismatched snapshot projections, rather than accepting a caller's serialized proposal.

Next recommended slice is unregistered disposable PostgreSQL persistence with narrow runtime roles and exact replay, concurrency, lock-wait, rollback, migration and privilege tests. S3 private signature/consent acquisition, S4 all-path integration/cutover, S5 genuine workflow and S6 external acknowledgment/quiescence/operator activation remain separate. Existing security BFF BindIdentity remains unavailable; Phase 1 Seller acceptance is unchanged.
