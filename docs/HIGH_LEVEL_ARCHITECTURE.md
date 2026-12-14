# High-level architecture

Public Seller/Customer/future Studio clients → shared Keycloak identity → YARP → modular ASP.NET Core platform → PostgreSQL. The gateway forwards only `/api/**`; authentication and ownership checks are enforced by the API, including direct requests.

One platform deployment initially contains independent bounded contexts. Domain has no framework dependencies. Application owns use-case/provider contracts. Infrastructure implements EF authorization and deterministic recognition. API is the composition root. Studio can be extracted without coupling its drafts to store publication.

The separate Next.js seller web app acts as a backend-for-frontend: browser opaque session → server-held encrypted local session → authenticated YARP/API. Keycloak owns sign-in; business permissions remain in PostgreSQL. No OIDC/bearer tokens or identity claims are passed to browser components. Dashboard/store reads are private; explicit CSRF-protected setup forms now invoke only existing profile/onboarding/store/configuration commands. Sign-in/GET remain read-only. See [ADR 0008](architecture/decisions/0008-seller-web-server-sessions.md) and [setup ADR 0009](architecture/decisions/0009-explicit-seller-web-setup.md).

Later contexts: identity profiles, tenancy, seller, store, catalog, inventory, orders, marketplace, notifications and billing. Do not create empty deployments for them. Redis, RabbitMQ, S3 and OpenTelemetry collectors are deferred until there is a working consumer. Originals remain private and immutable when media storage is introduced.

See [ADR 0001](architecture/decisions/0001-modular-foundation.md), [database](DATABASE_DESIGN.md), [API](API_DESIGN.md) and [security](SECURITY_ARCHITECTURE.md).

Planned privileged review boundary: a separate Admin BFF/issuer/audience with an explicit admin authentication scheme, current reviewer/conflict grants and atomic verification audit within the modular platform. This is a design boundary, not a deployed host or accepted issuer. Public Seller routes remain on their existing scheme and ownership policies. See [ADR 0017](architecture/decisions/0017-isolated-seller-verification-administration.md).
