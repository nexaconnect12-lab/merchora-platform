# Isolated v2 decision BFF execution

Delivered under [ADR 0039](../architecture/decisions/0039-isolated-v2-decision-bff-intents.md), following `23af963`. Backend [decision/cutover contracts](../security/v2-decision-cutover.md) and [API gate](isolated-v2-decisions.md) remain unchanged. Use only fresh owned generated fixtures and synthetic criteria.

## Build and run

```powershell
npm --prefix apps/review-web run check
npm --prefix apps/review-web test
npm --prefix apps/review-web run build
npm --prefix apps/review-web audit --omit=dev --audit-level=high
dotnet build Merchora.slnx -c Release --no-restore -m:1 -p:MSBuildEnableWorkloadResolver=false --verbosity quiet
dotnet test tests/Merchora.Tests/Merchora.Tests.csproj -c Release --no-build --filter 'Category!=Live' --verbosity quiet
node scripts/test-review-v2-reads.mjs --no-build
node apps/seller-web/tests/run-review-v2-network.mjs --decision-bff
node apps/seller-web/tests/run-review-v2-network.mjs --completions
node apps/seller-web/tests/run-review-v2-network.mjs --bff
```

Install existing Seller test dependencies/Chromium and start Docker first. Run BFF modes sequentially after building. Each runner creates new labeled provider/PostgreSQL resources, private marker-owned PKI/session files and tracked child processes. Process-scoped CA/browser SPKI trust never installs host trust. No shared `.env`, client/database/provider mutation or actual reviewer is used. Private fixture-owner controls are stdin actions, never product endpoints. Cleanup failures fail the gate.

## Gates and transport

The existing isolated Review origin/issuer/client/key/database profile is required. `REVIEW_WEB_DECISIONS` is absent/0 by default; only exact `1` enables this workflow. It does not enable the independent backend decision gate, provision managed roots/grants or activate a shared scope. `REVIEW_WEB_COMPLETIONS` is independent. Old `REVIEW_WEB_COMMANDS=1` remains invalid. Signed exact business command capabilities are encrypted in the session; current API checks remain authoritative.

Decision mode uses only the existing three GET resources plus one exact `POST /api/admin/v2/seller-verifications/{sellerId}/cases/{caseId}/decisions`. There are no caller URLs, queries, scope/tenant/actor overrides, legacy/security routes, cookie forwarding, latest lookup or automatic completion creation. Requests use the server-held bearer, no-store, redirect denial and five-second bounds. Closed streamed response limits and strict UTF-8/duplicate/field/target/Int64/UTC checks apply. Decision receipt kind and expected next revision are validated separately from completion receipts.

## User workflow

1. Sign in deliberately with genuine MFA. Supply known seller/case/completion references through the existing workspace form. A case alone cannot select a completion for Approve.
2. Open the known completion. Effective state, current exact binding and an offered synthetic approval reason must agree. Explicitly select that completion/command/reason using the unchecked selection box. Nonapproval transitions select an offered current-case option with no completion.
3. Prepare saves an encrypted preview without an API write. Review original command/reason/status, all seven pins, operation and selected completion. A digest/CSRF mismatch or changed displayed selection fails preparation. An existing unresolved case intent keeps its original facts until explicitly discarded.
4. Check the separate confirmation and submit. Reload, saved links, callback and session restoration never dispatch. Current case and exact selected completion are reread, then the API locks and authorizes the transaction.
5. A Recorded intent displays original revision/time, independently of current state. Check original decision receipt is read-only at the API and works after new command permission is removed while current Read remains.
6. For Uncertain, explicitly check the original receipt or confirm Retry identical decision. A missing receipt does not establish failure. Retry reads the receipt first; only an unchanged eligible selection can dispatch the original body/operation again. Conflicts retain original facts for current comparison and explicit discard/new preparation. Discard does not cancel an in-flight API transaction or delete its receipt; retain the displayed operation reference if later inspection is needed.

Current API 401/403 removes local sessions/intents; expired/denied POSTs use a 303 return to the sign-in GET. Target loss clears inaccessible saved data. A missing selected completion after a current authorized case read becomes a conflict instead of erasing/replacing the original selection. A fresh sign-in never migrates old private intents into a new session.

## Storage and verification

The [decision store](../../apps/review-web/lib/decision-intent-store.ts), [workflow](../../apps/review-web/lib/decision-workflow.ts), [transport](../../apps/review-web/lib/decision-api.ts) and [contracts](../../apps/review-web/lib/decision-contracts.ts) are separate from completion/legacy families. The independent AES-GCM derivation/AAD binds hashed owner/handle and phase/expiry/version. Limits are 20/session, 100 per family, at most five minutes/session lifetime and a 15-second send lease. Session deletion triggers remove rows; wrong keys, tampering, stale CAS or expired leases fail closed. SQLite restart and independent connections are tested; no distributed-session guarantee is claimed.

Local Review type check/production build/zero-vulnerability production audit and **37 Review + 42 Seller/fixture + 29 Admin Node cases (108 total)** pass. Sixteen new decision cases cover explicit known binding, invalid completion states/null/transition/reason, >2^53 exact revision, receipt family/privacy, single-winner leases, ciphertext restart/tamper/key/capacity/session handling, no rebase and committed/missing receipt recovery. **359 deterministic .NET** and the existing **23 disposable PostgreSQL v2 API/fence cases** pass with no skips; EF reports no model changes. Backend schema/API, shared session primitive and dependencies are unchanged.

The genuine decision browser gate passes **14 BFF phases plus eight network phases**. Its original read/session phases remain, with five added decision phases: explicit completion/selection/CSRF/confirmation and actual Next restart; original receipt after current Decide removal; actual policy-selection conflict and explicit discard; committed response loss/restart/receipt-first recovery without a second POST; and all five edges including stale reopened completion, missing-receipt identical-body retry and concurrent duplicate confirmation. A prepared unresolved intent is then removed on current authority loss, with saved-cookie/URL replay denied. Read-only completers see no decision preparation. Browser HTML/storage and encrypted files are checked for credential/token/private-marker leakage; minimal current/original facts remain distinct.

The owned TLS edge can either drop an actual committed response or return 503 without forwarding one attempt. A missing receipt remains Uncertain; explicit identical retry is checked with an in-memory request-body digest and exact database counters. Digests/private bindings are not logged. Only fixed phase/status diagnostics are emitted. All five genuine decisions have exact scope/actor/kind/target and status/revision effects; unrelated business/review snapshots and readiness/publication are preserved. No fault-control HTTP endpoint exists. The accelerated scenario is paced across the unchanged API rate window rather than raising the limit.

The separate completion-only and read-only gates retain 13/seven and nine/seven BFF/network phases respectively. CI adds `--decision-bff` with a 55-minute MFA job ceiling; hosted success is not claimed. A first browser attempt timed out in the final transition/retry group; rate-window pacing and fixed-status diagnostics were added before the passing run, without weakening application authorization or limits.

Remaining gates: actual criteria/evidence/human enrollment and approval; security-purpose lifecycle/candidate broker/proof/supplier/outbox integration; production key custody/rotation/retention, backup/restore, distributed/OS-hard-kill recovery and shared multi-host credential/session cutover. Legacy genuine command-browser, physical/native devices and releases were not rerun here. Phase 1 and every full [VRI acceptance row](../testing/versioned-review-lifecycle-api.md) remain open. No actual shared activation, real decisions or publication follows from generated fixture success.
