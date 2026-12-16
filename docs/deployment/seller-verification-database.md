# Seller verification database gate

Scope: [ADR 0019](../architecture/decisions/0019-disposable-verification-persistence.md) implements an **unregistered** persistence adapter. It has no HTTP route, admin authentication scheme or real reviewer provisioning. Do not apply this slice to shared databases or use real seller/reviewer information. Stores stay unpublished and the admin realm remains disabled.

## Execute the disposable gate

Prerequisites: the repository's pinned .NET SDK/tool restore, Node and a running Docker engine with PostgreSQL 17.7 available. From the repository root:

```powershell
dotnet build Merchora.slnx -c Release -m:1
dotnet test Merchora.slnx -c Release --no-build -m:1 --filter 'Category!=Live'
node scripts/test-verification-database.mjs --no-build
dotnet ef migrations has-pending-model-changes --project services/platform/Merchora.Infrastructure --configuration Release --no-build
```

Omit `--no-build` on the Node command to let its test command build. The gate now expects eight successful database tests and rejects skips, including the separately added SELECT-only read role and real UUID continuation coverage from ADR 0021. It does not use Compose, `.env`, Keycloak, shared connection strings or a persistent volume. It starts a uniquely labeled PostgreSQL 17.7 container bound to an allocated IPv4 loopback port. Random credentials are passed through process environment, never command arguments or retained artifacts.

Each test creates one generated schema and dedicated NOINHERIT runtime role. A migration-owner connection applies the pre-slice schema, seeds a synthetic Verified seller, upgrades and verifies status preservation/revision zero. Further fixtures are generated through that owner only. Tests invoke the same unregistered adapter under the separately restricted runtime login; they never use a database-owner connection as runtime evidence.

The gate checks five edges and revision-bound review completion, two competing commands, simultaneous exact submissions, replay/lost-response readback, changed actor/target/payload bindings, current read-only replay, revoked grants, exact conflict relationships, lock-wait revocation and authentication expiry, status/audit rollback, audit UPDATE/DELETE/TRUNCATE denial, meaningful grant/declaration/case mutation denial, unrelated table/schema denial, migration repeat and disposable down/up. Public deterministic regressions run separately. Assertions require exact effects on the synthetic business graph and no store publication.

Schema/role teardown is restricted to the generated names. Container removal first checks the exact generated ownership label. Cleanup errors fail the gate. SIGINT/SIGTERM stop the active child and request normal cleanup; forced process/host termination cannot guarantee finally handlers. Normal success and assertion-failure cleanup were executed; hard interruption, scope-tamper and cleanup-failure injection are not yet validated. If interrupted forcibly, inspect the **specific recorded container name and ownership label** before removing it; never enumerate/delete arbitrary containers or shared resources.

## Future deployment boundary

Migrations contain no seeds or runtime-role credentials. `VerificationRuntimePrivileges.GrantAsync` is an explicit operator helper for a new dedicated, unprivileged role; it is not DI-registered, called by migrations or applied to shared services here. It refuses broad/owner/inherited/member or previously table-privileged roles and does not repair existing principals. Verify database/PUBLIC grants, role memberships, schema ownership, functions and secret handling before separately reviewed deployment.

Runtime grants are restricted to SELECT on grants/declarations/seller/case/tenant, UPDATE on non-authorizing lock markers, UPDATE on seller status/revision, and ledger SELECT/INSERT. Lock markers exist because PostgreSQL row locks need column UPDATE privilege; changing them cannot change authorization. Ledger UPDATE, DELETE, TRUNCATE, schema CREATE and meaningful grant/declaration/review editing are denied in executed tests. The runtime role is trusted application infrastructure with access to internal review data; API policies must still enforce exact identity/conflicts. It is not itself a per-human authorization boundary.

Migration rollback removes the ledger/revision schema. The executed down/up is safe only in an empty/generated fixture; **never roll back a populated real ledger as routine recovery**. Retention, backup/restore, preserving revisions/operation bindings and post-restore privilege tests need a future operational plan. No production migration, credentials, real decisions, reviewer enrollment or administrator activation is authorized by this runbook.

Disposable browser MFA and isolated .NET read APIs are now validated under ADR 0020/0021; see [read API runbook](admin-verification-reads.md). Next recommended work is isolated Admin BFF/read-only UI/session and gateway integration. Follow [the acceptance matrix](../testing/seller-verification-administration.md); real API/BFF and activation remain later gates.
