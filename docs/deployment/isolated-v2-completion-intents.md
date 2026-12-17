# Isolated v2 completion and intent validation

Subsequent owner amendment: [ADR 0038](../architecture/decisions/0038-isolated-v2-decisions-and-cutover-fences.md) adds separately gated decision integration and an additive disposable migration; see its [runbook](isolated-v2-decisions.md). Completion mode remains independent and does not register decision writers. Historical counts and schema boundaries below describe ADR 0037 at delivery.

Implemented under [ADR 0037](../architecture/decisions/0037-isolated-v2-completion-intents.md), following `fc68776`. This is generated synthetic fixture evidence, not approval of real policy or business verification. Preserve the independent [read BFF gate](isolated-v2-review-bff.md).

Build the .NET solution and production Review app, install the existing Seller test Chromium dependency, and start Docker. Run:

```powershell
npm --prefix apps/review-web run check
npm --prefix apps/review-web test
npm --prefix apps/review-web run build
npm --prefix apps/review-web audit --omit=dev --audit-level=high
dotnet build Merchora.slnx -c Release --no-restore -m:1 -p:MSBuildEnableWorkloadResolver=false --verbosity quiet
dotnet test tests/Merchora.Tests/Merchora.Tests.csproj -c Release --no-build --filter 'Category!=Live' --verbosity quiet
node scripts/test-review-v2-reads.mjs --no-build
node scripts/test-review-persistence.mjs --v2 --no-build
node apps/seller-web/tests/run-review-v2-network.mjs --completions
node apps/seller-web/tests/run-review-v2-network.mjs --bff
```

The runner creates only fresh labeled PostgreSQL/Keycloak resources, generated identities/roots, private marker-owned PKI/session files and tracked child processes. CA trust is scoped to those processes; browser SPKI trust is scoped to the fixture. No shared `.env`, host trust, provider/client/database changes or real identities are used. The generated business user gains signed `review.complete` only in completion mode. Other purpose profiles and the ordinary read-only fixture stay unchanged.

The API requires its existing read profile plus `ReviewV2:CompletionEnabled=true` and `ConnectionStrings:ReviewV2Completion` matching the reader's exact loopback port/database/schema and `review_completion_<fixture-id>` role with a generated 64-hex password. Actual least privileges are checked. A writer connection without the flag rejects startup. Unsafe/missing/mixed profiles reject. The BFF independently requires `REVIEW_WEB_COMPLETIONS=1` under the existing isolated Review settings. No business database credential enters Next. Defaults remain off; `REVIEW_WEB_COMMANDS` remains absent/0.

The closed API adds only `POST /api/admin/v2/seller-verifications/{sellerId}/cases/{caseId}/completions`. The [parser](../../services/platform/Merchora.Application/ReviewV2Wire.cs) and [host](../../services/platform/Merchora.Api/ReviewV2Host.cs) enforce exact route/body/media/size and minimal validated results. The [completion transport](../../apps/review-web/lib/completion-api.ts), [workflow](../../apps/review-web/lib/completion-workflow.ts) and [intent store](../../apps/review-web/lib/intent-store.ts) preserve purpose, target, all seven bindings, both generated IDs, positive criteria and public references. Browser inputs cannot supply actor, tenant, scope, assurance or provenance facts.

Use a known current case, select every synthetic finding, and choose Prepare. Preview every original binding and reference, then deliberately check confirmation and submit. Workspace saved-intent links restore the encrypted preview after a process restart. Opening/reloading never submits. For uncertainty, explicitly Check original receipt or confirm Retry identical completion. A missing receipt never establishes failure; retry checks receipt first and preserves the same IDs/body. Conflicts require comparing the saved intent with current case values and explicitly discarding it before new preparation. Discard does not cancel an API transaction or delete its receipt. Current eligibility and original receipt facts remain separate. Session end/expiry removes or expires local intents; copy the displayed operation reference before deliberate discard if later receipt inspection is needed.

Executed local evidence: Release build zero warnings/errors; **350 deterministic .NET**, **nine API/PostgreSQL**, **ten v2 persistence** and **21 Review Node** tests pass with no skips; Review type check/production build and production dependency audit (zero vulnerabilities) pass. Existing fixture/legacy Node suites and PostgreSQL regressions are recorded in the [implementation status](../IMPLEMENTATION_STATUS.md). Genuine completion mode passes **13 BFF phases plus seven underlying network phases**, including the original nine read/session phases and four added completion phases:

1. Display-bound findings, no preparation/reload write, cross-Origin/CSRF/missing-confirm denial, actual Next restart and one explicitly confirmed completion.
2. Original receipt remains readable after current Complete removal; no second submission.
3. Actual owner-controlled policy-selection revision change causes an immutable conflict before POST; missing original receipt preserves it, with explicit discard and restoration.
4. The TLS edge drops a successful API response after actual database commit. BFF remains Uncertain across Next restart. Explicit receipt-first retry recovers Recorded with no second completion POST.

The fixture checks exact completion/reservation/audit/receipt counts, correct generated actor/scope/kind/target and unchanged snapshots of all other business/review tables. Owner fault controls are private stdin actions and independently baselined, never HTTP product endpoints. Credentials/tokens/private marker are absent from browser HTML/storage; local files contain encrypted intents/sessions. Only tracked processes, correctly labeled containers and marker/path-verified artifacts are removed. CI runs the separate completion mode; hosted success is not claimed.

Limitations: criteria and evidence references are synthetic metadata; no genuine evidence supplier, real human enrollment, attestation consumption, v2 decisions/lifecycle, legacy fencing, outbox/worker or actual activation. Production key custody/rotation, retention, backup/restore, OS-hard-kill recovery, physical devices and release validation remain open. Next process restart and injected committed-response loss are narrower executed claims. No migration/model changes are required. Phase 1 remains open; all full [VRI acceptance rows](../testing/versioned-review-lifecycle-api.md) remain open.
