# Generated source acquisition gate

Scope: [ADR 0050](../architecture/decisions/0050-generated-source-acquisition-provenance.md), the acquisition portion of S3 in the [source delivery plan](identity-source-consent-admission.md). The private adapter is unregistered. There is no shared service flag, route, client or source to enable.

Run from the repository with the pinned .NET SDK, Node and Docker Engine available:

```powershell
dotnet build Merchora.slnx -c Release -m:1
dotnet test tests/Merchora.Tests -c Release --no-build --filter "Category!=Live"
dotnet ef migrations has-pending-model-changes --project services/platform/Merchora.Infrastructure --configuration Release --no-build
node scripts/test-review-persistence.mjs --source-acquisition --no-build
node scripts/test-review-persistence.mjs --sources --no-build
```

The safe driver creates a uniquely owned PostgreSQL container bound to loopback and runs exactly 20 acquisition cases with no skips. Each case owns its schema/generated roles; two in-process Kestrel sources bind loopback port zero with independent generated signing/TLS keys, and require the exact generated client certificate. Certificates/keys live in test memory and are disposed with the owned hosts. No machine-wide trust or main development services are changed. Sources return synthetic identity/consent statements only; real identity evidence and informed human confirmation are not collected.

The driver emits only fixed case names, file/line and failure categories, suppressing framework/SQL/source response details. HTTP follows neither redirects nor metadata URLs, has five-second per-source and fifteen-second overall limits, and buffers at most 16 KiB. Database calls use the existing exact `review_it_<id>`/`admin_disposable` connection validation, generated 64-hex credentials, privilege preflight and bounded lock/statement/call timeouts. Raw credentials, compact signed assertions and private payloads must not be added to logs/artifacts.

Owner fixtures alone provision source trust/current source and credential roots, approved consent policy and a finite known acquisition permit. The new non-owner `source_acquisition_<id>` profile receives SELECT/INSERT only for its private tables plus the SQL-only guard-lock marker. It cannot provision its own trust/permit, activate an enrollment, consume admission or write reviewer/business state. Prepared requests and verified evidence are immutable; acquisition consumption remains the existing admission transaction's responsibility. The retained profile is capped at 100 requests/schema and 20/source generation; completed/expired history is never deleted to free capacity. Use a new owned fixture when exhausted, never a shared database or a tombstone/history reset.

Executed locally: 20 generated-source network/PostgreSQL cases, 31 existing source cases and 120 existing PostgreSQL regressions pass (**171 total**, zero skips) with owned cleanup; 573 deterministic .NET tests, Release build with zero warnings/errors and EF model consistency pass. Two initial concurrent v2/candidate fixture-initialization failures were followed by complete sequential gate passes without assertion changes; no fixed cause is claimed. The source CI job also invokes `--source-acquisition`; job registration is not a hosted run result.

Corrected attempts: the first migration command selected an API startup project without EF Design; the infrastructure design-time factory generated it without database access. Initial positive signature tests caught a fixture-only JsonElement encoding mismatch; strongly typed canonical encoding fixed it. The first 18-case network run passed 17 cases but failed final retry after a wrong-nonce identity reached consent acquisition. Immediate identity/request validation now stops that request before consent, and the final expanded 20-case gate passes. No failing attempt is counted as passing evidence.

Next: separately request the authenticated private admission/deny-only withdrawal service boundary. Operator/candidate MFA, actual consent suitability, signed withdrawal acquisition, full DEP-path guarding/cutover, BFF BindIdentity, external provider/session consumers and owner activation artifacts remain open. Never treat this generated network gate as completion of S3–S6 or an extension of Phase 1.
