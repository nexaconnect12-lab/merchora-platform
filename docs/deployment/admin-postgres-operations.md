# Disposable PostgreSQL Admin read-stack and operations gate

Scope: [ADR 0023](../architecture/decisions/0023-postgres-admin-full-stack-operations.md), following the [Admin BFF runbook](admin-bff-isolated.md). All resources are newly generated fixtures. This runbook authorizes no shared Admin activation, reviewer enrollment, business decision or publication.

Use Docker, pinned .NET/Node dependencies, the Admin production build and owned Chromium prerequisites from the existing BFF/MFA runbooks. From the repository root:

```powershell
dotnet build Merchora.slnx -c Release -m:1 -p:MSBuildEnableWorkloadResolver=false
node apps/seller-web/tests/run-admin-mfa.mjs --bff --postgres
node apps/seller-web/tests/run-admin-fixture-operations.mjs
```

Build before starting the gate, especially on Windows where the API assemblies remain loaded. Run browser modes sequentially: each uses the same production Next build. Provider-only `--api` and database lifecycle tests use independent containers and can run separately. `--postgres` requires `--bff`; standalone `--bff` retains its SQLite business fixtures. No extra shared env file or service is used.

Expected results: **15 ADMIN_BFF_PASS phases** and **5 ADMIN_OPERATIONS_PASS scenarios**, with successful exit and complete owned-resource cleanup. The full-stack mode uses generated Keycloak/OTP/browser identities, real TLS/Next/YARP/Kestrel/PostgreSQL, migrated schema and a SELECT-only runtime role. It repeats the nine original UI/session phases before database outage, SELECT revocation, session-key loss, cold identity outage/local logout, provider signing rollover and invalid-request burst tests. Full business-row snapshots must remain unchanged.

PostgreSQL uses image `postgres:17.7`, no persistent volume, a random password passed only via process environment/stdin and an explicit available loopback host port. The stable requested port matters: Docker can change an ephemeral published port on restart. Setup/controls hold owner privileges; API request DI holds only the generated reader connection. No owner/provisioning control is exposed over HTTP.

Owned names have prefix `merchora-admin-pg-` and exact 32-hex owner suffix/label `merchora.admin-postgres-fixture`. Before every container mutation, the helper checks its recorded name and matching label. Do not enumerate/delete containers to recover a failed test. Retry cleanup only for the exact recorded owned resource after verifying its identity. Any failed cleanup means a failed gate; retain fixed diagnostics and resolve that resource deliberately. The outer runner separately validates its provider label and exact private directory/owner marker. Private artifacts, keys, sessions and credentials must never be uploaded.

The lifecycle gate injects wrong-label and deletion errors at the command boundary around a real owned PostgreSQL resource, verifies that it remains untouched, then performs explicit checked recovery. It also forks a new owner for success/assertion/deadline/interruption scenarios, checks exact child exit outcomes and confirms the container no longer exists. On Windows, interruption is cooperative IPC into the signal handler; on POSIX it is SIGTERM. Neither proves forced host termination or complete browser-stack orphan recovery. Unit cases additionally prove changed artifact markers and sibling paths are refused without deleting unrelated data.

Existing fresh access may remain usable for read-only requests during a provider outage when the API has cached valid keys; all token/assurance/session deadlines and current database checks still apply. Cold discovery failure prevents new sign-in; local logout succeeds before provider I/O. Restoring a lost session key is not automatic: ciphertext under another key is discarded and explicit full MFA is required. Signing rollover retains old keys and permits bounded explicit reauthentication after cache-refresh denial; emergency key revocation is not covered.

Diagnostics are inspected in bounded memory for JWT/credential/reviewer/private markers and never forwarded. The request burst checks the existing API limiter; it does not establish a production BFF/distributed rate-limit policy. Generic errors/no old cards and exact business effects are asserted after recovery. Production sinks, log retention, load testing, HA, domain separation, managed recovery, readiness/deployment configuration and hard-kill cleanup remain open. CI is configured for these gates; record hosted success only after observing it.
