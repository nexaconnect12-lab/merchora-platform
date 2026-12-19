# Isolated v2 decision integration validation

Subsequent owner amendment: [ADR 0039](../architecture/decisions/0039-isolated-v2-decision-bff-intents.md) adds separately gated decision BFF intents; see its [runbook](isolated-v2-decision-bff.md). Backend/schema/cutover gates below remain unchanged. Historical counts and UI exclusions below describe ADR 0038 at delivery.

Delivered under [ADR 0038](../architecture/decisions/0038-isolated-v2-decisions-and-cutover-fences.md), following `c2a2650`. Read the [authority and cutover contract](../security/v2-decision-cutover.md). Run only against generated owned fixtures; never point these tools at a shared database or real reviewer.

## Build and execute

```powershell
dotnet build Merchora.slnx -c Release --no-restore -m:1 -p:MSBuildEnableWorkloadResolver=false --verbosity quiet
dotnet test tests/Merchora.Tests/Merchora.Tests.csproj -c Release --no-build --filter 'Category!=Live' --verbosity quiet
dotnet ef migrations has-pending-model-changes --project services/platform/Merchora.Infrastructure --configuration Release --no-build
node scripts/test-review-v2-reads.mjs --no-build
node scripts/test-review-persistence.mjs --v2 --no-build
node scripts/test-review-persistence.mjs --no-build
node scripts/test-admin-commands.mjs --no-build
node scripts/test-verification-database.mjs --no-build
node apps/seller-web/tests/run-review-v2-network.mjs --decisions
node apps/seller-web/tests/run-review-v2-network.mjs --completions
```

Docker and existing Seller Playwright Chromium are prerequisites. Completion BFF mode reuses the unchanged production Review build from ADR 0037; build it first if absent. Fixture resources have generated names, private marker-owned PKI/session directories, labels and tracked child processes. Scoped process CA/browser SPKI trust is used; no host trust installation, shared `.env` or shared provider/client/database mutation occurs. Owner controls are private stdin, never HTTP product endpoints.

The new additive `20261217063036_ReviewV2DecisionIntegration` migration creates managed markers, case-specific decision grants, immutable versioned decision receipts, unique seller/revision history, parent/transition/atomicity checks and legacy ledger fences. It also adds an SQL-only non-authorizing completion lock marker and extends global operation kind to 4. Apply/provision only inside the runner's fresh disposable schemas. Empty Down/up preserves prior completion/legacy data; populated roots/grants/receipts refuse downgrade. Nothing migrates at API startup.

## Independent profile

`ReviewV2:ReadEnabled` still requires the generated VerificationTesting identity/scope/SELECT-only Reader profile. `ReviewV2:DecisionEnabled=true` additionally requires `ConnectionStrings:ReviewV2Decisions`: exact same loopback high port, `admin_disposable`, `review_it_<fixture-id>`, `review_decision_<fixture-id>` and generated 64-hex password, with no owner/fallback/error-detail credentials. Actual least privileges and an existing managed case in the scope are checked at startup. A connection without its flag, missing root, mixed legacy/security settings or unsafe grants fails closed. The flag does not create a managed marker or perform a cutover.

The writer selects only authorized projection dependencies, inserts only operation/audit/decision receipt rows, updates only seller verification status/revision and non-authorizing lock columns, and cannot mint references/criteria, edit grants or markers, read audit/private settings, write legacy events or run DDL. Completion's role stays separate; the ordinary reader remains SELECT-only. Shared Admin remains disabled with zero clients and production reasons empty. Every fixture criterion/reason is explicitly synthetic.

`POST /api/admin/v2/seller-verifications/{sellerId}/cases/{caseId}/decisions` uses the existing closed v2 parser: 8 KiB streamed UTF-8, exact media/route/no-query rules, contractVersion 2, operation ID, all seven decimal-string/digest binding fields, command, reason and explicit completion ID for Approve (null otherwise). Caller actor/scope/tenant/assurance cannot be supplied. Signed full-MFA business roles intersect current authority and the exact separately stored case permission. Minimal responses and known-operation GET return the Decision wrapper with original revision/time. They do not include audit, human mappings, credentials or evidence contents.

## Executed evidence

Release build passes with zero warnings/errors; **359 deterministic .NET**, **61 PostgreSQL** (23 v2 read/completion/decision API cases, ten v2 persistence, 12 review persistence, eight legacy command API, eight legacy persistence/read) and **92 Node** (42 Seller/fixture, 29 Admin, 21 Review) cases pass without skips. EF reports no pending model changes. Node tests cover the exact decision-only generated role additions and preserve ordinary read/completion/security/candidate purposes.

Fourteen new API/PostgreSQL cases augment the previous nine: all five edges and reopening staleness; signed/current grants and independent humans; completing authority/input/binding invalidation; concurrent exact replay and retirement/current-Read loss; audit and receipt failure rollback plus raw managed-status denial; separate Suspend/Reopen permission/generation checks; actual legacy application/ledger fences and owner credential revocation; observed authority-lock revocation; overgrant/populated downgrade denial; original legacy history/cross-format operation collision; invalid history-root rejection; empty Down/up and explicit role provisioning; competing expected-revision winner; and observed completion-row withdrawal reload. Complete snapshots track unrelated business/review tables. Generated decisions change only expected verification status/revision and append history; readiness stays unchanged and stores remain Unpublished.

The genuine decision mode passes **eight network phases** with real generated Keycloak 26.4.7 password/TOTP/PKCE/nonce/signatures, Chromium 159.0.8154.6, scoped TLS, .NET 10.0.11/Kestrel, YARP 2.3.0 and PostgreSQL 17.7. It rejects other purpose/ID tokens, executes all five decision edges, checks exact concurrent replay, current Decide removal/original receipt, changed bindings and stale reopened completion. A successful Suspend response is dropped at the TLS edge after actual commit; direct identical replay recovers the original receipt without another decision. Exact effect counts, original actor/scope/kind/target, status/revision and unrelated table snapshots are checked between explicit owner controls. Credentials/private markers are absent from responses/browser storage/diagnostics; owned cleanup passes.

The independent decision-disabled completion mode also passes its **13 BFF plus seven network phases** against the additive schema, including its original read/session gates, explicit confirmation, restart and committed-response-loss recovery. Its existing production Next build is reused unchanged; no decision BFF/browser-confirmation/intent result is claimed. Standalone read-only BFF and legacy genuine MFA/command-browser gates were not rerun in this slice. CI preserves those gates and adds `--decisions` with a 45-minute MFA job ceiling; hosted success is not claimed.

Remaining gates include actual policy/evidence/human approval, decision BFF intents, authenticated legacy receipt projection, lifecycle/security/proof/supplier/outbox integration, production retention/key custody/rotation/backup/recovery and shared multi-host drain/credential/session cutover. Application fences do not prevent raw SQL reads with retained old credentials. No real activation, publication, native/physical-device or release claim follows. Phase 1 and every full [VRI row](../testing/versioned-review-lifecycle-api.md) remain open.
