# High-level architecture

Public Seller/Customer/future Studio clients → shared Keycloak identity → YARP → modular ASP.NET Core platform → PostgreSQL. The gateway forwards only `/api/**`; authentication and ownership checks are enforced by the API, including direct requests.

One platform deployment initially contains independent bounded contexts. Domain has no framework dependencies. Application owns use-case/provider contracts. Infrastructure implements EF authorization and deterministic recognition. API is the composition root. Studio can be extracted without coupling its drafts to store publication.

Later contexts: identity profiles, tenancy, seller, store, catalog, inventory, orders, marketplace, notifications and billing. Do not create empty deployments for them. Redis, RabbitMQ, S3 and OpenTelemetry collectors are deferred until there is a working consumer. Originals remain private and immutable when media storage is introduced.

See [ADR 0001](architecture/decisions/0001-modular-foundation.md), [database](DATABASE_DESIGN.md), [API](API_DESIGN.md) and [security](SECURITY_ARCHITECTURE.md).
