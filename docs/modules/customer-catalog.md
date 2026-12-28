# Production Integration · Stage 1

Isolated private Customer and Seller data only. No public storefront, live payment, paid AI, managed scopes or publication. Phase 9 remains on HOLD.

## Slice 1 · Durable scoped buyer identity

Use the existing persisted PreviewOrders creator with a deterministic UUIDv8 from versioned tenant, store, issuer and exact subject. This is a pseudonym, not a secret. Legacy random creators are never claimed. The sponsor must still have current editing authority. 21 focused tests passed including fresh database contexts, conflicting replay, seller action denial and revocation.

## Slice 2 · Authenticated private catalog

CustomerShopping is off by default. Development or Staging only, Mode Isolated, one configured Tenant, Store, SellerIssuer, SellerSubject and explicit Subjects list. GET /api/customer/catalog uses the dedicated Customer scheme, first Seller page and THB only. Scoped offer handles, public-facing fields and authorized thumbnails only. 22 focused checks passed.

## Slice 3 · Persistent signed order workflow

GET and POST /api/customer/orders and POST /api/customer/transition use the same scoped principal. Explicitly confirmed orders bind the buyer, original offer, amount and quantities. Exact retries survive a full API restart. Only revision-matched accept and cancel are available to buyers. History includes a read-only event timeline. 23 focused tests passed with disposable SQLite and signed tokens.

## Slice 4 · Private Flutter HTTPS shopping

Debug only with CUSTOMER_ISOLATED_SHOPPING=true, CUSTOMER_ISSUER and CUSTOMER_API_ORIGIN. Leave both legacy fixture flags off. Default HTTPS stays account-only. Separate session binding, explicit confirmed requests, order refresh and read-only timeline. Flutter analysis and 13 Customer tests passed using controlled transport.

## Slice 5 · PostgreSQL restart and replay acceptance

The opt-in CustomerShoppingTests fixture provisions an owned migrated PostgreSQL schema and exercises the signed API using generated Customer tokens and a test Seller identity. Four concurrent exact retries, host restart, Seller readback and revocation passed. No shared migration or real user data.

## Slice 6 · Cross-client API contract acceptance

Run ./scripts/test-customer-shopping.ps1 with the local test-live prerequisites, restored live artifacts and Flutter packages. The PostgreSQL test emits temporary synthetic account, catalog, order and cancellation JSON without tokens. Flutter consumed the exact responses and matched both commands. One live database test and 14 Flutter tests passed. Transport is replayed, not a device or deployed TLS run.
