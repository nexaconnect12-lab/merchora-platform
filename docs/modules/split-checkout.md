# Private multi-store checkout

Isolated synthetic stores only. Paid AI, managed scopes, publication and live settlement stay disabled. Phase 9 launch remains on HOLD.

## Slice 1 · Atomic seller orders

Stage ready-stock THB orders in canonical tenant and store order, then save all sibling reservations in one database transaction. Child IDs bind the buyer, checkout and store. A shared digest inside private request JSON binds the reviewed group without exposing sibling details to sellers. SQLite rollback, ownership and exact replay passed.

## Slice 2 · Authenticated split checkout API

Configure one to four additional CustomerShopping Partners with Tenant, Store, SellerIssuer and SellerSubject under the isolated host. GET /api/customer/split/catalog returns ordered first-page ready-stock catalogs. POST /api/customer/split takes id, address, confirmed and stores (one array of id, cents and quantity picks per catalog). GET /api/customer/split/{id} reconstructs child status from a consistent snapshot. Two SQLite checks passed including signed buyer separation and swapped picks.

## Slice 3 · Independent cancellation and recovery

POST /api/customer/split/{id}/cancel requires child, revision and confirmed. A retry succeeds only for cancellation from that revision. Read the group after uncertain responses. A stale request cannot cancel an accepted sibling. Three PostgreSQL suites and 14 existing Flutter checks passed with test hosts serialized after a parallel host returned 503. Buyer and cancellation races still run concurrently within tests.
