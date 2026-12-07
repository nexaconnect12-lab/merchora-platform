# Non-functional requirements

- Security: validate issuer, signature, lifetime and API audience; deny access without exact tenant/store membership. Separate privileged identities and require MFA before any Admin release.
- Data integrity: preserve source photos, field provenance and confirmed facts; decimal money with explicit currency; transactional reservation and concurrency before commerce release.
- Reliability: persistent offline drafts, resumable uploads, retries, idempotency and backups are requirements for future phases, not capabilities of this skeleton.
- Performance: mobile-first capture and browsing. Latency, throughput, RPO/RTO and capacity targets require measurement and owner agreement before release.
- Operations: separate development, staging and production settings; structured logs without secrets/PII, future OpenTelemetry export, readiness checks and restoration exercises.
- Portability: Windows backend/web, macOS Apple signing, physical iOS/Android tests; never infer device success from unit tests.

See the agreement for the full security and testing requirements; production readiness is not claimed.
