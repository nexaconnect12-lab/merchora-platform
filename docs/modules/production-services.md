
## Phase 9 · Services slice 1 — Dedicated Customer bearer authentication

Set CustomerIdentity__Issuer to a separate canonical HTTPS realm to enable GET /api/customer/account. It returns issuer and subject only. Requires RS256, an exclusive merchora-customer-api audience, merchora-customer-mobile authorized party and Bearer type. No shared identity settings changed. Next is Flutter sign-in.

## Phase 9 · Services slice 2 — Customer HTTPS mobile profile

Set Flutter CUSTOMER_ISSUER and CUSTOMER_API_ORIGIN together for the account-only application. Use the dedicated realm and bare API origin without a trailing slash. The native AppAuth flow and secure vault revalidate issuer and subject on restore. No test commerce, session sharing or public storefront. Persistent commercial storage follows.

## Phase 9 · Services slice 3 — Durable subscription and credit history

CommercialEvents persists tenant-scoped typed events with actor, operation and sequence constraints. Ownership is rechecked before replay. Billing and zero-cost credit decisions rebuild at their original UTC times. Populated downgrade is refused. No live collections. Next is store commerce.

## Phase 9 · Services slice 4 — Persistent store commerce

The journal reconstructs channel drafts, net inventory, mock payment state and settlement reports. Commands load private Seller data inside the transaction. Store access requires current edit and approval rights. Replay checks the original actor and exact operation. No payment provider or publishing adapter. Private service endpoints follow.

## Phase 9 · Services slice 5 — Authenticated private commerce API

Commerce__Mode=PrivateSimulation enables the scoped Seller API. Explicit confirmed operations use server-owned synthetic terms. All billing and store projections require current access. No live payments, publishing or AI dispatch. PostgreSQL acceptance follows.

## Phase 9 · Services slice 6 — PostgreSQL restart and concurrency acceptance

The opt-in CommercialPersistenceTests fixture migrated an owned schema, used generated Keycloak Seller tokens, rejected a stranger and verified ten of twelve concurrent credit holds. After API restart it read one invoice and ten holds, returned the exact original receipt and denied revoked replay. No production credentials or shared migrations. Final hardening and regression follow.

## Phase 9 · Services slice 7 — Customer identity discovery and readiness

Customer token validation and health checks share bounded HTTPS discovery with redirects disabled. The issuer and Keycloak certificate endpoint must match the configured realm. A wrong signing-key address makes readiness fail without contacting that address. Final regression follows.
