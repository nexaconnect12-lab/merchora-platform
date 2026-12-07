# Implementation status

Updated: 2026-12-07, Asia/Singapore. Approved scope: Phase 0 only.

## Repository inspection

Working directory: `D:\DevOps\merchora-platform`. Branch: `feature/product-studio-foundation` (already selected; no switch needed). Origin: `https://github.com/nexaconnect12-lab/merchora-platform.git`. Existing branches: main, develop, feature/product-studio-foundation and matching remote-tracking branches. Initial working tree was clean and contained only a one-line README. No earlier application code, role files or conflicting architecture documents existed.

The initial implementation session left the foundation uncommitted and performed no pushes, merges, resets or branch mutations. The owner subsequently authorized committing and pushing after each completed implementation slice. This first delivery packages the foundation together with the standing workflow amendment; Git history and the remote branch record its delivery state. Local build/test output remains ignored. No merges, resets or force-pushes are authorized.

## Delivered foundation

| Area | Implemented | Remaining |
| --- | --- | --- |
| Architecture | .NET 10 solution; domain/application/infrastructure/API layers; YARP host; ADR | Extract contexts only when justified |
| Studio | Tenant/store-scoped domain drafts, provenance, confirmed-fact protection, edit invalidation and explicit review approval | Persistence, capture, gallery and draft APIs in Phase 2 |
| AI/media | Provider-independent contracts, deterministic recognition, usage/cost metadata, versioned asset metadata | OCR/processing adapters, private storage, uploads, configurable provider selection and limits |
| Identity | JWT bearer integration; shared public realm and seven clients; isolated disabled admin realm | Exact callbacks, secure web sessions, SMTP/social providers, live PKCE/JWKS validation; admin MFA verification |
| Authorization | EF membership query binding issuer+subject+tenant+store+permission; protected probe API | Full tenant/store aggregates, trusted onboarding and membership administration in Phase 1 |
| Database | Npgsql EF model, initial migration/snapshot, local EF tool, generated SQL; migration applied to local PostgreSQL and repeat application verified | Exercise PostgreSQL constraints and tenant isolation with live integration tests |
| Infrastructure | Running loopback PostgreSQL/Keycloak Compose, separate identity DB, volumes; public realm discovery/JWKS verified | Complete real PKCE/JWT and administrator MFA validation |
| API operations | Liveness, DB-connectivity readiness, development OpenAPI, per-process rate limit | Schema/dependency readiness, durable audit and telemetry export |
| Quality | Domain, mock, relational authorization, HTTP and offline JWT tests; CI and verification script | Verify hosted CI after delivery; real dependency/device tests |
| Documentation | Agreement, single roadmap, 13 roles, architecture/requirements, 14 modules, five platform guides, three channel integration plans | Update continuously as each later feature is delivered |

This is a minimal buildable foundation, not a complete implementation of all Phase 0 production controls or future features. Phase 0 remains open for live infrastructure/authentication validation. No subsequent phase was started.

## Build results

Executed `dotnet restore Merchora.slnx -m:1 -p:MSBuildEnableWorkloadResolver=false` successfully with approved network access. Executed `dotnet build Merchora.slnx -c Release --no-restore -m:1 -p:MSBuildEnableWorkloadResolver=false`: **succeeded, 0 warnings, 0 errors**, six projects.

The SDK is 10.0.400. `dotnet --info` could not inspect Windows workload services under the sandbox; compilation is independently verified. Multi-node sandbox restore initially exited without useful diagnostics; single-node restore revealed blocked NuGet DNS, resolved using approved network access.

## Test results

Executed `dotnet test Merchora.slnx -c Release --no-build -m:1 --logger trx --blame-hang-timeout 45s` outside the sandbox after the sandboxed test host stalled: **6 passed, 0 failed, 0 skipped**. The stalled run was stopped. Tests cover confirmed facts, approval prerequisites/invalidation, deterministic mock behavior/cancellation, identity/tenant/store/permission denial, API 401/403/200 behavior, health/OpenAPI, and JWT signature/issuer/audience/lifetime validation with an offline signing key.

These six automated tests use SQLite and offline/test authentication. Subsequent live startup checks are recorded below; no complete PKCE/JWT, mobile, emulator, physical-device or hosted CI success is claimed. Test results and runtime logs are local and ignored by Git.

## Configuration and migration checks

Executed `docker compose --env-file infrastructure/.env.example -f infrastructure/compose.yml config --quiet`: passed. Generated the initial migration and idempotent `infrastructure/platform-schema.sql` without a database. Executed `dotnet ef migrations has-pending-model-changes --project services/platform/Merchora.Infrastructure --configuration Release --no-build`: no pending model changes.

Compose syntax validation does not prove container startup or Keycloak import behavior. The SQL file is generated for review from EF migrations; regenerate it after schema changes, and apply migrations through EF rather than maintaining a second schema manually.

At initial foundation delivery, registry manifest inspection confirmed that `postgres:17.7` and `quay.io/keycloak/keycloak:26.4.7` existed, but the images had not yet been pulled or started. All local Markdown links resolved and source JSON parsed successfully. `git diff --check` passed. That delivery contained 88 new files and one modified README, including 43 documentation files and 13 role instructions. Subsequent live startup is recorded below.

## Local service startup — 2026-12-07

The owner started Docker Desktop's Linux engine and requested service startup. Created `infrastructure/.env` with cryptographically random local development passwords, verified Git ignores it, and did not print or commit credentials. Pulled the pinned images and started the Compose stack. Both PostgreSQL containers reported healthy; Keycloak's public discovery and signing-key endpoints responded, advertising `http://localhost:8080/realms/merchora` and two signing keys.

Read-only inspection of Keycloak's database confirmed the public realm enabled, admin realm disabled, all seven expected public clients imported, and all six app clients disabled while the API bearer client remains enabled.

Applied `20261207102256_InitialStoreAuthorization` to PostgreSQL. Repeated EF database update: database already up to date. Inspected the live `StoreMemberships` schema and its unique issuer/subject/tenant/store index. The initial empty database logged a missing migration-history lookup before EF created and applied its schema successfully; the repeat completed without applying changes.

Started the already-built Release API and gateway as hidden host background processes with ignored `development.stdout.log` / `development.stderr.log` files in each project directory. API and gateway listeners were verified on `127.0.0.1` ports 5100 and 5000 respectively. API liveness, database readiness and OpenAPI returned 200; gateway liveness returned 200. The protected Studio access endpoint returned 401 for anonymous requests both directly and through YARP.

Current development endpoints: Keycloak `http://localhost:8080`, API `http://127.0.0.1:5100`, gateway `http://127.0.0.1:5000`, PostgreSQL `127.0.0.1:5432`. Identity PostgreSQL has no published host port. No clients were enabled, test users created, memberships granted or external integrations activated. Host API/gateway processes will need restarting after a reboot; containers retain their database volumes.

## Security review and limitations

Reviewed JWT audience/issuer validation, exact membership scope, default denial, separation of approval/publication, disabled unconfigured clients, loopback bindings and credential handling. No real credentials, production signing material or provider keys were added. Environment templates contain explicit placeholders; local `.env`, local settings and outputs are ignored. Delivery requires a staged-content review before every commit.

Private business fields are not exposed by any current endpoint. The offline signing key is deterministic test-only material, confined to the test assembly. Public app and admin clients are not production-ready. No paid AI, live commerce, public exposure, billing, marketplace calls, 3D or AR was enabled.

## Blockers and next recommended task

The previous Docker-engine blocker is resolved. Sandboxed access to the Docker named pipe was denied, so startup and verification used approved execution outside the sandbox. Local containers, PostgreSQL migration execution, realm discovery/JWKS and API/gateway smoke checks now pass. End-to-end PKCE/JWT, trusted-membership isolation against PostgreSQL and administrator MFA validation remain open.

Next task: complete the remaining real authentication and tenant-isolation checks in [the local integration checklist](testing/local-integration-checklist.md). Keep this work in Phase 0. After those checks pass and the owner approves Phase 1, implement idempotent issuer+subject profiles and trusted tenant/store onboarding. See [risk register](RISK_REGISTER.md) for unresolved production requirements.
