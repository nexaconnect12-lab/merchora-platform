# Deployment hold and recovery rehearsal

Run `dotnet test tests/Merchora.Tests --filter FullyQualifiedName~ReleaseRecoveryTests`. The test takes an independent in-memory SQLite snapshot, makes a required relation unavailable, verifies readiness rejects traffic while liveness holds, restores the snapshot and compares store identifiers. This exercises the application signal only.

Before a separately authorized staging deployment, identify an operator, reviewer, source SHA, signed artifacts and prior known-good digests. Verify TLS, scoped credentials, ingress restrictions, identity discovery, backup encryption, alert routing and available capacity. Use isolated PostgreSQL and private object storage. Never promote development Compose.

1. Quiesce writes and workers. Record the database migration head, backup recovery point, immutable media inventory and hashes. Prove restore to a separate instance and compare tenant counts and media references.
2. Validate additive migrations on the clone. Refuse destructive downgrade. Keep ingress drained until liveness, readiness, identity and tenant isolation checks pass.
3. Canary only under separate approval. Drain on readiness failure, access boundary failure, unexpected dispatch or a breached error budget. Preserve diagnostics without secrets.
4. Roll back compatible binaries by digest. For data recovery, keep writes stopped, restore into a new instance, reconcile post-snapshot operations and obtain reviewer signoff before switching traffic. Record elapsed recovery time and possible data loss against agreed objectives.
5. Recheck private media access, revocation, order replay, payment fences, publication and paid AI flags. Retain a rollback path until independent signoff.
