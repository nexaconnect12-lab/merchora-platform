# Phase 12 · Multi-store checkout

Private .NET rehearsal only. A coordinator owns separate Phase 11 order books with generated Seller and Customer identities, store grants and catalog items. No production registration, real data, payments, publication, paid AI or external effects. Phase 9 launch remains on HOLD.

Run `dotnet test tests/Merchora.Tests -c Release --no-restore --filter FullyQualifiedName~MultiStoreTests` with cached dependencies.

## Phase 12 · Slice 1 — Combined cart review

The buyer can review up to ten scoped variant lines grouped by tenant, store and fulfillment mode. Reviews pin the generated address, current stock revisions, price, product and listing facts. Pre-order totals are estimates. Duplicate lines, mixed currencies and unavailable stock fail before a hold is taken. Next implement confirmed checkout.

## Phase 12 · Slice 2 — Atomic seller-specific orders

Explicit confirmation stages affected order books under one coordinator lock and sampled clock. Only a fully validated cart swaps into the simulation. A consumed review cannot create a second order set. Exact retries return original child references. Sellers can only read their scoped receipts. Tests verified competing carts, late conflicts and changed stock revisions. Next add independent decisions and partial cancellation.

## Phase 12 · Slice 3 — Independent cancellation and balances

Buyers can cancel an eligible child or reduce ready-stock lines before mock payment. The last unit requires whole-order cancellation. Revisions, exact retries, store binding and original deadlines protect independent holds. Buyer totals exclude inactive children and use current quotes. All 20 focused tests passed. Next is browser rehearsal.

## Phase 12 · Slice 4 — Local multi-store checkout simulator

Build tools/commerce-simulator in Release, run `dotnet tools/commerce-simulator/bin/Release/net10.0/CommerceSimulator.dll` and open http://127.0.0.1:4180/checkout.html. One shared generated cart per process, with manual time and reset. Chromium passed review, oversell rejection, stale tab conflict, split orders, cancellations, mock payment, quote, shipping, expiry and mobile layout. Next is isolated acceptance.

## Phase 12 · Slice 5 — Isolated checkout acceptance

Owner-approved in-memory scope closed after 20 focused tests, Chromium rehearsal and 34 release-policy checks passed. Platform regression passed 725 with 514 skipped. See docs/PHASE_12_ACCEPTANCE.md for rerun details and exclusions. Phase 9 launch stays on HOLD.
