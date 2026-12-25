# Isolated Admin BFF decision workflow gate

Progression: [ADR 0027](../architecture/decisions/0027-real-admin-command-browser.md) and its [runbook](admin-command-browser.md) add a separate complete generated real-provider/PostgreSQL command gate. This document retains the controlled BFF gate and its narrower evidence; it remains a regression requirement.

Scope: [ADR 0026](../architecture/decisions/0026-isolated-admin-bff-decisions.md), implementing the BFF portion of the [decision workflow](../security/admin-decision-workflow.md). Shared Admin, real reviewers/criteria/decisions and publication remain closed.

From the repository root with the existing pinned Node/Next/Seller Playwright/Chromium prerequisites and owned OpenSSL:

```powershell
npm --prefix apps/admin-web run check
npm --prefix apps/admin-web test
npm --prefix apps/admin-web run build
node apps/seller-web/tests/run-admin-command-bff.mjs
```

Expect **29 Admin unit cases** and **eight controlled browser phases**, no skips and successful owned-resource cleanup. Build before the browser gate and run browser modes sequentially against that production build. CI includes this gate separately from the real-provider/read-browser and .NET/PostgreSQL command gates. Record hosted success only when observed.

The controlled gate runs production Next.js and Chromium over owned localhost TLS, seeds generated encrypted sessions directly, and serves a bounded synthetic HTTPS command API. It does **not** prove real sign-in/MFA, JWT command roles, YARP/Kestrel or PostgreSQL decisions. Those remain the next combined acceptance gate; use the [existing command API runner](admin-command-api-isolated.md) for independent backend/SQL evidence. No application authentication bypass or fixture HTTP provisioning route is added; session seeding exists only inside the test driver.

## Independent feature configuration

| Setting | Required scope |
| --- | --- |
| ADMIN_WEB_ISOLATED_TESTING | Existing exact `1` generated localhost profile, independent encrypted Admin session key/database/client. |
| ADMIN_WEB_COMMANDS | Exactly `1` to enable decision links/pages/actions; absent or `0` retains read-only behavior and 404 command surfaces. Invalid values fail configuration. |
| ADMIN_COMMAND_FIXTURE_ID | Exact 32-hex suffix of the existing generated Admin issuer, required only when commands are enabled. |
| ADMIN_SESSION_DATABASE / KEY | Existing independent Admin SQLite path/key; new encrypted intent table belongs here, never Seller's file or a business database. |

Backend `VerificationCommands:Enabled`/three-role configuration is separate and not enabled by this BFF flag. No shared env file/client/secret is changed. The controlled fixture supplies these settings only to its owned Next child. CA trust remains scoped to that process and the owned Chromium leaf pin; never disable global TLS checks or install host-wide trust.

## User actions and persistence

The case links to `/reviews/{sellerId}/decision` only in enabled mode. Context options have fixed artificial reason labels, explicit selection and a deliberate Prepare button. Preparation does no business POST. It creates a server-generated, session-bound operation/draft with current case/revision. The result URL contains only an opaque intent handle, not the draft payload or credentials. Confirmation requires an unchecked review checkbox; repeated clicks cannot claim another send.

Fixed POST actions at `/reviews/{sellerId}/decisions/{prepare|confirm|check|retry|cancel}` use exact Origin/path and session/action/target/intent HMAC, closed 4096-byte forms and no client-supplied actor/case/revision/new-operation ID. Invalid forms deny with 403 without deleting a valid session. Upstream paths/methods are separately allowlisted and responses are closed/bounded at 16 KiB/five seconds. Neither GET/reload nor sign-in/restart submits a command. BFF sends no database credential, bearer or private payload to the browser.

The Admin-only SQLite table encrypts payloads with metadata-bound GCM and persists version-checked send claims. A deletion trigger cascades owning-session removal to all its intents, including logout/expiry/authorization/key loss. Intents expire within five minutes and the session deadline; caps are 20 per session/100 total, including retained receipts, with no uncertain eviction. Process restart with the same key/database preserves unexpired bindings. A 15-second send lease prevents immediate duplicate retry by another worker; after expiry it becomes Uncertain without dispatch. This is local SQLite process coordination, not tested shared-host/HA storage.

Uncertain outcomes offer explicit receipt check. A missing receipt retains uncertainty. Explicit retry requires the exact old operation/payload and compatible fresh context, checks receipt first and never advances a revision. A later denial cannot erase earlier uncertainty. Stale/conflicted/denied drafts keep safe selected facts for comparison and explicit discard while authorized. A known reference entered at `POST /reviews/{sellerId}/recorded-result` performs lookup only; its receipt intent has no command binding and cannot resend. Recorded receipts describe original operations; current status is fetched/shown separately and receipt access is checked again before rendering.

## Eight controlled browser phases

1. Default-off 404 and explicit exact fixture gate.
2. Prepare without writes, cross-Origin/CSRF/unknown/duplicate/target/action denials without session deletion, one send for concurrent confirmation and no resend after refresh.
3. Dropped response after synthetic commit: uncertain view, explicit original receipt recovery and no duplicate POST.
4. Uncertain precommit failure/missing receipt followed by deliberate same-operation retry with identical payload.
5. Stale revision comparison preserves original draft and sends nothing; explicit discard removes only local state.
6. Actual owned Next process loss after synthetic commit but before response: restart shows unknown outcome and explicit receipt lookup resolves it without a second POST.
7. Cross-session draft/CSRF isolation, local logout clearing and fresh-session known-reference receipt-only lookup.
8. Current authorization loss, invalid-cookie clearing, no browser credentials/private storage, responsive layout and exact controlled write/receipt counts.

No trace, screenshot, callback, credential, private exception or payload is printed. Only fixed stage/status/count diagnostics are retained. Private TLS/session files use the existing protected owned-directory marker; cleanup stops only spawned PIDs/trees, closes TLS edges/browser/session handles and removes that exact verified path. Normal success/failure cleanup is exercised; host kill/power loss, complete real-stack orphan recovery and production session/key/backup/retention are not established.

The complete command workflow against real generated Keycloak/MFA, Kestrel/YARP and PostgreSQL now has a [separate gate](admin-command-browser.md). Keep real reason/evidence/completion policy, reviewer enrollment, operational activation, physical devices/release and publication separate.
