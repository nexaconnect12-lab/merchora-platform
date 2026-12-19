# ADR 0023: Disposable PostgreSQL Admin full-stack and failure validation

Accepted 2026-12-16 for the owner's request after [ADR 0022](0022-isolated-admin-bff-review-ui.md). Validate the existing read-only Admin application against a real disposable PostgreSQL business database and exercise bounded operational failures. This adds test infrastructure, not shared activation, command endpoints or production configuration.

## Database and runtime boundary

The new `--bff --postgres` mode creates an independently labeled PostgreSQL 17.7 container without volumes, binds one explicit loopback port and generates its password in memory. The connection enters the console host through stdin, never command arguments/files/output. Only the exact `admin_disposable` loopback database is accepted. Generated schema/reader names are constructed inside the test host. The fixture owner migrates/seeds; the actual Kestrel request pipeline uses another login with only the existing explicit SELECT privileges. Runtime has no owner credentials or provisioning route; fixture controls are stdin-only.

The host verifies current_user, denied business/authorization writes, denied profile/policy/ledger reads and denied DDL using that runtime connection. Queue/detail/conflict filtering and opaque paging execute through production Next.js, TLS edges, YARP, Kestrel, JWT validation and actual PostgreSQL queries. Admin tokens also fail on the actual Seller account route; anonymous direct Admin reads deny. Existing SQLite and standalone real-token modes remain available.

After setup, hash complete sorted JSON rows of all ten business tables, including private configuration, cases, statuses/revisions and ledger. Repeat the snapshot after failure/recovery and at completion. Grant activation/revision changes remain explicit fixture controls outside that business snapshot. Existing assertions retain exact counts, pending status, zero ledger events and unpublished stores. No real decision adapter is registered.

## Failure coverage

The PostgreSQL mode retains the original nine browser phases and adds six:

| Phase | Injection and required outcome |
| --- | --- |
| PostgreSQL outage | Stop the exact labeled container; UI shows a generic unavailable view without old cards/private diagnostics. Restart on the same explicit port; deliberate retry restores current reads. |
| Runtime privilege loss | Owner revokes SELECT on generated Tenants; actual read fails generically. Restore only that privilege; explicit retry works with unchanged business rows. |
| Session key loss | Restart Next with a different generated key; old ciphertext/handle is rejected and cleared. Full MFA creates a new handle. This is fail-closed loss, not a production key-ring rotation design. |
| Identity outage | Block the owned HTTPS identity edge and restart Next to clear discovery cache. Existing fresh sessions may continue read-only using the API's cached valid signing keys until their ordinary deadlines. Local logout revokes before failed discovery; new login returns generic 503 and creates no session. Restore identity and perform explicit MFA. |
| Provider signing rollover | Add one exact higher-priority RSA-generated component in the generated Admin realm, retaining old keys. Perform deliberate full MFA and independently verify a different signing kid against the new JWKS. Up to three explicit sign-ins allow each verifier's bounded key-cache refresh; a denied attempt must have no browser session. No silent retry is added to the application. |
| Invalid request burst | 24 invalid-CSRF POSTs all deny without increasing session/login records. An oversized cursor fails closed. 65 invalid authenticated API queries through YARP produce only 400/429 and observe the actual existing rate limit. No credential/private marker appears in response bodies or captured process diagnostics. |

The generated key component is narrowly allowlisted by exact realm, parent ID and complete fixed component body; other POST component changes deny. Bounded internal realm IDs remain distinct between Admin/public fixtures. Higher-priority keys select new signing material while retaining old validation keys, following [Keycloak's rotation model](https://www.keycloak.org/docs/26.8.0/server_admin/#_realm_keys). This is observed against the pinned 26.4.7 fixture, not evidence for other versions or emergency old-key removal.

Process diagnostics remain in bounded memory and are inspected for credentials, JWTs, reviewer subject and private policy/description markers. Only fixed stages/statuses are printed; no raw exceptions, URLs, traces, HAR or screenshots are retained. Production logging/sink configuration and distributed privacy assurance remain separate.

## Ownership and cleanup

Shared helpers require an exact generated container name and matching label before stop/start/removal. Private-file cleanup requires the exact resolved workspace path, a nonsymlink target and matching owner marker before recursive removal. An individual cleanup error cannot suppress attempts to clean the remaining resources; any cleanup failure fails the gate.

Three deterministic cases cover malformed/wrong-label scope, deletion failure and tampered/sibling/symlink artifact preservation. The real Docker operations runner exercises five scenarios: ownership/deletion-error refusal and explicit recovery, success, assertion failure, deadline and cooperative interruption. Command-boundary fault injection does not mutate real resource labels. Each child outcome must match its expected exit code and leave no container. POSIX uses actual SIGTERM; Windows uses IPC into the same cooperative interruption handler because TerminateProcess bypasses JavaScript finally. This does not establish SIGKILL/power-loss or interrupted full browser-stack recovery. Supervisor recovery preserves a failed result.

Failure validation also exposed a real BFF edge: server-component redirects could discard the invalid-session clearing header. The request boundary now sends its own redirect for invalid review handles, preserving cookie deletion before page rendering. The browser gate preloads corrupt ciphertext and also rotates the session key to check both paths.

An early test caught a JavaScript variable collision before PostgreSQL ownership could be retained; the exact labeled leftover was verified and removed, and the collision was corrected. Another caught Docker changing an ephemeral published port on restart; the fixture now requests one explicit free loopback port. Realm import also rejected an overlong internal ID; bounded distinct IDs corrected that fixture setup. Failed attempts are not passing evidence.

## Executed local evidence

All 15 PostgreSQL browser phases and five real-container lifecycle scenarios pass. The preserved nine-phase SQLite BFF and nine-scenario MFA/API gates also pass. Both web builds/type checks, 44 Node tests, Release solution build (zero warnings/errors), 122 deterministic .NET and eight existing PostgreSQL cases pass; EF reports no model changes. All runs use generated owned fixtures. The working tree is based on `6d93240`; CI is configured, with no hosted result claimed. Windows cooperative interruption is executed; POSIX SIGTERM and forced full-stack termination remain unexecuted locally.

## Limits and next slice

See [runbook](../../deployment/admin-postgres-operations.md) and [implementation status](../../IMPLEMENTATION_STATUS.md) for executed evidence. This closes local disposable PostgreSQL/browser integration and the named failure cases only. Phase 1 stays open. No shared database, provider/client, reviewer, decision, production criteria, publication or release setting changes.

Next recommended slice: design the isolated Admin decision-command/BFF workflow and its operator acceptance gates, with explicit reason criteria, current assurance/conflict/revision checks and atomic audit/idempotence. Actual command implementation and real reviewer activation require their own request. Hard-kill/full-browser orphan recovery, distributed session/key storage, emergency key removal, managed enrollment/recovery, deployment domains, retention and production abuse/logging remain open operational gates.
