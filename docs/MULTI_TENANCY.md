# Multi-tenancy

One public realm per environment; never one realm per store. A business tenant can own multiple stores and users can hold multiple memberships. Signing into Seller is not seller onboarding and grants no rights.

The current authorization boundary resolves issuer+subject from validated claims and checks explicit tenant/store membership plus edit/approval permission in the database. No business-data endpoint or generic unscoped repository exists. The authorization lookup is intentionally scoped explicitly; future data repositories must enforce scope as well, with tests for cross-tenant reads/writes and background workers.

Tenant and store IDs supplied by clients are resource selectors only. Future composite foreign keys, tenant-bound DbContexts/query filters or PostgreSQL row-level security require an ADR when business persistence is added. They must complement endpoint checks and never substitute for store permission checks. No RLS is currently implemented.
