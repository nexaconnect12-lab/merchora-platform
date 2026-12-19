# Pure v2 lifecycle and reconciliation contract validation

[ADR 0041](../architecture/decisions/0041-pure-v2-lifecycle-attestation-reconciliation.md) implements the first offline step of [ADR 0040](../architecture/decisions/0040-isolated-v2-lifecycle-broker-reconciliation-design.md). This is a deterministic local validation runbook, not a broker/worker/database activation procedure.

## Implemented surface

- [Lifecycle facts](../../services/platform/Merchora.Application/ReviewV2LifecycleFacts.cs): redacted session/source/containment/root/step records, explicit format-2 canonical source/session/lifecycle-authority pins, bounded purpose-specific MFA derivation and identity/MFA checks.
- [Lifecycle evaluator and ports](../../services/platform/Merchora.Application/OfflineReviewV2Lifecycle.cs): proposals through the unchanged transition policy; current security session/target/operation checks; v2 independent-review pin including typed decision permissions; exact original receipt classification; proof-checked consumption proposals and caller-transaction session/attestation interfaces.
- [Reconciliation contracts](../../services/platform/Merchora.Application/ReviewV2Reconciliation.cs): canonical deny-only target/idempotency binding, transaction/event/state-bound obligation proposals, affected-scope coverage, finite claim/deadline/backoff/probe counters, stale lease/root rejection, exact complete current-effect projection and conservative subject-wide recovery fence. A target with a changed binding must also have its own correct idempotency digest.
- [Legacy evaluator](../../services/platform/Merchora.Application/OfflineReviewerLifecycle.cs): the existing public signature and configured-profile checks remain; an assembly-private checked-time seam avoids rewriting candidate claims. No existing persistence adapter calls the new v2 evaluator or ports.

All facts are trusted internal snapshots. The identity source is not authenticated by a source ID; an opaque proof handle is not authority; a transaction ID/interface is not a real unit of work. Future adapters must authenticate and lock current normalized roots, session/source withdrawal epochs and root/consent mappings. Root logout/withdrawal must atomically invalidate unused steps. The independent-review pin is an additional future persistence requirement, not a backfill for old kind-3 history.

`TryDeriveMfa` proposes a step from a preverified root, never logs in, creates a random reference, obtains consent or enqueues a command. Consumption planning does not mark a reference consumed. Replay classification requires a previously loaded trusted reservation/current root scope and returns no database receipt payload. Denial obligation planning requires a successful v2 evaluation with the caller transaction's exact operation/digest and event/target/generation/next revision. An authorized local denial with an unrepresentable broader effect yields a Blocked obligation, not permission expansion.

Reconciliation functions propose immutable snapshots for a later CAS adapter. Claim is not actual I/O; callers must supply fresh lease tokens, preserve counters and implement atomic claim/settle ownership. `postconditionVerified`, `deliveryQuiescent`, complete required-target/subject projections and scope sets are independently established trusted inputs. HTTP success, favorable probes, timeouts, lease expiry or a Succeeded label cannot synthesize quiescence. Blocked work cannot auto-reopen; no enable/reset/grant effect exists. Generation-conditional provider isolation remains separately reviewed work, not an implicit alternative in these pure quiescence checks.

## Executed local gate

From the repository root:

```powershell
dotnet build Merchora.slnx -c Release --no-restore --verbosity quiet
dotnet test tests/Merchora.Tests/Merchora.Tests.csproj -c Release --no-build --filter 'Category!=Live' --verbosity quiet
```

Release build: zero warnings/errors. Deterministic suite: **430 passed, zero failed/skipped**, including **71 new lifecycle/reconciliation cases**. New tests cover all 42 state/action pairs; wrong purpose/issuer/scope/human/session/epoch/reference/operation pins; independent source/candidate facts; expiry/lock-wait clock inputs; post-denial and stored-MFA ordering; same-root independent operator steps; replacement references; stale reviewed grants/typed permissions; active transaction binding; current-authorized replay and redacted diagnostics. Independent session/source SHA-256 vectors and existing business golden vectors pass.

Reconciliation tests cover exact effect target/idempotency syntax and bindings, shared-scope refusal, immutable obligation/claim proposals, stale generation/plan/lease settlement, timeout-to-Unknown, finite retry/backoff/probe exhaustion, favorable-probe versus quiescence, missing/duplicate/wrong-denial required targets, local effect still pending, and incomplete subject-wide recovery fences. Synthetic tests do not create workers or demonstrate multi-process CAS.

No Live PostgreSQL, browser/Keycloak/TLS/YARP or provider-management/worker scenario was run for this pure application slice. No dependency, model/migration, runtime DI/route, shared provider/client/role or production reason configuration changed. Current security/attestation settings still reject activation; shared Admin remains disabled with zero clients. No environment blocker remains for the local gate.

Static review covers all 24 changed files (six application/test C# files and 18 Markdown files), 331 resolving relative Markdown links, unchanged LBI-01–24/VRI-01–20 IDs, no new API/infrastructure references or registrations, credential-pattern scanning and whitespace. Shared disabled Admin/empty production reasons and security/attestation startup rejection remain intact. No generated output or credential is included.

## Acceptance and next gate

Partial synthetic evidence refines LBI-04/05/09/10/13/16–19/22/23 in the [24-case matrix](../testing/isolated-v2-lifecycle-broker-reconciliation.md); every full LBI and VRI row remains open. Actual transaction rollback/locking/privileges, source enrollment/withdrawal integration, reference uniqueness, durable proof consumption/outbox/review pins, candidate callbacks, BFF sessions/confirmation, owned provider postconditions and multi-instance invalidation remain unexecuted.

Next request: unregistered disposable PostgreSQL lifecycle receipt/review-pin, session/source/root/step/consumption and denial-outbox/containment persistence with exact replay, migration/downgrade, concurrency, rollback and privilege tests. Do not register services or enable clients/security/broker/worker flags in that persistence slice. Phase 1 remains open.
