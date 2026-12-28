# Private multi-store checkout

Isolated synthetic stores only. Paid AI, managed scopes, publication and live settlement stay disabled. Phase 9 launch remains on HOLD.

## Slice 1 · Atomic seller orders

Stage ready-stock THB orders in canonical tenant and store order, then save all sibling reservations in one database transaction. Child IDs bind the buyer, checkout and store. A shared digest inside private request JSON binds the reviewed group without exposing sibling details to sellers. SQLite rollback, ownership and exact replay passed.
