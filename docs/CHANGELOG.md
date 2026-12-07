# Changelog

## 2026-12-07 — Local services started and verified

- Started PostgreSQL and Keycloak using ignored, randomly generated local credentials; applied the initial migration and verified repeated application was a no-op.
- Started API and gateway on loopback; verified health/readiness/OpenAPI and anonymous access denial directly and through YARP. Verified public realm discovery and signing keys.
- Resolved the Docker-engine blocker and recorded remaining authenticated integration checks. Prevented development-guide setup from overwriting an existing local environment file.

## 2026-12-07 — Commit and push workflow

- Owner authorized a clear scoped commit and normal GitHub push after every completed implementation slice, with no repeated permission request.
- Updated root and role instructions, the agreement and development guide. Delivery includes relevant checks, documentation updates, staged-content review and remote-commit verification. Separate approval remains required for merging; force-pushes and unrelated user changes are excluded.

## 2026-12-07 — Phase 0 foundation

- Adopted the owner master agreement, with one authoritative roadmap and explicit 3D/AR/Object Capture deferral.
- Added role instructions, architecture/security/requirements documents and module/environment/integration documentation.
- Added modular .NET 10 platform, independent Studio domain/contracts, deterministic recognition and membership-based authorization.
- Added YARP gateway, health checks, development OpenAPI, local PostgreSQL/Keycloak configuration, schema migration tooling, deterministic tests and CI.
- No mobile/web applications, live providers, public hosting, payments, billing or publication implemented. See implementation status for executed validation and remaining blockers.
