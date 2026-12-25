# ADR 0024: Isolated Admin decision-command and BFF workflow design

Accepted 2026-12-16 for the owner's request to implement the recommended next slice after [ADR 0023](0023-postgres-admin-full-stack-operations.md): **design and acceptance documentation only**. This does not authorize command registration, application forms, fixture decisions, migrations, client changes, reviewer enrollment or real verification decisions.

## Existing foundation and gaps

The offline policy implements five named edges, command-specific permission intersections, current conflicts, exact expected revisions and a default-empty reason catalog. The unregistered PostgreSQL adapter locks operation → grant → declaration → seller → case, samples time after lock waits, atomically changes status/revision and appends an event, and returns the original minimal receipt for an exact authorized replay. Its existing database tests are historical evidence, not HTTP command tests.

The current API/BFF exposes reads only. Signed API-client roles already map to read/decide/suspend/reopen permissions, but current grants and conflict coverage still determine authority. The adapter has no standalone receipt lookup; `InvalidDecision` and `Denied` also collapse distinctions needed for a stable HTTP boundary. Review readiness is persisted with a revision and is not exposed as a reviewer-editable field. These are explicit future implementation gaps.

## Decision

Fix the proposed closed HTTP contracts, exact decimal revision representation, server-side intent lifecycle, current-authorization/receipt semantics and operator gates in the [workflow contract](../../security/admin-decision-workflow.md). Trace the planned implementation to [AD-01 through AD-18](../../testing/admin-decision-workflow.md). No contract described there is a shipped endpoint or executed browser command.

Keep existing read configuration, SELECT-only runtime connection and BFF GET allowlist intact. Future commands require a separate default-off switch, the existing isolated testing environment plus generated-fixture checks, and an explicitly provisioned separate writer connection. Receipt lookup needs a separate narrow ledger-read boundary; do not grant the ordinary queue reader ledger access. No fallback to the database owner or shared development connection is permitted.

Use deliberate prepare/confirm submissions. Persist an encrypted intent bound to one server session, target/case/revision, named action/reason and one operation UUID. A compare-and-set transition claims the send before network I/O. Duplicate submits display status instead of generating another operation. An uncertain outcome requires explicit receipt lookup; a later deliberate retry reuses the complete original binding. Neither timeout, restart, sign-in, page refresh nor a stale revision may automatically retry or approve.

Do not treat a receipt as current state. Receipt lookup and exact replay require the original actor plus current read/conflict-free access, even when command permission was subsequently removed. A new operation requires current command permission in both signed API roles and database grants. All target/status/tenant/authentication/audit facts come from trusted server state. Readiness for approval requires a persisted completed review at the exact current revision; a browser checkbox is insufficient.

Keep production reason rules empty. The design names only artificial fixture rules for a later disposable gate. Real evidence criteria, authorized review-completion workflow, reason versioning/retention and managed reviewer operations must be reviewed before real activation. `Verified` remains a private review state and changes no store publication, membership, payment capability or product assertion.

## Alternatives and consequences

Automatic command retry was rejected because the first request may have committed. Creating a new operation after timeout can create a second decision once state permits it. Client-local drafts and confirmation data were rejected because they cannot bind authority or reliably retain uncertainty across a process restart. Broadening the existing SELECT-only reader was rejected because it would remove an already validated privilege boundary. Using a general status setter or free-text reasons would bypass the named policy and closed audit contract.

An encrypted intent store is workflow state, not a substitute for database transaction/idempotence or a distributed lock. Later implementation needs persistent compare-and-set/expiry/capacity behavior and receipt lookup; the current session-store primitive alone is insufficient. Browser revisions must be lossless decimal strings on new command/context/receipt contracts, while existing read projections remain unchanged. Production HA, backups/keys, deployment rate-limit policy, privacy sinks and forced full-stack interruption recovery remain open.

## Delivery and next slice

This slice changes Markdown only. Validation checks relative links, unique acceptance IDs, exact source transitions/permission/receipt correspondence, missing runtime command/lookup registration, empty production reasons, disabled shared Admin template and diff/secret scope. It does not run or claim builds, runtime tests, operator sign-off, production suitability or phase completion.

Next recommended implementation: a separately requested **isolated command API and authorized receipt lookup** using synthetic reasons/generated PostgreSQL fixtures only, with typed result mapping, separate reader/receipt/writer privileges and deterministic plus real-database tests. Implement BFF intent/forms and full browser command acceptance in a subsequent requested slice. No shared activation or real reviewer/decision work follows automatically from either implementation.
