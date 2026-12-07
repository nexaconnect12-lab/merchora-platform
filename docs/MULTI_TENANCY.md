# Multi-tenancy

One public realm per environment; never one realm per store. A business tenant can own multiple stores and users can hold multiple memberships. Signing into Seller is not seller onboarding and grants no rights.

The current authorization boundary resolves one bounded issuer+subject pair from validated claims and checks explicit tenant/store membership plus edit/approval permission in the database. UserProfiles are global identity records, with self-only account APIs; they are not tenant memberships and do not grant access. No generic unscoped business-data repository or profile-list/arbitrary-profile lookup endpoint exists. Store authorization lookups are explicitly scoped; future data repositories must enforce scope as well, with tests for cross-tenant reads/writes and background workers.

Tenant and store IDs supplied by clients are resource selectors only. Future composite foreign keys, tenant-bound DbContexts/query filters or PostgreSQL row-level security require an ADR when business persistence is added. They must complement endpoint checks and never substitute for store permission checks. No RLS is currently implemented.
