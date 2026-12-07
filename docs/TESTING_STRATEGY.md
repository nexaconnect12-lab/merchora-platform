# Testing strategy

Run `dotnet test Merchora.slnx -c Release -m:1`. Current tests cover domain approval/provenance, deterministic recognition/cancellation, relational membership isolation and in-process HTTP authentication/authorization, liveness, readiness and OpenAPI. SQLite is used for deterministic relational tests; no paid or external service is contacted.

Test authentication is injected only by the test assembly. A separate test uses the actual JWT bearer handler with an offline test signing key and checks valid, wrong-issuer, wrong-audience, expired and wrong-signature tokens. This does not prove Keycloak interoperability/JWKS rotation, PostgreSQL-specific behavior, gateway networking, Docker startup or device behavior. Before Phase 0 validation closes, run PostgreSQL migrations and real Keycloak PKCE/JWT smoke tests.

Later phases add storage, provider contract, upload safety, pricing, catalog publication/private-field leakage, inventory concurrency, export validation, Flutter widget and end-to-end tests as functionality is implemented. Physical iPhone/Android results must be recorded explicitly. CI builds and runs deterministic tests plus Compose configuration validation; remote CI success is not inferred from local execution.
