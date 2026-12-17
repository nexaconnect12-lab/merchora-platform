# Development guide

For the unregistered v2 lifecycle storage gate, follow [ADR 0042](architecture/decisions/0042-disposable-v2-lifecycle-persistence.md) and the [runbook](deployment/v2-lifecycle-persistence.md). Build Release, check EF model consistency, run Category!=Live and `node scripts/test-review-persistence.mjs --lifecycle --no-build`, plus the named persistence/API regressions. This provisions only fresh owned Docker PostgreSQL fixtures. Source facts/provider evidence remain synthetic; no API/broker/worker activation follows.

The current pure lifecycle slice is [ADR 0041](architecture/decisions/0041-pure-v2-lifecycle-attestation-reconciliation.md); use the [offline validation runbook](deployment/pure-v2-lifecycle-contracts.md). Build Release and run Category!=Live. Trusted facts/transaction tokens are not signatures or atomic persistence. Next is separately requested unregistered disposable lifecycle/proof/session/review-pin/outbox persistence, with no runtime activation.

The next security integration is specified in [ADR 0040](architecture/decisions/0040-isolated-v2-lifecycle-broker-reconciliation-design.md), its [contract](security/isolated-v2-lifecycle-broker-reconciliation.md), [24 planned acceptance cases](testing/isolated-v2-lifecycle-broker-reconciliation.md) and [delivery gates](deployment/isolated-v2-lifecycle-broker-reconciliation.md). This slice changes docs only. Start with separately requested pure target-attestation/session/transaction-binding/reconciliation contracts and deterministic tests; no security flag, migration, broker, worker or provider action is authorized by the design.

For generated decision BFF validation, follow [ADR 0039](architecture/decisions/0039-isolated-v2-decision-bff-intents.md) and the [runbook](deployment/isolated-v2-decision-bff.md). Build Review/.NET, then run --decision-bff, --completions and --bff modes sequentially with the genuine v2 network runner. REVIEW_WEB_DECISIONS independently enables only the exact decision POST and separate encrypted intents; unset it for read/completion-only profiles. Never target shared data or treat fixture booleans as cutover approval.

For generated v2 decisions, follow [ADR 0038](architecture/decisions/0038-isolated-v2-decisions-and-cutover-fences.md), the [execution runbook](deployment/isolated-v2-decisions.md) and [cutover contract](security/v2-decision-cutover.md). Run the expanded disposable API suite and `node apps/seller-web/tests/run-review-v2-network.mjs --decisions` after building .NET. Only owned fixtures may receive migrations, roots/grants and synthetic decisions. The separate API flag does not activate or cut over shared data; decision BFF intents remain the next slice.

For generated v2 completion validation, follow [ADR 0037](architecture/decisions/0037-isolated-v2-completion-intents.md) and the [runbook](deployment/isolated-v2-completion-intents.md). Build Review/.NET, then run `node apps/seller-web/tests/run-review-v2-network.mjs --completions`. Keep `--bff` as the independent read-only gate. Both API and BFF completion switches default off; only owned generated resources and synthetic criteria are authorized. Existing historical entries below retain their slice boundaries.

For the isolated BFF workflow, build/test Admin and run `node apps/seller-web/tests/run-admin-command-bff.mjs` using the [runbook](deployment/admin-command-bff-isolated.md). This production-Next/Chromium gate uses a controlled HTTPS API and direct synthetic session setup; keep it distinct from real sign-in/SQL/gateway command evidence. `ADMIN_WEB_COMMANDS=1` also requires the exact generated `ADMIN_COMMAND_FIXTURE_ID`; leave it unset for normal read-only tests. Do not point the intent table at Seller/business data or copy fixture secrets into shared configuration.

Use [the isolated command API runbook](deployment/admin-command-api-isolated.md) and `node scripts/test-admin-commands.mjs --no-build` after building .NET. It provisions new owned PostgreSQL fixtures/three roles and runs actual API pipeline tests with synthetic signed JWTs. It never targets shared databases or enables BFF commands. The read/MFA/network gates remain separate evidence; command-browser integration and real activation still require later work.

The next Admin write workflow is specified, not implemented, in [ADR 0024](architecture/decisions/0024-admin-decision-workflow-design.md), its [contract](security/admin-decision-workflow.md) and [planned acceptance](testing/admin-decision-workflow.md). Do not add command routes/DI, broaden the read-only allowlist/role, invent production reasons or treat read-gate evidence as approval to activate writes. The recommended following request is isolated command/context/receipt API implementation with generated PostgreSQL fixtures and synthetic reasons only; BFF intent/forms follow separately.

For disposable PostgreSQL-backed Admin validation, use [the full-stack operations runbook](deployment/admin-postgres-operations.md): `node apps/seller-web/tests/run-admin-mfa.mjs --bff --postgres` and `node apps/seller-web/tests/run-admin-fixture-operations.mjs`. This provisions only new labeled containers/generated schemas/readers; it accepts no shared database profile. Build before starting tests, run BFF modes sequentially and never upload private fixture artifacts.

Admin web is a separate isolated Next.js app in `apps/admin-web`; it is unavailable by default and accepts only the generated localhost test profile. Follow [the Admin BFF runbook](deployment/admin-bff-isolated.md) for its build, independent encrypted sessions and real Kestrel/YARP/browser gate. `packages/web-session` contains only the shared low-level encrypted store; do not share app keys/databases/cookies or point this fixture at main realms. Decisions and real activation remain separate.

Seller mobile is a separate Flutter Android/iOS application in `apps/seller-mobile`. Follow the pinned toolchain, public-only deployment defines and native validation gates in [its local runbook](deployment/seller-mobile-local.md). Project-local SDKs/caches/builds stay ignored; platform credentials are never committed. See [ADR 0010](architecture/decisions/0010-seller-mobile-native-sessions.md) for PKCE, secure sessions and read-only discovery boundaries.

Prerequisites: .NET SDK 10.0.400, Node 24.19.0/npm for seller web, Git and Docker Desktop Linux engine. Flutter is not yet required. Use the existing `feature/product-studio-foundation` branch. Preserve local work. The owner has authorized a commit and normal GitHub push after each completed implementation slice; merging requires separate authorization. See [seller web local setup](deployment/seller-web-local.md) for exact callbacks, private settings and startup.

For each slice, run relevant checks, update affected documentation/status, review the diff and staged files for secrets and unrelated changes, then commit only the slice with a clear scoped message. Push to the matching feature branch and verify the remote commit matches the local commit. Report the commit and push outcome. Never force-push, rewrite history or push directly to main. If delivery is blocked, preserve the work and report the exact reason. Environment-blocked checks must remain documented even when a buildable slice is delivered; later phases still require approval. See AGENTS.md for the standing workflow.

```powershell
dotnet tool restore
dotnet restore Merchora.slnx -m:1
dotnet build Merchora.slnx -c Release --no-restore -m:1
dotnet test Merchora.slnx -c Release --no-build -m:1 --filter 'Category!=Live'
if (-not (Test-Path infrastructure/.env)) { Copy-Item infrastructure/.env.example infrastructure/.env }
# Edit infrastructure/.env with your own local passwords; this file is ignored.
docker compose --env-file infrastructure/.env -f infrastructure/compose.yml up -d
```

Development containers bind only to loopback. Keycloak is at `http://localhost:8080`; platform PostgreSQL at `127.0.0.1:5432`. Do not publish these ports externally. The example passwords are placeholders, not usable production secrets.

The first live startup created an ignored `infrastructure/.env` with random local passwords. Preserve that file while reusing these database volumes; do not replace it with example values. The local Keycloak bootstrap username is `local-admin`; its password is available only in that file. API and gateway were started as hidden host processes, with ignored `development.stdout.log` and `development.stderr.log` in their project directories. These host processes must be restarted after reboot; the commands below run them in foreground terminals. Check for existing listeners on ports 5100/5000 before starting duplicates.

The readiness slice subsequently restarted the API from a separate ignored `.artifacts/runtime/api` copy, with logs there, so rebuilding `.artifacts/live` remains possible on Windows. The gateway still uses its earlier project-local logs. Enhanced API readiness requires current migrations, the required membership schema/index and reachable valid Keycloak metadata/keys; liveness stays independent. No runtime file or credential belongs in Git.

Set a local connection string in the same PowerShell session; use the platform password you configured. No connection password belongs in tracked appsettings.

```powershell
$env:ConnectionStrings__Platform = 'Host=127.0.0.1;Database=merchora;Username=merchora;Password=YOUR_LOCAL_PASSWORD'
dotnet ef database update --project services/platform/Merchora.Infrastructure --configuration Release --no-build
$env:ASPNETCORE_ENVIRONMENT = 'Development'
dotnet run --project services/platform/Merchora.Api -c Release --no-build --urls http://127.0.0.1:5100
# In another shell:
dotnet run --project services/api-gateway/Merchora.Gateway -c Release --no-build --urls http://127.0.0.1:5000
```

Check API `/health/live`, `/health/ready`, `/openapi/v1.json`. The gateway routes `/api/**` only. No default store memberships exist; protected access returns 401 without a token and 403 without trusted membership. Phase 1 introduces onboarding; do not add an insecure membership grant endpoint for testing.

Keycloak imports apply on first startup only, not as an update mechanism for an existing realm. The corrected import explicitly defines `basic`, `profile`, `email` and `merchora-api-audience`, and assigns all four as public app default scopes. `basic` supplies the required subject claim. For an older local realm, preview with `./scripts/upgrade-keycloak-scopes.ps1` and apply with `./scripts/upgrade-keycloak-scopes.ps1 -Apply -NoBuild`; repeat to verify zero changes. See the [additive upgrade procedure](security/realm-scope-upgrade.md) for conflict guards and partial-failure handling. Do not delete/recreate realms or database volumes to refresh an import. Public app clients remain disabled, with empty redirect allowlists. Enable only the specific client being developed after setting exact redirects. Mobile uses PKCE S256; web clients require a generated secret held by their server plus secure session cookies. Configure SMTP before testing verification/recovery. Configure Google/Apple through environment-specific secret management in Phase 1. The admin realm remains disabled pending secure ingress and verified MFA flows. No mobile callback scheme has been invented.

The pinned local EF tool and design-time factory generate migrations without database access. To add migrations, build first, then use `dotnet ef migrations add NAME --project services/platform/Merchora.Infrastructure --configuration Release --no-build`. Applying migrations requires your explicit connection string and a running database.

Run `./scripts/test-live.ps1` to build and execute the isolated real Keycloak/PostgreSQL security tests. It reuses local Docker infrastructure, builds in ignored `.artifacts/live` to avoid locked running-host binaries, and provisions/cleans only generated test realms, a schema and its own API/gateway processes. Use `-NoBuild` only when the test binaries already match source. See [live security suite](testing/live-security-suite.md) for isolation, credential handling and coverage. The API's explicit JWT clock tolerance is 30 seconds; restart an already-running host after rebuilding to pick up changes.

If a sandbox build exits without useful errors, use single-node MSBuild (`-m:1`); workloads are unnecessary for this backend. NuGet network access may require a sandbox escalation. Do not treat missing network or Docker as passing tests. Use `docker compose ... stop` to stop local services without deleting persistent volumes.

Current seller web exception to the original disabled-client baseline: after real Chromium callback/session/logout validation, configure only merchora-seller-web with `scripts/configure-seller-web.ps1`. Other five app clients and admin stay disabled. Checked-in realm templates remain disabled. The scope-upgrade tool intentionally refuses enabled app clients and must be used before activation or under a reviewed maintenance plan. `verify.ps1` now checks .NET and web types/tests/build/audit; `test-live.ps1` additionally builds web/installs Chromium and runs the isolated browser scenario. `-NoBuild` assumes both application builds and browser installation are current.

The setup UI now adds explicit account/seller/store/configuration commands. Sign-in and GETs still write no business records. Do not use a real account for test seeding: Chromium exercises creation and conflict handling only inside generated realms/schema. Web command handlers accept only allowlisted bounded fields with Origin/session/resource-bound CSRF; they never proxy arbitrary methods/URLs or grant verification/publication. After a conflict, retain the submitted revision and compare/reload rather than auto-retrying with a newer revision.
