# Phase 12 · Multi-store checkout

Private .NET rehearsal only. A coordinator owns separate Phase 11 order books with generated Seller and Customer identities, store grants and catalog items. No production registration, real data, payments, publication, paid AI or external effects. Phase 9 launch remains on HOLD.

Run `dotnet test tests/Merchora.Tests -c Release --no-restore --filter FullyQualifiedName~MultiStoreTests` with cached dependencies.

## Phase 12 · Slice 1 — Combined cart review

The buyer can review up to ten scoped variant lines grouped by tenant, store and fulfillment mode. Reviews pin the generated address, current stock revisions, price, product and listing facts. Pre-order totals are estimates. Duplicate lines, mixed currencies and unavailable stock fail before a hold is taken. Next implement confirmed checkout.

## Phase 12 · Slice 2 — Atomic seller-specific orders

Explicit confirmation stages affected order books under one coordinator lock and sampled clock. Only a fully validated cart swaps into the simulation. A consumed review cannot create a second order set. Exact retries return original child references. Sellers can only read their scoped receipts. Tests verified competing carts, late conflicts and changed stock revisions. Next add independent decisions and partial cancellation.
