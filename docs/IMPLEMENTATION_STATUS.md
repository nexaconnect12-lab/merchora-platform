# Implementation status

Updated: 2026-12-09, Asia/Singapore. Backend account/store APIs and seller web foundation complete. Approved current scope: seller mobile Flutter foundation with system-browser PKCE, secure sessions and private read-only discovery. Native validation/activation gates are tracked separately below.

## Repository inspection

Working directory: `D:\DevOps\merchora-platform`. Branch: `feature/product-studio-foundation` (already selected; no switch needed). Origin: `https://github.com/nexaconnect12-lab/merchora-platform.git`. Existing branches: main, develop, feature/product-studio-foundation and matching remote-tracking branches. Initial working tree was clean and contained only a one-line README. No earlier application code, role files or conflicting architecture documents existed.

The initial implementation session left the foundation uncommitted and performed no pushes, merges, resets or branch mutations. The owner subsequently authorized committing and pushing after each completed implementation slice. This first delivery packages the foundation together with the standing workflow amendment; Git history and the remote branch record its delivery state. Local build/test output remains ignored. No merges, resets or force-pushes are authorized.

## Delivered foundation

| Area | Implemented | Remaining |
| --- | --- | --- |
| Architecture | .NET 10 solution; domain/application/infrastructure/API layers; YARP host; ADR | Extract contexts only when justified |
| Studio | Tenant/store-scoped domain drafts, provenance, confirmed-fact protection, edit invalidation and explicit review approval | Persistence, capture, gallery and draft APIs in Phase 2 |
| AI/media | Provider-independent contracts, deterministic recognition, usage/cost metadata, versioned asset metadata | OCR/processing adapters, private storage, uploads, configurable provider selection and limits |
| Identity | Backend identity plus seller web confidential Code/PKCE/state/nonce/signature validation, server sessions and local/provider logout; exact local client enabled after Chromium validation | Other app sessions, refresh/back-channel logout, lifecycle/deletion, SMTP/social and admin MFA |
| Authorization | Owner-authorized private store creation; profile-linked store permissions plus current founding tenant ownership; legacy string-key grants inactive; revoked/corrupt grants denied | Invitations, staff, transfer and publication workflows |
| Database | Business parents/members plus optional configuration with supported-code checks and revision concurrency; five additive migrations applied/repeated | Additional-business/lifecycle workflows, policy history and reviewed legacy-table retirement |
| Infrastructure | Running loopback PostgreSQL/Keycloak/API/YARP and seller web; isolated Next/Chromium/Keycloak/business fixtures with cleanup | Production TLS, shared session architecture and administrator MFA validation |
| Web/mobile | Protected seller web setup/settings; Flutter native-session/private-discovery foundation with hosted Android PKCE/logout and Android/iOS platform-storage evidence | iOS system-browser login/logout, real mobile activation, mobile setup and production session architecture |
| Quality | 17 Flutter, 59 deterministic .NET, 12 web and 15 standard live checks; hosted native Android scenario and Android/iOS storage runtime checks passed; Android and unsigned iOS builds passed | Real iOS browser flow, Windows emulator reliability, physical devices, TLS/release/key rotation remain |
| Documentation | Agreement, single roadmap, 13 roles, architecture/requirements, 14 modules, five platform guides, three channel integration plans | Update continuously as each later feature is delivered |

Backend account/store APIs, seller web foundation and explicit web onboarding/store setup/configuration editing are complete. Web setup is validated locally and on hosted Linux CI. Phase 1 remains incomplete: mobile and verification administration remain. This is development evidence, not business verification, commercial activation or production release readiness.

## Build results

Executed `dotnet restore Merchora.slnx -m:1 -p:MSBuildEnableWorkloadResolver=false` successfully with approved network access. Executed `dotnet build Merchora.slnx -c Release --no-restore -m:1 -p:MSBuildEnableWorkloadResolver=false`: **succeeded, 0 warnings, 0 errors**, six projects.

The SDK is 10.0.400. `dotnet --info` could not inspect Windows workload services under the sandbox; compilation is independently verified. Multi-node sandbox restore initially exited without useful diagnostics; single-node restore revealed blocked NuGet DNS, resolved using approved network access.

## Test results

Executed `dotnet test Merchora.slnx -c Release --no-build -m:1 --logger trx --blame-hang-timeout 45s` outside the sandbox after the sandboxed test host stalled: **6 passed, 0 failed, 0 skipped**. The stalled run was stopped. Tests cover confirmed facts, approval prerequisites/invalidation, deterministic mock behavior/cancellation, identity/tenant/store/permission denial, API 401/403/200 behavior, health/OpenAPI, and JWT signature/issuer/audience/lifetime validation with an offline signing key.

These initial six automated tests use SQLite and offline/test authentication. Later live protocol and startup checks are recorded below; no graphical/system-browser, mobile, emulator, physical-device or hosted CI success is claimed. Test results and runtime logs are local and ignored by Git.

## Configuration and migration checks

Executed `docker compose --env-file infrastructure/.env.example -f infrastructure/compose.yml config --quiet`: passed. Generated the initial migration and idempotent `infrastructure/platform-schema.sql` without a database. Executed `dotnet ef migrations has-pending-model-changes --project services/platform/Merchora.Infrastructure --configuration Release --no-build`: no pending model changes.

Compose syntax validation does not prove container startup or Keycloak import behavior. The SQL file is generated for review from EF migrations; regenerate it after schema changes, and apply migrations through EF rather than maintaining a second schema manually.

At initial foundation delivery, registry manifest inspection confirmed that `postgres:17.7` and `quay.io/keycloak/keycloak:26.4.7` existed, but the images had not yet been pulled or started. All local Markdown links resolved and source JSON parsed successfully. `git diff --check` passed. That delivery contained 88 new files and one modified README, including 43 documentation files and 13 role instructions. Subsequent live startup is recorded below.

## Local service startup — 2026-12-07

The owner started Docker Desktop's Linux engine and requested service startup. Created `infrastructure/.env` with cryptographically random local development passwords, verified Git ignores it, and did not print or commit credentials. Pulled the pinned images and started the Compose stack. Both PostgreSQL containers reported healthy; Keycloak's public discovery and signing-key endpoints responded, advertising `http://localhost:8080/realms/merchora` and two signing keys.

Read-only inspection of Keycloak's database confirmed the public realm enabled, admin realm disabled, all seven expected public clients imported, and all six app clients disabled while the API bearer client remains enabled.

Applied `20261207102256_InitialStoreAuthorization` to PostgreSQL. Repeated EF database update: database already up to date. Inspected the live `StoreMemberships` schema and its unique issuer/subject/tenant/store index. The initial empty database logged a missing migration-history lookup before EF created and applied its schema successfully; the repeat completed without applying changes.

Started the already-built Release API and gateway as hidden host background processes with ignored `development.stdout.log` / `development.stderr.log` files in each project directory. API and gateway listeners were verified on `127.0.0.1` ports 5100 and 5000 respectively. API liveness, database readiness and OpenAPI returned 200; gateway liveness returned 200. The protected Studio access endpoint returned 401 for anonymous requests both directly and through YARP.

Current development endpoints: Keycloak `http://localhost:8080`, API `http://127.0.0.1:5100`, gateway `http://127.0.0.1:5000`, PostgreSQL `127.0.0.1:5432`. Identity PostgreSQL has no published host port. During this initial startup, no clients were enabled, test users created, memberships granted or external integrations activated. The later live suite creates disposable isolated resources as described below. Host API/gateway processes will need restarting after a reboot; containers retain their database volumes.

## Live identity and authorization slice — 2026-12-07

Implemented `scripts/test-live.ps1` and five opt-in xUnit integration tests. The runner reuses local Compose infrastructure and builds into ignored `.artifacts/live`. The fixture clones the checked-in public realm and Seller mobile client settings into generated test realms, applies EF migrations in a generated schema, and launches real API/YARP binaries on dynamic loopback ports. No test authentication handler or signing-key override is installed. Existing public realms/clients, business memberships and host processes are untouched by the fixture.

The tests cover real login-form Authorization Code + S256 PKCE, missing/plain challenge rejection, incorrect verifier and code replay; real token subject/audience and signing-key discovery; rejection of missing, tampered, wrong-audience, wrong-issuer and expired tokens; PostgreSQL subject/issuer/tenant/store/permission binding, uniqueness and revocation/deletion; and matching direct API/YARP results. Expiry uses a real one-second Keycloak token and the API's explicit 30-second clock tolerance.

The first live runs exposed missing `sub` claims: a realm import defining custom scopes did not receive built-in basic/profile/email mappers. Fixed the import with explicit standard scope definitions and default scope links. Tests inherit the actual Seller mobile scopes to prevent silently masking a regression. Existing imported public realms are deliberately unchanged; apply a reviewed additive scope migration before enabling their first app client. Do not delete/reimport a realm to update its configuration.

Keycloak also issued Secure cookies on localhost that HttpClient did not return. The fixture simulates the documented localhost cookie exception only on validated same-origin generated-realm login actions, retaining the shipped SSL policy. Graphical browser behavior, particularly platform-specific localhost exceptions, is not claimed. Initial failed runs were corrected before successful delivery.

### Build results

Executed restore and Release build with `--artifacts-path .artifacts/live`: six projects, **0 warnings, 0 errors**. Builds avoid overwriting running Windows host binaries. Existing development hosts still use their previously built binaries and pick up the new 30-second clock tolerance on their next rebuild/restart.

### Test results

Executed the full final five-test live suite: **5 passed, 0 failed, 0 skipped** (52 seconds reported test duration). Executed the six-test deterministic category: **6 passed, 0 failed**. Verified default opt-out execution separately: **6 passed, 5 intentionally skipped**, with no live credentials supplied. The live CI job is configured to run the same script on Linux with job-only generated credentials; hosted CI success is not inferred from local tests.

The first hosted [CI run for implementation commit 1d630f5](https://github.com/nexaconnect12-lab/merchora-platform/actions/runs/47812848086) passed build/deterministic/migration/Compose checks, but the live job stopped before tests because its short startup probe expired during cold Keycloak augmentation/import. Replaced that short attempt count with a bounded two-minute readiness deadline and progress messages. A running Keycloak container alone is not evidence of realm readiness; the live suite still requires successful discovery before executing tests.

The subsequent [hosted Linux CI run for corrective commit 75896ee](https://github.com/nexaconnect12-lab/merchora-platform/actions/runs/47813449175) completed successfully. Inspected both jobs and their logs: `build-test` passed with **0 warnings, 0 errors, 6 deterministic tests passed**, no pending migration changes and valid Compose configuration. `live-security` passed with **0 warnings, 0 errors, 5 live tests passed** (34-second reported test duration), including job-owned stack cleanup. This is directly observed hosted CI evidence, not an inference from local tests. The final documentation-only delivery records these results without changing tested code.

Normal completion/failure cleanup stops owned test hosts, drops the generated schema, removes generated realms and logs out the bootstrap session; cleanup failures fail the suite. Read-only post-run checks confirmed **0 remaining integration realms and 0 remaining test schemas**, public realm enabled/admin realm disabled, and existing development API readiness/gateway liveness still returning 200. A focused no-build runner smoke test also passed after final connection-string escaping changes. Forced termination can leave isolated resources. Credentials, cookies, tokens and response bodies are not printed. Runtime/test output and local environment files remain ignored. Refer to [live suite details](testing/live-security-suite.md) for reproducible commands and limits.

## Additive scope upgrade and readiness slice — 2026-12-07

Added the `Merchora.IdentitySetup` CLI and `scripts/upgrade-keycloak-scopes.ps1`. The local-only tool defaults to preview, authenticates with ignored bootstrap settings, preflights required scopes/mappers and all six disabled app clients, creates only missing configuration, and checks convergence. It refuses conflicting mappers/attributes/protocols, enabled clients and required optional scopes, without overwriting settings or deleting resources. A fresh generated legacy realm test verifies preview, apply, no-op repetition, restored token claims, missing-mapper repair, custom/client preservation and conflict refusal.

Applied the explicit preview to the existing `merchora` development realm: **3 missing scopes, 0 standalone mapper repairs, 18 default links**. Repeated apply: **0 changes**. Read-only verification found basic/profile/email/API-audience linked as defaults to every app client, all six app clients disabled, API bearer client unchanged and no test realm/schema leftovers. No users, passwords, memberships, callback allowlists, realm SSL/MFA settings or existing custom scopes were replaced.

API readiness now requires the exact known EF migration set, all mapped membership columns and the valid unique issuer/subject/tenant/store index. It also requires fresh issuer-matching discovery and usable same-origin realm signing keys, rejects redirects/cross-origin key URLs and limits responses to 64 KiB. Identity requests have three-second timeouts, and dependency health checks have five-second cancellation budgets. Responses are only ready/not-ready JSON with 200/503. Liveness excludes dependency checks. This verifies selected required schema invariants, not a complete schema fingerprint, and does not migrate or modify dependencies.

### Build results

Built all **7 projects** in Release under `.artifacts/live`: **0 warnings, 0 errors**. The setup project uses framework libraries only; no extra NuGet dependency or independently deployed service was introduced.

### Test results

Executed **17 deterministic tests: all passed**, including absent migration metadata/columns, identity HTTP/transport failures, timeout, redirect, wrong issuer, unsafe key URL and empty/null/malformed key metadata with recovery and generic responses. Executed the complete **8-test live suite: all passed** (59-second reported test duration). New live checks use a relay to disrupt only the isolated API's PostgreSQL transport, mutate/restore only its schema/index/migration record, and use an owned HTTP metadata service to return discovery/JWKS failures. They verify 503 readiness, 200 liveness and recovery without stopping shared containers.

The longer suite exposed the bootstrap token's short expiry, including a failed cleanup. Added refresh before admin operations/cleanup, verified a successful full rerun, and removed only the three explicitly identified failed-run realms after checking exact names and fixture-only identities. Post-run checks confirmed **0 generated test realms and 0 test schemas**. Shared Keycloak/PostgreSQL containers stayed running.

### Runtime activation

Verified the process owning port 5100 was the known Merchora API before stopping it. Copied the tested API output into ignored `.artifacts/runtime/api` and restarted it hidden on `127.0.0.1:5100`, using credentials only in process environment. This separate runtime copy avoids locking future test builds. API liveness, enhanced readiness and OpenAPI returned 200, as did the existing gateway's liveness. Gateway and database processes were preserved. API runtime logs now reside under `.artifacts/runtime/api`; the gateway still uses its prior project-local logs. Runtime files, logs, local credentials and test output remain ignored.

### Hosted CI results

Inspected both completed jobs and logs for [implementation commit 03a5896](https://github.com/nexaconnect12-lab/merchora-platform/actions/runs/47819376784): **build-test succeeded, live-security succeeded**. Release builds reported **0 warnings and 0 errors**. The hosted deterministic category passed **17/17**; the hosted live suite passed **8/8** (41-second reported test duration). Migration model consistency, Compose validation and job-owned stack cleanup also passed. This is observed hosted Linux evidence. The final documentation-only close-out records this verified source state.

See [scope upgrade procedure](security/realm-scope-upgrade.md), [ADR 0002](architecture/decisions/0002-readiness-and-additive-identity-upgrade.md) and [live suite](testing/live-security-suite.md) for commands, limits and operational rationale.

## Phase 1 shared user-profile slice — 2026-12-07

Added `UserProfile` domain identity, `IUserProfiles`/minimal DTO contracts, EF persistence/service and authenticated self-only GET/bodyless POST `/api/account/profile`. Profiles contain GUID ID, exact issuer and subject, and UTC creation timestamp. Neither email nor app client ID is stored or used for matching. A single validated issuer/subject pair with explicit 500/200-character bounds is required; ambiguous/missing references are denied. Profile endpoints accept no identity/permission request body and expose only ID/creation time. GET never provisions; POST uses a parameterized insert-on-conflict plus persisted-row read, backed by exact C-collated identity uniqueness. No seller/customer domain profile, tenant, membership, entitlement, notification or commercial integration is created by provisioning.

Added migration `20261207123448_SharedUserProfiles` and regenerated derived idempotent SQL. Readiness now checks both required tables/columns and both identity uniqueness indexes using parameterized catalog lookups. Applied the additive migration to the existing development database; repeated application reported already up to date. It did not change existing memberships or create user rows.

### Build results

Release build of all 7 projects passed with **0 warnings, 0 errors**. EF migration model consistency reported no pending changes; the regenerated SQL includes the additive profile table/index. No new package or deployment service was needed.

### Test results

Executed **26 deterministic tests: all passed**, including identity bounds/control characters/UTC, sequential idempotence/cancellation, different issuer/casing, anonymous/missing/duplicate identity denial, read-without-create, self-only reads and body rejection. Executed **10 live tests: all passed** (1 minute 7 seconds reported test duration), including 12 concurrent real-token requests through direct API/YARP, one profile reused across Seller/Customer clones, changed email preserving ID/time, another subject getting a different profile, exact PostgreSQL keys/native uniqueness, unchanged memberships, and profile table/index readiness failure/recovery. All prior security, scope-upgrade and outage checks remain green locally. Current-slice hosted CI is verified separately after delivery.

### Runtime and privacy checks

Restarted only the verified owned API process after migration, using the tested build in ignored `.artifacts/runtime/api`. API liveness/readiness and gateway liveness returned 200; OpenAPI includes the account route; anonymous account GET returned 401 directly and through YARP. Main development `UserProfiles` row count is **0**: only disposable fixture users were provisioned during testing. All six real app clients remain disabled. Read-only cleanup checks found **0 generated realms and 0 test schemas**. Credentials/logs/build/test artifacts remain ignored, and no real identity or signing material was committed.

See [ADR 0003](architecture/decisions/0003-shared-profile-provisioning.md), [account module](modules/account-management.md), [database design](DATABASE_DESIGN.md) and [API design](API_DESIGN.md). Profile editing, contact fields, account deletion/unlinking/reprovisioning policy and retention remain explicit future work before customer onboarding; do not infer those capabilities from minimal profile creation.

### Hosted CI results

Observed [implementation commit 663eb0a on hosted Linux CI](https://github.com/nexaconnect12-lab/merchora-platform/actions/runs/47824201892): **build-test succeeded and live-security succeeded**. Both Release builds reported **0 warnings and 0 errors**; deterministic tests passed **26/26**, live tests passed **10/10** (40-second reported test duration), migration model consistency reported no pending changes, and Compose validation/job-owned stack cleanup passed. The final documentation-only commit records this directly verified source state.

## Phase 1 seller onboarding and initial tenant slice — 2026-12-07

Added SellerProfile, Tenant and TenantMember domain entities, `ISellerOnboarding`, a transactional persistence service, strict request mapping and protected seller/tenant endpoints. Existing shared profile is required. Only businessName is accepted; IDs, Owner role and PendingVerification status are server-assigned. Login, account provisioning and GET do not onboard. A single transaction uses unique seller identity to serialize concurrent creation, then creates the initial tenant and owner only for the insert winner. Same normalized name repeats return the persisted graph; different names conflict. Existing missing/revoked membership is never repaired by retry, and status is never reset/approved.

GET seller profile is self/owner-scoped; tenant reads require both the founding SellerProfile.UserProfile relationship and Owner TenantMember. Two onboarded sellers cannot read each other's metadata; a valid FK but corrupt foreign-owner member row cannot satisfy founder ownership. StoreMemberships/product permissions remain untouched. The new private label is not verified legal business information. Staff, transfers, extra businesses, verification approval and stores are not implemented by this slice.

Migration `20261207153020_SellerOnboarding` adds the three tables with restrict-delete parent FKs, unique seller/user and initial tenant/seller, composite membership key, filtered one-owner index and status/role checks. Readiness includes five table projections and selected uniqueness/owner predicates. The schema is still not fully fingerprinted, and legacy StoreMemberships parent FKs require a deliberate store slice.

### Build results

Release builds for all 7 projects passed with **0 warnings, 0 errors**. EF migration model consistency reported no pending changes, and derived idempotent SQL was regenerated. No extra packages, services or paid integrations were added.

### Test results

Executed **32 deterministic tests: all passed**, covering domain/name/default-state rules, explicit shared-profile prerequisite, strict role/owner/status input denial, private reads and a forced owner-insert failure that rolls back seller/tenant/member together before a successful retry. A binding test exposed Development-mode JSON failures being converted to 500; a generic handler now preserves 400/413/415 without body/exception disclosure.

Executed the complete **11-test live suite: all passed** (1 minute 14 seconds reported test duration). After extending the scenario to two independently onboarded sellers, the focused final onboarding test also passed. Six concurrent real-token calls through API/YARP produce one stable initial graph; another seller is isolated, name changes conflict, revoked ownership cannot be retried into existence, foreign-owner corruption is denied, native seller/owner uniqueness and orphan FK checks fail correctly, and tenant/owner-index readiness failures recover. Prior profile/scope/JWT/controlled-outage checks remained green. Current-slice hosted CI is observed separately after delivery.

### Runtime and privacy checks

Applied the additive migration to the existing local database and repeated it: already up to date. Restarted only the verified owned API from the ignored runtime copy. API liveness/readiness/OpenAPI and gateway liveness returned 200; seller/tenant paths are in OpenAPI and anonymous onboarding returns 401 through API and YARP. Main SellerProfiles/Tenants/TenantMembers counts are **0/0/0**: no real business or membership was seeded. All six public app clients remain disabled, and read-only cleanup checks found **0 test realms and 0 test schemas**. No secrets or real identity data were committed.

See [ADR 0004](architecture/decisions/0004-explicit-seller-onboarding.md), [seller module](modules/seller-management.md), [database design](DATABASE_DESIGN.md) and [API design](API_DESIGN.md). Pending verification remains a real limitation; this onboarding is not permission to publish/sell or administer the platform.

### Hosted CI results

Observed [implementation commit a3fbd12 on hosted Linux CI](https://github.com/nexaconnect12-lab/merchora-platform/actions/runs/47859453626): **build-test and live-security both succeeded**. Both Release builds reported **0 warnings, 0 errors**; deterministic tests passed **32/32**, and live tests passed **11/11** (42-second reported test duration). Migration model consistency, Compose validation and job-owned stack cleanup passed. The seller onboarding/initial tenant slice is complete; Phase 1 remains in progress. This documentation-only follow-up records the directly verified implementation commit.

## Phase 1 unpublished store creation and authorization — 2026-12-08

Added Store/StoreMember, IStores/persistence and strict authenticated store POST/GET routes. Current founding tenant ownership is required; PostgreSQL locks the owner row during creation. Parameterized conflict-safe slug insertion and the initial profile-linked member commit atomically. Names trim/control-check at 1–160 characters; canonical ASCII slugs use 3–63 lower-case letters/digits and single interior hyphens. Same tenant/name/slug retries return the stable store, while changed names or another tenant's slug return generic conflicts. Missing store grants stay denied and changed permission flags are preserved. Multiple stores per tenant are supported.

StoreMembers has a composite tenant/store/profile PK, composite store/tenant FK and profile FK with restrict deletion. Both reads and Studio access join exact identity, existing parents, founding seller and current Owner membership; Studio checks the explicit requested edit/approve flag. Removing tenant ownership denies descendant stores. Foreign-profile rows cannot bypass this boundary. Legacy StoreMemberships is retained unchanged as inactive evidence and never consulted for authorization; no automatic backfill invents parents or grants. The real development legacy/profile/tenant tables were verified empty before activation. Existing legacy deployments need explicit migration review; blind application rollback can reactivate old grants.

All new stores remain Unpublished, enforced by a DB check; Studio edit/approve flags do not grant verification, publication or platform permissions. No public storefront, listing, config/edit/delete, member administration, billing or client enablement was added. See [ADR 0005](architecture/decisions/0005-store-creation-and-profile-memberships.md).

### Build results

Final Release build of all seven projects succeeded with **0 warnings, 0 errors**. Generated additive migration `20261207201018_StoreCreation`, verified no pending model changes and regenerated idempotent SQL. Migration preserves all previous tables/rows; PostgreSQL checks canonical slug syntax/global uniqueness and Unpublished state.

### Test results

Final deterministic suite: **42 passed, 0 failed, 0 skipped**. Coverage adds invalid slug/input cases, owner-only creation, forced StoreMember insert failure rolling back both writes, normalized idempotence, changed-name conflicts, permission preservation, revoked grant denial and inert legacy grants. Existing API/JWT/profile/onboarding/readiness tests remain green; authorization fixtures now seed actual profile/tenant/store parents.

Final full live suite: **12 passed, 0 failed, 0 skipped** (1 minute 21 seconds reported duration). Six concurrent real-token API/YARP creates return one stable private store; different tenants racing for a global slug yield one success/one conflict and one member. Tests cover multiple stores, private/cross-tenant reads, changed-name conflict, tenant/store revocation, unchanged permissions on retries, no legacy-grant bypass, foreign-member denial, native slug uniqueness/syntax, composite/profile/store FKs, duplicate memberships and store table/slug-index readiness recovery. Seven disposable identities keep profile/onboarding/store tests independent. All previous PKCE/JWT/scope/profile/onboarding/outage checks passed. Current-slice hosted CI is verified separately after push.

### Runtime and privacy checks

Applied the migration to the existing loopback development database; repetition applied no changes. Activated only the verified owned API from the tested ignored runtime copy. API readiness/liveness and gateway liveness returned 200; OpenAPI includes store POST/GET; anonymous store POST returned 401 directly and through YARP. Real Stores/StoreMembers/legacy StoreMemberships counts are **0/0/0**. All six public app clients remain disabled. Post-run checks found **0 generated schemas and 0 test realms**. No real business, membership, secret or identity was seeded or committed.

### Hosted CI results

Observed [implementation commit 8ed62f7 on hosted Linux CI](https://github.com/nexaconnect12-lab/merchora-platform/actions/runs/47909584927): **build-test and live-security both succeeded**. Both Release builds reported **0 warnings and 0 errors**; deterministic tests passed **42/42**, and live tests passed **12/12** (41-second reported duration). Migration consistency, Compose validation and job-owned stack cleanup passed. This documentation-only follow-up records the directly verified implementation commit. The store creation/authorization slice is complete; Phase 1 remains in progress.

## Phase 1 versioned owner store configuration — 2026-12-08

Added StoreConfigurationInput/entity, IStoreConfigurations, persistence and strict GET/PUT configuration routes. Configuration is a separate optional tenant/store record; GET returns an empty revision-0 view without writes when unconfigured. Full replacement requires explicit expectedRevision and supported country/currency/language. Optional description/policy text clears when omitted/null; raw bounds are 2000/4000 characters, line endings normalize and controls other than newline/tab are denied. Code lists are explicit initial application support rather than exhaustive standards/legal assertions. Policy content remains private seller-authored plain text, not verified legal terms. See [ADR 0006](architecture/decisions/0006-versioned-store-configuration.md).

Writes lock current owner then store-member rows, recheck founding ownership/store membership and use conditional insert/update by revision. First save requires 0 and stores revision 1; later saves require the exact last-read revision. One competing write succeeds while stale writes return 409 without modifying fields/timestamp. Denied/missing stores return 404 before revision lookup. Product flags are independent of owner configuration rights and are preserved; name/slug/publication, seller verification and legacy grants remain untouched. No public read, options API, policy history, branding/contact fields or client enablement was added.

### Build results

Release build of all seven projects passed with **0 warnings, 0 errors**. Added migration `20261208073035_StoreConfiguration` with composite parent FK, positive revision and supported country/currency/language checks. Verified no pending model changes and regenerated derived idempotent SQL. Readiness now checks eight table projections and selected indexes, including configuration PK; it is not a complete schema fingerprint.

### Test results

**50 deterministic tests passed**, with no failures/skips: supported-code/required-field validation, text normalization/bounds, empty revision-0 read without insertion, strict unknown-field/revision rejection, conditional full replacement/stale-write preservation, independent product flags, unchanged Unpublished state and denied/revoked access. All prior domain/profile/onboarding/store/JWT/readiness tests remain green.

**13 live tests passed**, with no failures/skips (1 minute 28 seconds reported duration). Two real-token writers through direct API/YARP race at revisions 0 and 1: each produces one success and one 409, one persisted row and matching reads. Tests verify unaffected other stores/tenants, wrong-tenant and revoked tenant/store denial, optional-text clearing, unchanged product flags/publication and native code/revision/composite-parent constraints. Configuration table failure/recovery and all previous PKCE/JWT/profile/onboarding/store/scope/outage checks passed. Nine disposable identities keep scenarios independent. Hosted CI is observed separately after push.

### Runtime and privacy checks

Applied the additive migration to the existing loopback development database; repetition made no changes. Activated only the verified owned API from the tested ignored runtime copy. API readiness/liveness and gateway liveness returned 200, OpenAPI includes configuration GET/PUT and anonymous requests were denied with 401 on both direct and gateway paths. Real configuration/store/member counts remain **0/0/0**. Six public app clients remain disabled; post-run checks found **0 generated schemas and 0 test realms**. No real configuration or private identity was seeded or committed.

### Hosted CI results

Observed [implementation commit d35797f on hosted Linux CI](https://github.com/nexaconnect12-lab/merchora-platform/actions/runs/48011946135): **build-test and live-security both succeeded**. Both Release builds reported **0 warnings and 0 errors**; deterministic tests passed **50/50** and live tests **13/13** (44-second reported duration). Migration model consistency, Compose validation and job-owned stack cleanup passed. This documentation-only follow-up records the directly verified implementation commit. The configuration slice is complete; Phase 1 remains in progress.

## Phase 1 private owner store discovery/dashboard APIs — 2026-12-08

Added IStoreDiscovery, read service, minimal page/summary DTOs and GET /api/seller/stores plus GET /api/seller/dashboard. Both use the shared OwnedMembers query binding authenticated exact issuer/subject, founding seller, current tenant Owner and StoreMember; existing resource authorization scopes that same query by tenant/store. Page size defaults to 20, range 1–100. Canonical immutable slug cursors filter/order in SQL, fetch at most pageSize+1 and return nextAfterSlug only when another row exists. Cursor contents or tenant/profile query selectors cannot grant rights. Deleted/revoked cursor grants need not be restored for continuation.

List summaries contain store metadata plus configuration presence/revision, without description, policies, locale, profile identity or member flags. Configuration presence means a row exists, not legal completeness, verification or publishability. Dashboard counts accessible total/configured/unconfigured stores in one SQL aggregate. Empty/unonboarded accounts receive empty/zero results without writes/provisioning. Product edit/approve flags do not control owner discovery, while removal of tenant/store membership denies subsequent results. Pages/counts are independent current snapshots, not a stable traversal under concurrent insert/revocation. See [ADR 0007](architecture/decisions/0007-private-owner-store-discovery.md). No client dashboard UI, public discovery, writes, schema or new dependency was added.

### Build results

Release build of all seven projects passed with **0 warnings, 0 errors**. EF reported no pending model changes; existing five migrations/derived schema are unchanged. Compose validation and local documentation links passed. An initial SQL projection/ordering translation failure was caught by deterministic API tests and corrected before final successful validation; filtering/order/limit remain database-side.

### Test results

**59 deterministic tests passed, 0 failed/skipped**: invalid page sizes/noncanonical cursors, bounded multi-page traversal without duplicates, empty/end cursors, summary counts/setup state, exact DTO field shape and omission of private policy/description, no implicit profile provisioning, wrong issuer and revoked store/tenant access. All previous domain, JWT, configuration/concurrency and readiness tests remain green.

**14 live tests passed, 0 failed/skipped** (1 minute 34 seconds reported duration). Real Seller/Customer tokens through API/YARP traverse five owned stores in slug order while excluding a second business, with matching configuration revision/dashboard counts and no policy text. Invalid inputs deny, empty discovery creates no profile, product flag changes preserve owner discovery, a revoked cursor grant does not block safe continuation, and revoked tenant membership yields empty pages/zero counts. All prior live protocol/identity/onboarding/store/configuration/outage tests passed. Eleven generated users isolate scenarios; hosted CI is observed separately after push.

### Runtime and privacy checks

Activated only the verified owned API from the tested ignored runtime copy. API readiness/liveness and gateway liveness returned 200; OpenAPI contains both discovery GETs and anonymous requests returned 401 on API/YARP. Main profiles/stores/configurations remain **0/0/0**. All six public clients remain disabled; post-run checks found **0 generated schemas and 0 test realms**. No real identity/store data was provisioned, and credentials/build/runtime/test outputs remain ignored.

### Hosted CI results

Observed [implementation commit 68be2ff on hosted Linux CI](https://github.com/nexaconnect12-lab/merchora-platform/actions/runs/48013801153): **build-test and live-security both succeeded**. Both Release builds reported **0 warnings and 0 errors**; deterministic tests passed **59/59** and live tests **14/14** (47-second reported duration). Migration model consistency, Compose validation and job-owned stack cleanup passed. This documentation-only follow-up records the directly verified implementation commit. The discovery/dashboard API slice is complete; Phase 1 remains in progress.

## Phase 1 seller web secure session/dashboard foundation — 2026-12-08

Added apps/seller-web with pinned Next.js 16.5.1/React 19.3.1/openid-client 6.9.1 and a reproducible lockfile on Node 24.19.0. Server-rendered sign-in, responsive dashboard/cards, cursor pagination, authorized read-only store selection/details and empty/error states consume only existing read APIs. Credentials, tokens, subject and policy text remain server-side; browser requests never carry API bearer tokens. Sign-in creates no business profile/tenant/store/member and does not publish. Added [ADR 0008](architecture/decisions/0008-seller-web-server-sessions.md) and [local runbook](deployment/seller-web-local.md).

Confidential Code flow uses S256, one-time state/nonce transactions and issuer/audience/nonce/signature validation. SQLite holds hashed handles and AES-GCM-encrypted server payloads under ignored artifacts; key/client secret are in ignored local settings. Cookies are opaque HttpOnly/Lax, Secure/__Host for HTTPS and explicitly local names on HTTP loopback. Origin-checked POST login/logout, nonce CSP, strict-origin referrers, no-store bounded allowlisted API calls and generic error handling protect the web boundary. Sessions end before access-token expiry (maximum thirty minutes); refresh/ID tokens are discarded. Local logout revokes the handle before provider confirmation; production TLS/shared storage/refresh/back-channel/logout/retention/abuse controls remain limitations.

### Build and unit results

Seven .NET Release projects built with **0 warnings, 0 errors**; **59 deterministic .NET tests passed**. Seller web route generation/TypeScript checks, production Next build and **5 Node security tests passed**. Production dependency audit reported **0 vulnerabilities**. Unit tests cover URL/HTTPS settings, exact Origin, one-time/expired transactions, encrypted/hash-only disk contents across restart/logout and changed-key denial. Initial type/transaction failures were fixed before final validation. Existing EF schema is unchanged; no business migration was added. CI/verify/live runner now include Node/web checks and Chromium installation.

### Browser/live results

Final complete suite: **15 live tests passed, 0 failures/skips** (1 minute 49 seconds reported duration). The new real Chromium/production Next scenario uses a disposable confidential realm client, thirteen fixture identities and generated PostgreSQL schema. It rejects altered state/nonce/PKCE and callback replay, verifies opaque HttpOnly/Lax cookies/no JWT or policy leakage/browser bearer calls, traverses 21 stores with matching counts and foreign denial, checks nonce CSP and desktop/mobile viewport screenshots, handles API outage/recovery, reflects revoked store access, denies expired server sessions and confirms re-sign-in/local/provider logout. Screenshots were inspected. A referrer-policy/form-Origin interaction and the test driver's redirect interception assumption were corrected before successful runs. No raw credentials/provider responses/codes are printed; final browser drivers remove session databases after stopping owned Next hosts. Chromium loopback is not production TLS/Safari/mobile evidence.

### Local activation and privacy checks

Previewed/configured the existing disabled merchora-seller-web client only, replacing its verified default '+' logout marker with exact loopback callback/logout URIs and a generated ignored confidential secret. Started the tested app at **http://127.0.0.1:3000** (health 200), then enabled that client after fixture validation. Repeated setup converged with existing key/secret. A real local browser reached Keycloak's login page without submitting credentials or creating a user. Other five public apps and admin remain disabled; the checked-in realm template remains entirely disabled for new app clients.

Main profiles/stores remain **0/0**; generated schema/realm cleanup checks are **0/0**. Existing API/gateway remain healthy; no backend code/schema restart was needed. No real business, identity or permission was seeded; .env.local, node_modules, Next output, session databases/logs/screenshots are ignored. Exact-local environment preflight, script syntax and ignored-file checks passed. The scope-upgrade CLI intentionally refuses active app clients; future maintenance must respect that guard. Current-slice hosted CI is observed separately after push.

### Hosted CI results

Observed [implementation commit b1af038 on hosted Linux CI](https://github.com/nexaconnect12-lab/merchora-platform/actions/runs/48019758118): **build-test and live-security both succeeded**. .NET builds reported **0 warnings, 0 errors**; **59 deterministic .NET tests**, **5 web security tests** and **15 live tests** passed (57-second reported live duration). Node 24.19.0 route type generation/TypeScript checks, production Next build, production audit (**0 vulnerabilities**), migration consistency, Compose validation and job-owned stack cleanup passed. Live evidence includes production Next.js and real Chromium/Keycloak login/session/security/dashboard tests on Linux, not just the Windows local run. This documentation-only follow-up records the directly verified implementation commit. The seller web foundation slice is complete; Phase 1 remains in progress.

## Phase 1 explicit seller web onboarding/store setup — 2026-12-08

Added account/seller onboarding, private store creation and owner configuration forms. GET/sign-in remain read-only; dedicated POSTs invoke only existing authenticated backend commands. Account provisioning is bodyless and explicit, seller status stays PendingVerification, store tenant is derived from the current seller rather than a client field, and stores stay Unpublished. Existing dashboard/detail pages link to setup and settings. Authorized settings display escaped private description/policy values for editing; summaries still omit them. No backend service/schema/dependency or identity-client activation change was added. See [ADR 0009](architecture/decisions/0009-explicit-seller-web-setup.md).

Web command handlers require exact Origin, current session and HMAC CSRF bound to that session and exact action/resource. Closed action/API method/path allowlists, streamed 160000-byte form limits and duplicate/unknown field rejection precede writes. Fields mirror backend bounds/initial code lists; revisions must be safe exact JS integers. Five-minute encrypted local feedback drafts preserve only allowed submitted values, bound to the original session/action and capped at 100. Opaque draft IDs never carry field text or grant access. Stale settings retain the old revision/edits, offer comparison/explicit reload and never silently merge or overwrite. Expired/new-session drafts are explicitly unavailable. Dependency uncertainty asks users to refresh current state before retrying, rather than falsely claiming a timed-out write did not commit.

### Build and unit results

Seven .NET Release projects built with **0 warnings, 0 errors**; **59 deterministic .NET tests passed**. Web route types/TypeScript checks, final production Next build and **12 Node security tests passed**; production dependency audit reported **0 vulnerabilities**. Added tests cover session/action/resource CSRF binding, API/action method/path allowlists, unknown/duplicate fields, streamed byte bounds, validation, integer precision and capped encrypted draft storage. Existing business schema remains unchanged. Desktop/mobile screenshots were inspected; explicit field labels corrected a populated-textarea selector/accessibility issue caught by the browser test.

### Browser/live results

Complete suite: **15 live tests passed, 0 failures/skips** (1 minute 56 seconds reported duration). Expanded real Chromium scenario signs in a fresh generated identity and proves no profile exists before explicit setup. It rejects missing/foreign/action-mismatched CSRF and identity/publication spoofing, provisions/onboards once, checks pending status, creates one private store with collision/idempotence handling, edits settings in two tabs and verifies the newer saved revision survives a stale save. Original entries/revision remain in the conflict form; a new session for the same subject cannot recover that draft. Explicit reload/re-entry succeeds; empty optional text clears; textarea-breaking markup remains plain text. Revoked membership denies writes without restoring access or changing revision. Database assertions verify counts, unchanged permission flags and Unpublished/Pending states. All previous token/session/discovery/API/outage cases passed. Fourteen fixture users and generated schemas isolate all creation from real data. Hosted CI is observed separately after push.

### Runtime and privacy checks

Stopped only the verified owned web preview to rebuild, then activated the tested app at http://127.0.0.1:3000. Health returned 200; anonymous onboarding/new-store GETs redirect to sign-in. Browser build assets contained neither the configured client secret nor session encryption key. Main profile/seller/store/configuration counts remain **0/0/0/0**, with **0 generated schemas and 0 test realms**. Only the previously reviewed local seller-web client remains enabled; other five app clients/admin stay disabled. No real identity/business/grant was seeded or changed. Secrets, local sessions/drafts, build outputs and fixture screenshots remain ignored.

### Hosted CI results

Observed [implementation commit 612af5e on hosted Linux CI](https://github.com/nexaconnect12-lab/merchora-platform/actions/runs/48030476235): **build-test and live-security both succeeded**. .NET Release builds reported **0 warnings, 0 errors**; **59 deterministic .NET**, **12 web security** and **15 live tests** passed (1 minute 5 seconds reported live duration). Route types/TypeScript, production Next build, production dependency audit (**0 vulnerabilities**), migration consistency, Compose validation and job-owned stack cleanup passed. Linux Chromium evidence includes explicit account/seller/store setup, CSRF/input denial, collisions/idempotence, retained stale edits/original revision, new-session draft isolation, text-safe policies and revoked writes. This documentation-only follow-up records the directly verified implementation commit. The web setup slice is complete; Phase 1 remains in progress.

## Phase 1 seller mobile session/discovery foundation — 2026-12-08

Added `apps/seller-mobile`, a separate pinned Flutter 3.50.2/Dart 3.14.2 Android/iOS app, with AppAuth 13.2.0 system-browser Authorization Code/S256, state/nonce handling and secure-storage 11.2.0 platform sessions. Public-only deployment configuration fails closed; access tokens have environment binding and short absolute expiry, while refresh/ID tokens are discarded. Local logout clears credentials/labels before token-free provider confirmation; serialized storage writes and operation generations prevent late results from restoring them. Read-only private summaries, slug pagination and freshly authorized details reuse current backend APIs. Sign-in provisions nothing, fetches no policy text and never grants business access or publishes. See [ADR 0010](architecture/decisions/0010-seller-mobile-native-sessions.md) and [runbook](deployment/seller-mobile-local.md).

### Build and unit results

Flutter static analysis passed with **no issues** and **17 security/widget tests passed**. Tests cover configuration/HTTPS, session binding/expiry/corruption, storage failure, cancellation, queued-write/logout and late-result races, redirect credential containment using real HTTP servers, bounded responses, API path/cursor/order validation, private UI/detail navigation and empty/error states at narrow width. Android **debug and unsigned release APK builds passed**; release manifest inspection confirmed backup/cleartext disabled and the native AppAuth redirect receiver. Android backup/device-transfer exclusions and debug-only loopback policy are checked in. iOS has an app-specific Keychain entitlement and device-only unlocked accessibility; **no local iOS build/runtime was executed on Windows**. Separate hosted Android and unsigned macOS iOS jobs were added; current-slice hosted results are recorded only after observation.

Seven .NET Release projects built with **0 warnings/errors** and **59 deterministic tests passed**. Web types, **12 security tests**, production build and production dependency audit (**0 vulnerabilities**) passed. Final established live suite: **15 passed, 0 failed/skipped** (2 minutes 10 seconds), including real Chromium session/onboarding/store setup. Earlier attempts failed fixture readiness and web startup under concurrent work; both were rerun successfully after reducing contention/rebuilding web. Model consistency and Compose validation passed. No backend schema/API or seller-web dependency change was introduced.

### Native validation gate — unresolved

Installed pinned tools/caches under ignored project artifacts without changing global PATH. Added an opt-in Windows named-AVD/Chrome/CDP integration harness with disposable public client, sixteen fixture identities and generated schema/realm. It is designed to validate the actual callback, 21-store private pagination/details, real secure-storage restoration and local/provider logout with unchanged business counts. The executed native attempt **failed** in the Flutter native scenario (8 minutes 58 seconds); it is **not passing native evidence**. WHPX emulator system/Chrome ANRs, unavailable CDP and shared-storage failures persisted across software/hardware graphics attempts. A reboot also required restoring test-only port reverses. No actual native callback/secure-storage/logout success is claimed. Added fixed phase diagnostics and ready-Chrome/mounted-storage preflights so future runs fail early without raw provider/credential output. Standard live runs explicitly skip this opt-in case; hosted compile/unit jobs do not resolve this gate.

The foundation implementation is delivered with this environment-blocked gate; **real `merchora-seller-mobile` remains disabled and was not configured/enabled**. Only the previously reviewed local seller-web client is enabled; other apps/admin and all checked-in app templates remain disabled. Main profile/seller/store/configuration counts remain **0/0/0/0**; generated schemas and test realms are **0/0**. Stopped only owned web preview for rebuild and restored it; stopped the disposable emulator and removed its test forwards. Local credentials, sessions, SDKs, caches, screenshots and APKs stay ignored. Physical-device tests, iOS native/browser/Keychain validation, production TLS/claimed links/signing/assets/distribution and session lifecycle remain separate release work.

Next recommended slice: repair/replace the Android native test environment, obtain passing callback/logout/secure-storage evidence, and validate the iOS flow on macOS before real mobile activation or mobile onboarding forms. Keep verification, staff, publication and commercial activation separate. Routine commit/push follows the standing project authorization; hosted CI evidence is pending until observed after push.

### Hosted CI and fixture follow-up

Observed [implementation commit 159d737 on hosted CI](https://github.com/nexaconnect12-lab/merchora-platform/actions/runs/48095714778): **build-test, seller-mobile-android and live-security succeeded**. Evidence includes zero-warning/error .NET Release builds, 59 deterministic tests, 12 web security tests, web production build/audit (zero vulnerabilities), migration/Compose checks, Flutter lockfile/format/analyze/test and Android debug/unsigned-release APKs. Linux live tests passed **15**, with **1 explicit native skip** and zero failures; job-owned stack cleanup passed. The **seller-mobile-ios job was still queued at close-out**, so no hosted iOS compilation success is claimed. Native device/browser/storage validation remains unresolved independently of these green jobs.

A small follow-up moves the opt-in native case into the existing live class/fixture rather than owning a second class fixture when skipped. It updates the documented method filter and repository overview without changing Flutter application code. Follow-up Release build passed with **0 warnings/errors**; the complete default local live suite passed **15**, skipped the **1 native case explicitly**, failed **0** (2 minutes 8 seconds). The follow-up's hosted run is separate from the directly observed implementation commit above. The foundation is implemented with native/iOS validation gates remaining; Phase 1 is not complete.

## Mobile native validation follow-up — 2026-12-09

Verified [aa65112 hosted CI](https://github.com/nexaconnect12-lab/merchora-platform/actions/runs/48097751587): all four jobs completed successfully, including the previously queued **unsigned iOS build**. This resolves the compilation-result gap, not iOS runtime/browser validation.

Added a real platform secure-storage integration check covering persisted controller restoration, logout deletion and expired/environment-mismatched/corrupt session rejection. Identity/API are explicit fakes in that check; it cannot count as system-browser evidence. Hosted iOS CI now creates/removes a job-owned simulator to execute it. Added a pinned emulator-runner job for the existing **real Android AppAuth/Chrome/Keycloak** fixture on Linux/KVM, and made the credential-safe internal driver support that disposable CI environment. It accepts only the new named Android 35 Google APIs AVD, prepares Chrome without an account, preserves live CDP connections across navigation failures and streams only fixed phase labels. The prior Android 36 AVD is rejected. Local Flutter analysis and all 17 existing tests passed before native CI submission; script/JavaScript syntax and diff checks passed. New hosted runtime results remain pending until directly observed.

The Windows host also stalled during a fresh Android 35 cold boot with emulator 37.3.10; emulator 37.1.11 and process-only CPU affinity were tried against the same disposable AVD. No system hypervisor/security configuration, global PATH, production client or real business data was changed. Local native callback evidence is still unresolved at this submission point. Real mobile remains disabled, and iOS system-browser/device validation remains a separate gate.

### Runtime-runner follow-up

The initial iOS runtime job compiled the application but failed simulator creation with CoreSimulator **403 / incompatible device** before executing storage checks. The runner now clones an available compatible stock iPhone simulator into a job-owned UUID rather than pairing independently selected runtime/device versions. No runtime pass is inferred from that failed setup.

The runner/startup follow-up built with **0 warnings/errors** and the complete default local live suite passed **15**, explicitly skipped **1 native case**, and failed **0** (2 minutes 8 seconds). Kotlin-generated local metadata is now ignored. These checks do not replace the pending hosted runtime scenarios.

The first dedicated Linux Android job booted its emulator successfully (reported 31 seconds) and reached the Flutter sign-in step, but the native scenario failed there. This is a concrete authentication/harness failure, not a passing check or merely a Windows blocker. Added allowlisted provider-result and browser-stage diagnostics (no raw errors, URLs, tokens or passwords), retained the last safe stages in the test failure and stopped waiting unnecessarily after a completed failed sign-in. The real client remains disabled while this is investigated.

Follow-up CI for **d60b0f5** passed unsigned iOS compilation and the **real iOS secure-storage simulator check**, including restoration, logout deletion and expired/environment-mismatched/corrupt record rejection. This is Keychain/plugin evidence with fake identity/API, not iOS browser authentication. The later Android diagnostics showed the fixture page/PKCE checks passed but form submission was never reached. Updated only the browser test companion to fill/submit the validated fixture form through DOM operations instead of desktop input commands in Android Custom Tabs. Added an explicit missing-credential guard and an independent Android platform-vault run before browser authentication. Driver cleanup is now conditional on confirmed AVD ownership, including failed preflight paths; missing-emulator denial was checked locally. These latest Android changes still require hosted runtime evidence.

Added and executed an isolated Chromium/CDP companion check: valid fixture login/logout DOM submissions succeed, submitted credentials match only in server memory, and a missing nonce denies any further credential POST. It uses its own ephemeral browser/server/port and generated credential; raw failures are suppressed. This preflight now runs before the native browser companion, with an explicit loopback CDP port for the real emulator. It validates test-driver behavior, not native OAuth or backend isolation.

Local Android 35 reached boot completion, mounted storage and Chrome 124 CDP with emulator 37.1.11, but System UI became unresponsive again. The owned emulator was stopped; that run did not reach successful native assertions. A separate fixture-startup race returned 503 immediately after the test API began listening. Added a bounded thirty-second retry for startup 503 only, preserving strict outage/status assertions and failing other responses immediately. The subsequent local fixture initialized successfully. Android native CI remains the independent KVM validation path; hosted results are recorded after observation.

### Verified Android native and platform-storage evidence

Observed [35df653 hosted CI](https://github.com/nexaconnect12-lab/merchora-platform/actions/runs/48248717242): **all five jobs succeeded**. The dedicated Android/KVM job passed the real platform-vault scenario and the real **AppAuth/Chrome/Keycloak native flow: 1 passed, 0 failed/skipped** (3 minutes 28 seconds reported .NET scenario duration). The native flow verifies S256/state/nonce/exact redirect before fixture credential submission, 21 owned stores across pages with foreign exclusion by expected counts, freshly authorized detail, controller recreation using real secure storage, token-free provider confirmation/local deletion and unchanged business table counts. The iOS job passed unsigned compilation and the real Keychain/plugin simulator scenario. The standard suite separately passed 15 live cases with 1 explicit native skip; backend/web and Android build/unit jobs also passed. Job-owned emulator/simulator/Compose cleanup succeeded.

The successful browser companion uses only DOM submission on the validated fixture form, avoiding the desktop input-command stall observed in Android Custom Tabs. An additional isolated Chromium companion preflight now verifies that submission path and nonce denial locally before native execution; it does not replace native authentication. No production authentication logic, schema, real client, real user, permission or business record was changed. Native restoration evidence covers a recreated controller, not an OS process restart or physical hardware.

The Android native validation gate and iOS platform-storage/build gates now have positive hosted evidence. **Real iOS system-browser login/callback/provider logout remains unexecuted**, as do physical-device and release checks. The main mobile client therefore remains disabled in this delivery; full Phase 1/application activation is not claimed. The later companion-preflight follow-up has its own hosted run and must not be conflated with the directly observed implementation above.

Verified [final code follow-up 3395276 on hosted CI](https://github.com/nexaconnect12-lab/merchora-platform/actions/runs/48250000294): **all five jobs succeeded again**, including the added isolated companion preflight, real Android platform vault and native authentication/private discovery/restoration/logout scenario, actual iOS simulator Keychain check, unsigned iOS build, Android builds/unit checks, backend/web checks and standard live suite. This is the final code validation reference for the slice; this documentation-only close-out introduces no further behavior change.

Final local privacy/operations review: main profile/seller/store/configuration counts **0/0/0/0**, generated schemas/test realms **0/0**, only seller-web active among six public apps, and API/gateway/web health **200/200/200**. The Windows test emulator and owned test processes/forwards were stopped; SDKs, AVDS, generated Kotlin metadata, screenshots, build output and credentials remain ignored. The next recommended implementation slice is the real iOS system-browser/provider flow against trusted HTTPS, before reviewed mobile activation and mobile onboarding.

## iOS system-browser validation infrastructure — 2026-12-09

Added a dedicated simulator-only XCTest target/scheme and sixth hosted CI job. It builds the production Flutter app, drives actual provider login/callback/logout, private list/detail/pagination and OS process restoration. The job uses checksum-verified Keycloak 26.4.7/Java 21, a generated realm/user, short-lived localhost HTTPS and a CA trusted only by its cloned simulator. Its API is explicitly synthetic/read-only and validates real signed Keycloak tokens; backend isolation is still covered separately by the real Android/backend suite. See ADR 0011 and the mobile runbook.

Executed locally: **14 Node tests passed** (including two new fixture security cases), route generation/TypeScript passed, and the disposable Docker protocol preflight passed strict trust denial/acceptance, real S256 authorization/code exchange, signed private reads, invalid-token/write denial and confirmed provider logout. A relative logout-form URL found in the first preflight was corrected and the check rerun successfully. The generated realm/container/certificates were removed; main clients and business records were not touched. Native Xcode execution requires hosted macOS and is **pending at submission**; no iOS browser pass or real mobile activation is claimed yet.

The intended next step is to observe and repair any hosted native failures, record concrete evidence, then review exact development activation. Physical devices, production TLS/claimed links, signing/distribution and mobile onboarding remain later work. The real mobile client and all app templates stay disabled.

The initial hosted iOS attempt for `2c41d43` passed fixture/TLS setup and simulator creation but failed during public Flutter build configuration before native UI execution. Added bounded diagnostics only to credential-free dependency/build steps to identify the concrete setup failure. This attempt is not passing iOS browser evidence; backend/web and standard live-security jobs passed independently.

The diagnostic retry `b94ea93` failed earlier during first-time dependency restoration without a matched compiler/package diagnostic, and reported a cleanup failure. Extended fresh-toolchain restore/configuration deadlines, added fixed timeout/exit reporting and safe public download progress, and terminate an owned command's process group before cleanup on timeout. Native execution remains unproven until a successful observed run.

The initial commit's separate pull-request run reached the production app and provider-login stage before failing, so Xcode target compilation and app launch have also executed successfully. Added the system authentication-consent host, a localhost-bound consent fallback and numeric-only UI/fixture diagnostics to distinguish a blocked consent surface, missing web fields and provider/network failure without exporting accessibility text or secrets. The same commit's pull-request iOS build/Keychain job passed; the browser flow has not yet passed.

For `400e498`, all five established jobs passed (backend/web, standard live, Android builds/unit checks, real Android native flow, and unsigned iOS/real Keychain). The pull-request browser run made **one valid S256/state/nonce/exact-callback authorization request** and reached provider fields, then failed before credential submission; no API read/logout pass is claimed. Its duplicate push run was cancelled for diagnostics while the pull-request run completed. Prior superseded runs were cancelled to release macOS capacity. Updated the driver to address SafariViewService before the app's remote accessibility mirror, added safe focus stages/source-line classifications, and wait for completed restoration on signed-out relaunch. No production authentication or certificate policy was changed.

### iOS secure-field driver correction — 2026-12-10

Continued the unresolved browser gate. The `36bad4b` pull-request run reached real provider fields, entered the username and tapped the password field, then failed during `secureTextField.typeText` before credential submission. The duplicate push run failed earlier waiting for accessible fields. Neither is passing authentication evidence. Changed only the UI driver to type through SafariViewService's focused descendant after requiring the browser keyboard, avoiding a new secure-field accessibility lookup during Password AutoFill focus handoff. Password visibility, clipboard, application authentication and TLS policy are unchanged.

Added bounded provider status/form-presence counters and allowlisted native interaction classifications without raw HTML, accessibility labels, provider exceptions or credentials. The local real-Keycloak preflight also passed with the app's exact `openid profile` scopes, `select_account` prompt and an iPhone user agent, including a 200 login form, actual PKCE exchange, signed reads, invalid-token/write denial and provider-confirmed logout. Resources were removed. The new secure-field correction still requires hosted native execution; the real mobile client remains disabled.

Both `e43872b` browser jobs failed before credential submission: three discovery requests succeeded with HTTP 200, but the authorization request received no upstream response and recorded a transport error; the identity process remained running. All five established push jobs passed, including the patched backend/web build, real Android flow and iOS Keychain. The observed boundary is the fixture's upstream authorization transport, not successful native authentication.

Added an anonymous real-Keycloak login-form warmup before simulator boot, excluded from native authorization counters. The warmup must return a 200 username/password form and submits no credentials. Each proxied request now uses a fresh upstream connection, response hop-by-hop framing headers are removed, the upstream deadline is bounded at sixty seconds, and timeout/reset/header-error classifications remain allowlisted. Restored the job JVM's 768 MiB maximum while preserving compilation/runtime separation; only a fixed memory-failure category may be emitted from JVM output. **15 Node tests and JavaScript syntax/diff checks passed**. Warmup/transport behavior still requires hosted execution; no native browser pass or mobile activation is claimed.

The `ef16e90` push browser run **typed the password and submitted the real provider form**, confirming the secure-field interaction progressed. It then failed waiting for the private-store screen; no successful callback/token/API/logout result is inferred. The pull-request browser run failed earlier with zero authorization requests, demonstrating intermittent setup/discovery behavior. Reordered the runner to compile before starting the identity JVM and booting its cloned simulator, reduced the job-only JVM heap/CPU allocation, and added a pre-login HTTPS discovery/liveness check. This reduces resource overlap without claiming memory pressure as a proven root cause.

Added bounded in-memory fixture-credential comparisons, exact code/state redirect counts, public S256 token-request/response counters, transport/discovery diagnostics and fixed app-state flags. Raw values/HTML/callbacks/tokens are never emitted. Planned realm names are constrained to the generated fixture namespace before I/O; **15 Node tests passed**, including real-realm/path rejection, and JavaScript syntax/diff checks passed. The new sequence and counters require hosted runtime validation. Local Docker remains stopped, so no new real-provider preflight pass is claimed for this follow-up.

### Real protocol recheck — 2026-12-10

Both `150630c` browser runs verified the username before password entry, then observed a changed username and empty secure input after parent-application typing; no form POST was made. Switched secret typing and Return fallback to the secure element itself, so XCTest requires that field's keyboard focus, and prefer the keyboard toolbar's Next control before coordinate fallback. Native success is still pending. The push run had zero transport errors after warming five provider resources; the pull-request run recorded resource timeouts, which remain diagnosed separately from input routing.

Closed a command-runner timeout gap: normal process exit now permits only a one-second output drain if inherited pipes remain open, and deadline termination settles after a bounded five-second process-group cleanup even without a close event. Raw command/provider output stays filtered. JavaScript syntax/diff checks passed; the actual native rerun is required before recording a pass.

The `a69e576` Android native push job failed during the first Gradle download with `ConnectException` before executing storage tests. The next `150630c` Android job passed platform storage but failed before native application phases. Found that the job's first Flutter build used the default Gradle home while the driver switched to a separate cold project cache. Aligned the job with that existing project-scoped cache and added fixed network/build classifications to the privacy-filtered driver/test error summary. This removes a redundant cold download; the second failure's exact cause is not claimed without the new diagnostics. Native Android is retried by the next normal CI run.

Cache/diagnostic follow-up validation: PowerShell parsing passed; .NET Release build completed with **0 warnings/errors** and **59 deterministic tests passed**. Native runtime evidence remains a separate hosted check.

The `a69e576` pull-request run failed its explicit username-value check before submission; no credential POST/callback/token request was made. It also recorded an upstream timeout, while the duplicate push run timed out on upstream requests before fields became accessible. These failures remain open native evidence, not passes. The driver now scrolls fields above the keyboard/accessory area, taps the text area's left quarter, types through the browser, verifies the username before entering the secret, and requires the password input to remain secure. Submission uses the visible Go key with Return fallback; diagnostic field names avoid password-key redaction and contain only flags.

Extended anonymous warmup to require and fetch the provider's same-origin CSS/JS/link resources, bounded to 32 files and 8 MiB per static response. This prepares rendering dependencies before simulator boot; remaining upstream timeouts are classified by request kind without raw paths/queries. The real Docker protocol preflight passed with this resource warmup, and **15 Node tests plus JavaScript syntax checks passed**. The stock provider theme/form and all native OAuth/session checks are preserved. Hosted validation of the updated focus/asset handling is pending.

The `1b9fb81` pull-request browser run passed anonymous warmup, real discovery and native form loading in approximately ten seconds, with **zero transport errors**. It entered fields and tapped Sign In, but **zero credential POSTs** reached Keycloak and the form remained present. This is a browser input/submission failure before callback or token exchange. Replaced the potentially keyboard-covered web-button tap with the focused field's Return action, checking the public fixture username and reporting only masked-field presence/unknown flags. The provider still validates the actual generated password; no form prefill, authentication mock or credential bypass was introduced. The corrected native submission remains pending hosted execution.

Started the already-installed Docker Desktop for the updated protocol check. The `1b9fb81` preflight passed against its separate real Keycloak container: anonymous warmup with **zero native authorization requests**, strict untrusted/trusted TLS checks, accepted fixture credentials, exact code/state callback, public S256 token exchange, signed private reads, invalid-token/write denial and provider-confirmed logout. Its generated realm, container and certificates were removed; no containers remained running after cleanup. This is protocol/fixture evidence, not a native iOS browser pass. The hosted native run remains pending at this recording point.

### Native callback and private-screen handoff — 2026-12-10

The `9b5bd8c` push run accepted the actual fixture credentials (302), returned the exact code/state callback, completed one valid public S256 token exchange (200), and made two authenticated HTTPS fixture API reads with zero denials or transport errors. The secure-element typing correction is therefore exercised successfully. The UI test then failed finding the private-store heading through a static-text-only selector. Its duplicate pull-request run failed earlier waiting for provider fields; intermittent browser accessibility readiness remains separately recorded. All five established jobs passed in both runs, including real Android authentication/restoration/logout and iOS Keychain.

Updated private-screen selectors to tolerate Flutter accessibility roles and reactivate the still-running main app only after the system browser leaves the foreground. The driver requires process survival at callback handoff. Strengthened final assertions to require exactly one authorization/token exchange across process restoration, a real provider logout confirmation POST with 302 custom callback, cleared-storage error absence and signed-out process relaunch. No application authentication, TLS or business authorization behavior changed.

Validation: **15 Node tests**, JavaScript syntax/diff checks and the real disposable Docker/Keycloak protocol preflight passed, including the new logout confirmation/callback counters. The fixture's synthetic read-only API is not backend tenant-isolation evidence. Hosted execution of the handoff correction and full native restoration/logout gate remains pending; real mobile stays disabled.

The `cbcfbd6` pull-request run repeated the complete credential/code/token/two-read success with zero transport errors, then failed the browser-process background wait. SafariViewService can retain a foreground process state after its remote web view closes. The handoff now also accepts a closed browser web view with the main app foregrounded, still requires a surviving main process, and diagnoses a failed wait. Actual private-screen/restoration/logout assertions remain mandatory; this correction requires hosted execution.

The `b60124c` push run reached accepted credentials and an exact code callback, but a native alert remained over the live browser and no token request followed. Added only narrowly matched password-save dismissal (`Not Now`) and Merchora-named `Open` confirmation during callback handoff, with fixed numeric prompt classifications. The alert's actual kind is not inferred from its presence; hosted flags must establish it. The duplicate iOS run timed out on upstream authorization before fields. Both runs passed backend/web, standard live, Android builds and iOS Keychain; their Android native jobs failed before application phases (the PR run explicitly received Maven HTTP 429). These are failed attempts, not a full native pass.

## Security review and limitations

### CI dependency advisory follow-up — 2026-12-10

The `ef16e90` push run failed .NET restore with NU1903 for the existing transitive `Microsoft.Bcl.Cryptography 10.0.2`, following the updated [GHSA-jhxf-6qff-p2jg advisory](https://github.com/advisories/GHSA-jhxf-6qff-p2jg). Pinned the advisory's patched **10.0.16** directly in the API, covering its test-project consumers. Local restore and Release build passed with **0 warnings/errors**, and **59 deterministic tests passed**. No audit suppression, SDK/runtime installation or application behavior change was used. Existing local .NET runtime 10.0.11 still requires a separate patched-runtime update before deployment; the package override is not a host-runtime upgrade.

The optional local Docker preflight rerun on this date stopped before fixture creation because Docker Engine is not running. The prior successful protocol preflight remains recorded above; no new local protocol pass is claimed. Hosted iOS browser execution continues independently of local Docker.

Reviewed JWT audience/issuer validation, exact membership scope, default denial, separation of approval/publication, disabled unconfigured clients, loopback bindings and credential handling. No real credentials, production signing material or provider keys were added. Environment templates contain explicit placeholders; local `.env`, local settings and outputs are ignored. Delivery requires a staged-content review before every commit.

Private business/store labels are returned only by authenticated owner-scoped endpoints; store reads additionally require store membership. The offline signing key is deterministic test-only material, confined to the test assembly. Public app and admin clients are not production-ready. No paid AI, live commerce, public exposure, billing, marketplace calls, 3D or AR was enabled.

## Blockers and next recommended task

Docker/scope blockers are resolved. Sandboxed runtime/network/test operations used approved execution outside the sandbox. Real Chromium seller-web callback/session/logout and backend live checks pass. Only the reviewed exact-loopback seller-web client is enabled; other five apps/admin remain disabled. Production TLS/shared sessions/refresh/back-channel logout, iOS system-browser/physical-device validation, key rotation, administrator MFA and release operations remain later gates. No public exposure or live commercial integration was activated.

Next recommended slice: validate the real iOS system-browser PKCE login/callback and provider logout against a trusted HTTPS test identity/API environment. Android native flow and Android/iOS platform-storage checks now pass on hosted runners; Windows emulator reliability remains unresolved. Keep real mobile disabled until the remaining required browser/activation gate is reviewed, then proceed to mobile onboarding/store setup. Stores remain unpublished; release limitations remain in [risk register](RISK_REGISTER.md).
