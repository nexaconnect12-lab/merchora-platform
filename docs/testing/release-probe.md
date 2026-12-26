# Local security and latency probe

Run `dotnet test tests/Merchora.Tests -c Release --filter FullyQualifiedName~ReleaseProbe --logger "console;verbosity=detailed"`. This uses an owned SQLite fixture with one privately approved item, test authentication and in-process HTTP. Test guest, foreign subject, wrong tenant and revoked access. Check successful reads return the expected product and denials omit its identity and description.

After warmup, record 20 sequential successful reads including JSON parsing. Use nearest-rank p50 and p95. Two seconds p95 is a provisional local stall detector only. Do not extrapolate throughput or production objectives.

Before release agree separate latency, error, availability and capacity targets. Repeat with representative catalog sizes, concurrency, private media, cold clients, realistic network conditions and PostgreSQL in authorized staging. Require independent review of identity, storage, data retention, dependency provenance and commercial boundaries.
