# ADR 0001 — Modular platform foundation

Date: 2026-12-07. Status: accepted for Phase 0 under the owner agreement.

Use a domain/application/infrastructure/API platform plus a separate YARP gateway. Keep Product Studio independent and provider contracts reusable. Do not deploy each bounded context as a microservice before workloads justify it.

Use a shared public Keycloak realm and separate disabled administrator realm; issuer+subject identify users. Business memberships authorize each tenant/store operation. Use PostgreSQL with EF Core; tests use SQLite for relational authorization without requiring local Docker.

Defer RabbitMQ, Redis and object storage containers until needed. Recognition is deterministic and paid providers are not configured. There are no mobile or Next.js placeholders. 3D, AR and Object Capture are outside MVP, superseding earlier proposals.

Consequences: fewer moving parts; clear extraction seams. In-memory drafts are not a persistence implementation. Real provider, Postgres, Keycloak and device validation remain separate required work. Local development infrastructure is not a production deployment.
