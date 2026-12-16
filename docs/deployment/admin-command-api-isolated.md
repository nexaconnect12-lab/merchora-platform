# Isolated Admin command API and PostgreSQL gate

Scope: [ADR 0025](../architecture/decisions/0025-isolated-admin-command-api.md), implementing the API part of the [ADR 0024 workflow](../security/admin-decision-workflow.md). This is generated-fixture execution only. No shared client/database activation, real reviewer/decision, production reason or publication is authorized.

From the repository root with Docker and pinned .NET/Node prerequisites:

```powershell
dotnet build Merchora.slnx -c Release -m:1 -p:MSBuildEnableWorkloadResolver=false
node scripts/test-admin-commands.mjs --no-build
node scripts/test-verification-database.mjs --no-build
```

Expect **eight command API/PostgreSQL scenarios**, zero skips, successful exit and owned-container cleanup. The existing eight persistence/read scenarios are a separate regression gate. Build before starting any live Admin host on Windows. The command runner creates a new `postgres:17.7` container without volumes via the existing owner-label/loopback helper, supplies its random owner password only via environment, and suppresses raw test output. It forwards only fixed case identifiers/counts; never upload private diagnostics or connection environment. Cleanup failure fails the gate. This gate uses TestServer and synthetic signed JWTs, not a real identity service, network gateway or browser command.

Each scenario generates its own schema, three non-owner login roles/passwords, issuer pair, seller/case/conflict graph and artificial completed-review facts. A fixture owner applies existing migrations/provisions explicit privileges before host startup, then seeds generated relationships. Runtime never receives owner credentials in request DI. No completion/provisioning endpoint is exposed. Tests deliberately mutate fixture grant/readiness/status facts only through the owner; real decisions remain unauthorized. All unrelated business/private settings/publication rows are checked unchanged.

## Private isolated process settings

| Setting | Required boundary |
| --- | --- |
| VerificationAdministration:Enabled / Authority / Client | Existing enabled isolated Admin scheme; exact generated `https://localhost:<port>/realms/merchora-mfa-admin-<FixtureId>` and `fixture-admin-web`. |
| Identity:Authority | Same identity origin, exact generated `merchora-mfa-public-<FixtureId>` realm, never the Admin/public shared development realm. |
| VerificationCommands:Enabled | Explicit true; default false leaves no command/context/receipt routes, command DI or writer. |
| VerificationCommands:FixtureId | Exactly 32 lowercase hex characters, matching every generated realm/schema/role. |
| ConnectionStrings:Platform | 127.0.0.1 explicit port, `admin_disposable`, schema `admin_stack_<id>`, role `admin_reader_<id>`, generated 64-hex password. |
| ConnectionStrings:VerificationReceipts | Same endpoint/schema, distinct `admin_receipt_<id>` role; reader-table SELECT plus ledger SELECT only. |
| ConnectionStrings:VerificationCommands | Same endpoint/schema, distinct `admin_writer_<id>` role; explicit existing writer privileges only. |

Do not copy these into shared environment files. Enabling requires VerificationTesting and passes read-only startup privilege checks under each login. Missing roles/schema/migration tables, owner powers, extra table/column access or schema creation fail startup. Connections are normalized with pooling off, bounded deadlines and private detail/parameter logging off; there is no runtime repair/fallback. A database operator can still change privileges after startup, so production operational authority remains a separate gate. This is not isolation from a malicious database owner or operating-system operator.

## Implemented paths and failures

All paths start `/api/admin/seller-verifications/{sellerId}` and use the exact separate Admin signed-MFA/read scheme. GET `/decision-context` returns `{sellerId,caseId,status,revision,actions}` with lossless revision string. POST `/decisions` takes exactly `{operationId,caseId,expectedRevision,command,reasonCode}` as bounded JSON strings. GET `/decisions/{operationId}` returns only `{receipt}` after current original-actor read/target checks. No body/query is accepted for GET; no query is accepted for POST. The [wire contract](../security/admin-decision-workflow.md) fixes canonical UUID/revision/code bounds and minimal receipt fields; existing read projections are unchanged.

First commit and exact replay return 200 with `{receipt,replayed}`. Revoked/missing reviewer/read coverage gives 403; hidden/missing/ineligible/conflicted/mismatched targets or unauthorized receipt actors give generic 404. Bad schema/reason gives 400; media 415, bytes 413, revision/transition/readiness or changed operation binding 409, rate limit 429 and dependency/timeout failure 503. Missing/invalid token profile is 401. Error JSON contains only a fixed `error` code. Never infer noncommit from a failed or lost HTTP response; explicit receipt lookup is required. A not-yet-visible receipt does not prove an in-flight operation cannot commit.

Only `fixture_approve`, `fixture_reject`, `fixture_suspend`, `fixture_reopen` are configured inside the isolated command service. They test engineering mechanics, not eligibility/evidence or a real policy. The ordinary production reason catalog remains empty. Context/readback GETs do not change business records; new POSTs can change only the generated seller status/revision and append its ledger event atomically. A previously committed exact replay needs current read access plus original actor binding, even after command permission is removed; an uncommitted/new operation still needs current command roles/grants and supported reason.

The BFF default mode remains read-only with its original GET-only allowlist. [ADR 0026](../architecture/decisions/0026-isolated-admin-bff-decisions.md) now adds separately guarded prepare/confirm/intent/receipt UI and controlled browser tests; see [its runbook](admin-command-bff-isolated.md). Real Keycloak command-role mappings, browser intent CAS and uncertain-result workflows, command transport through Kestrel/YARP, sink/load/hard-kill recovery, real reviewer lifecycle/criteria and activation remain unexecuted/unimplemented gates. The older real-provider/read-browser gates remain separate regressions. CI now includes the owned command gate; hosted success must be observed before claiming it.
