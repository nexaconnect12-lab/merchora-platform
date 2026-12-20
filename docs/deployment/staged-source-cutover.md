# Disposable staged source cutover

Scope: [ADR 0053](../architecture/decisions/0053-staged-source-cutover.md). Never apply this rollout to shared resources. No command enables a scope.

```powershell
dotnet build Merchora.slnx -c Release -m:1
dotnet test tests/Merchora.Tests -c Release --no-build --filter "Category!=Live"
dotnet ef migrations has-pending-model-changes --project services/platform/Merchora.Infrastructure --configuration Release --no-build
node scripts/test-review-persistence.mjs --source-cutover --no-build
node --test apps/seller-web/tests/source-provider-contract.test.mjs
node apps/seller-web/tests/run-source-provider-network.mjs --cutover
```

Build the **whole solution** before the genuine runner: its private control host loads the test assembly from its own output directory. The runner intentionally uses prebuilt assemblies. Docker, OpenSSL and Playwright Chromium and the existing pinned dependencies are prerequisites. There is no host trust installation or real person/source enrollment. Run at most two PostgreSQL drivers concurrently to avoid fixture contention. Raw framework/SQL/token/private assertion diagnostics remain suppressed by the drivers.

The owned gate provisions fresh exact narrow profiles, seals bindings, stages an immutable off marker, retires old credentials and drains their connections before recording coverage. A deliberate missing-role test proves partial retirement cannot undo the quarantine. Only the generated source service and a SELECT-only unregistered read probe participate. Old BFF/session/broker/legacy/supplier/outbox/recovery processes are absent; generated privileges are retired and representative read/write routes return 404. This is not evidence of active BFF cache draining or external acknowledgments. Scope coverage facts are private owner observations; they do not create authority or activate a host.

The generated schema metadata companion is deny-only and schema-wide. Do not remove it, reenable retired logins, regrant privileges or transplant encrypted bindings as recovery. Inspection detects missing companion/reopened roles and refuses complete coverage. All scope rows remain off even if all observations exist. Retirement's connection termination is intentionally irreversible within the fixture and is not described as transactional rollback. Cleanup closes hosts and connections before deleting only exact owned schema/role/container/artifact resources using existing ownership checks. Recovery manifests remain blocked; no cursor can claim external/provider success.

Local evidence for this slice is recorded in [implementation status](../IMPLEMENTATION_STATUS.md). The 18 new PostgreSQL cases cover exact staging/conflicts, finite names, existing/fresh credential fences, column privilege removal, failed staging/resume, immutable evidence, lost companion/reopened-role detection, raw activation/history/downgrade rejection, empty migration round trip, source-bound reads, wrong keys/missing bindings, actor/completer/receipt dependency checks, a withdrawal between read passes and guarded strict withdrawal after all-path fences. Concurrent exact staging and companion-less raw marker commits are also tested. Five new deterministic inventory cases cover all actions and missing/duplicate/unknown/blocked evidence. Genuine mode adds a ninth phase after the eight original provider phases; cleanup is a separate required pass. Registered CI is not a hosted pass.

Corrected attempts: strict fixture tokens initially exceeded their 120-second lifetime by one second and a known-completion test omitted `/context`; both were fixed without loosening validation. Wrong-key testing exposed an uncaught authenticated-decryption exception; reads now return an unavailable result. An initial genuine attempt used a stale private-host test assembly and rejected the new finite control command; the full solution rebuild is required. Concurrent retirement initially exposed a PostgreSQL catalog DDL race; a connection-scoped advisory lock now serializes the complete marker/retirement/drain operation. Failed attempts and cleanup failure indicators are excluded from successful evidence.

Next: separately integrate source-bound completion writes and exact replay/receipts under canonical dependency locks, prove both withdrawal orderings and audit rollback, and leave all nonparticipating paths fenced. S4 active managed workflows and S5/S6 real consent/external/operator gates remain open; Phase 1 Seller scope is unchanged.
