# ADR 0002 — Dependency readiness and additive identity setup

Date: 2026-12-07. Status: accepted for the authorized Phase 0 slice.

Keep liveness independent of database/identity state, and readiness dependent on both. Readiness requires the exact known EF migration set, all mapped membership columns and the valid unique issuer/subject/tenant/store index. It also makes fresh, size-limited, redirect-free identity discovery and signing-key requests, validating issuer and same-origin realm paths. Identity requests time out after three seconds; each dependency check has a five-second cancellation budget. Errors return only generic not-ready JSON and 503, without exceptions or dependency details in the response.

Phase 1 extension: [ADR 0003](0003-shared-profile-provisioning.md) adds required profile columns and the unique issuer/subject index to the same readiness contract. Required indexes are checked with parameterized catalog lookups; no business rows are returned.

This is an operational availability signal, not an authorization decision or a full schema fingerprint. Readiness intentionally fails during identity outages even when JWT middleware could validate some cached tokens. Liveness remains 200, avoiding dependency-induced process restart loops. Checks do not apply migrations or change Keycloak configuration.

Upgrade existing development identity configuration through a small explicit setup CLI using additive Admin REST operations. Preflight detects conflicts before normal writes; only missing scopes/mappers/default links are added. Keep clients disabled and preserve custom settings. Repetition is safe, but REST mutations are not atomic, so failures require inspection and retry rather than rollback/deletion. The utility is restricted to local Merchora development/test realms; production setup is outside its scope.

Controlled tests use a private TCP relay for the isolated API's PostgreSQL connections and a test-owned HTTP metadata service for discovery/JWKS failures. Shared development containers are never stopped for fault tests. The usual live authentication tests still use genuine Keycloak. This separates readiness behavior from browser, MFA, key rotation and production deployment validation, which remain later work.
