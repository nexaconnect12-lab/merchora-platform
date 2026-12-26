
## Phase 9 · Services slice 1 — Dedicated Customer bearer authentication

Set CustomerIdentity__Issuer to a separate canonical HTTPS realm to enable GET /api/customer/account. It returns issuer and subject only. Requires RS256, an exclusive merchora-customer-api audience, merchora-customer-mobile authorized party and Bearer type. No shared identity settings changed. Next is Flutter sign-in.

## Phase 9 · Services slice 2 — Customer HTTPS mobile profile

Set Flutter CUSTOMER_ISSUER and CUSTOMER_API_ORIGIN together for the account-only application. Use the dedicated realm and bare API origin without a trailing slash. The native AppAuth flow and secure vault revalidate issuer and subject on restore. No test commerce, session sharing or public storefront. Persistent commercial storage follows.

## Phase 9 · Services slice 3 — Durable subscription and credit history

CommercialEvents persists tenant-scoped typed events with actor, operation and sequence constraints. Ownership is rechecked before replay. Billing and zero-cost credit decisions rebuild at their original UTC times. Populated downgrade is refused. No live collections. Next is store commerce.
