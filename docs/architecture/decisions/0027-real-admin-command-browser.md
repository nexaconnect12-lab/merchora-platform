# ADR 0027: Complete disposable Admin command-browser validation

Date: 2026-12-16. Status: accepted for generated isolated validation only.

The owner requested the complete command-browser gate after [ADR 0026](0026-isolated-admin-bff-decisions.md). Separate controlled BFF and API/PostgreSQL results cannot establish one genuine MFA, signed-role, browser, transaction and recovery chain.

Extend the existing owned provider/browser runner with `--bff --postgres --commands`. Create a fresh generated Keycloak realm/client, command reviewer and independent read-only reviewer, a separately generated public realm and an owned PostgreSQL container without volumes. Provision three non-owner runtime roles and generated review-ready business facts through the private console fixture owner before serving requests. Owner credentials never enter request DI or HTTP provisioning routes. No runtime application behavior, schema, dependency or shared configuration changes are required.

Use production Next.js, Chromium, scoped localhost TLS, actual YARP/Kestrel, Keycloak metadata/JWKS validation and PostgreSQL. Independently verify the real reviewer/read-only tokens and exact API role sets. The command fixture alone grants four command/read roles to its reviewed client/reviewer; the ordinary read fixtures and alternate client retain only read. Both existing default-off switches remain required. Never weaken authentication freshness or rate limits for the gate.

After each scenario, compare the complete unrelated business graph/private settings/case rows and verify the exact operation set, ordered transitions/revisions, original actor/case/tenant, assurance/freshness, reasons and audit/state correspondence. Recheck actual runtime role privileges. All five allowed edges, duplicate claims, competing revisions, stale review readiness, explicit recovery, revocation and original-actor/current-read replay must be demonstrated. Stores remain Unpublished.

One-shot owned API-edge faults either refuse a POST before forwarding, drop a real successful response after Kestrel/PostgreSQL commit, or hold that successful response while terminating/restarting the owned Next process with its original encrypted database/key. These are real committed decision effects with injected transport loss; they do not establish PostgreSQL server power-loss or SQL commit-ack interruption. A missing receipt stays uncertain and retry uses the original operation/binding. Normal GET/reload/restart never dispatches.

Only fixed stages/categories/counts are emitted. No screenshots, HAR, traces, raw provider/framework exceptions, credentials or private payloads are retained. Cleanup uses existing owned container labels, process handles and protected-directory markers and fails the gate on removal errors. Hard-kill of the entire driver and orphan recovery remain separate.

See the [runbook](../../deployment/admin-command-browser.md) and [AD matrix](../../testing/admin-decision-workflow.md) for execution and limits. Fixture readiness/reasons/conflict review are artificial setup facts. Production criteria/evidence/current-revision review completion, independent managed reviewer lifecycle, shared client/database activation, hosting/session/key/backup operations, emergency key removal, real decisions, release and publication still require separate review. Phase 1 remains open.
