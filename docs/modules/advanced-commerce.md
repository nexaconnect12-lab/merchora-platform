# Phase 11 · Advanced Commerce

Private isolated .NET order rehearsal using existing StoreScope, ShopItem, PreviewRequest, PreviewReceipt and CommandReceipt contracts. Use generated store, grants and stock only. The host supplies trusted issuer and subject identities. The fixture is in memory, guarded by one lock per store instance. No production registration, shared data, publication, live payment, settlement, notification or paid AI. Phase 9 remains on HOLD.

Run `dotnet test tests/Merchora.Tests -c Release --no-restore --filter FullyQualifiedName~OrderSandboxTests` with restored dependencies. A fresh instance starts a separate simulation. Do not seed from a catalog projection already reduced by these same holds.

## Phase 11 · Slice 1 — Atomic inventory reservations

Generated single-store checkout verifies every line, price, currency, listing and variant before taking any units. The initial test policy holds ready stock for 15 minutes and expires it on the next scoped interaction. Pre-orders do not reserve. Scoped exact operation replay cannot extend a hold. Sixteen concurrent requests for one unit produced one winner. Next implement the actor-specific lifecycle.

## Phase 11 · Slice 2 — Order lifecycle and fulfillment

Seller confirmation keeps the initial unpaid deadline. Only the buyer may accept a pre-order quote, cancel or record mock payment. Seller decline, pre-shipment mock refund and expiry release held units. Shipping consumes once with TEST tracking. Delivery preserves the tracking and history. In the isolated lifecycle, payment and refund are status simulations without ledger or provider effects. Race and replay tests passed. Next reconcile stock.

## Phase 11 · Slice 3 — Stock counts and reconciliation

Seller-confirmed absolute physical counts use exact stock revisions, atomic batches and immutable history. Counts below reserved quantities expose a shortage, preserve commitments and block new holds and fulfillment until corrected. Release and mock refunds remain possible. Reconciliation compares opening stock plus adjustments less shipped units with physical stock, and held units with active orders. Tests covered failed batches and simultaneous counts and checkout. Next validate the combined scenario.

## Phase 11 · Slice 4 — Net stock across simulated channels

A single locked projection supplies all ready-stock variants and a monotonic version to the existing isolated channel simulation. Tests verified two channels after holds, cancellation, expiry and physical corrections, including delayed snapshot rejection. No marketplace calls were made. Next add the loopback interactive simulator.

## Phase 11 · Slice 5 — Interactive local order desk

Build tools/commerce-simulator in Release with .NET 10 and start its DLL. Open http://127.0.0.1:4180 to simulate both roles on generated data. One shared in-memory fixture per process resets on exit. Only use on a trusted computer. No authentication service, real stores, credentials or external calls. The Chromium workflow passed including conflict rejection, expiry, count corrections, fulfillment and pre-order refund. Next run consolidated regression and close isolated development.

## Phase 11 · Slice 6 — Advanced Commerce acceptance

The approved interactive simulator boundary passed 13 targeted cases, Chromium acceptance and 34 release tests. Platform regression passed 718 with 514 skipped. See docs/PHASE_11_ACCEPTANCE.md for local startup, scenario steps and limits. No production persistence or live payment is activated. Next proposed scope is isolated multi-store checkout.
