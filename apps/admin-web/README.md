# Merchora Admin

Isolated Next.js BFF and read-only verification workspace. Access tokens stay in independent encrypted server sessions. Browser sign-in/logout use deliberate MFA and action-bound CSRF; the app issues only bounded review GETs.

The app is unavailable by default and accepts only the generated localhost test profile. Use the [isolated runbook](../../docs/deployment/admin-bff-isolated.md) and [ADR 0022](../../docs/architecture/decisions/0022-isolated-admin-bff-review-ui.md). Shared activation, real reviewers, decisions and publication remain separate.

Isolated decision UI is separately gated by `ADMIN_WEB_COMMANDS=1` and matching `ADMIN_COMMAND_FIXTURE_ID`. See [the BFF command runbook](../../docs/deployment/admin-command-bff-isolated.md) for intent persistence, explicit uncertainty recovery and controlled-vs-real evidence. Default execution remains read-only; never share the Admin key/session file with Seller or enable a real realm from fixture results.
