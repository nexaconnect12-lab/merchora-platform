# Durable inventory and order lifecycle

Private Seller preview and isolated Customer checkout only. No live payment, publication, managed scopes or paid AI. Phase 9 launch stays on HOLD.

## Slice 1 · Durable checkout holds

New Customer ready-stock requests reserve in the existing store-locked transaction. HoldUntil persists in the receipt for 15 minutes through Seller acceptance. Exact retry never resets it. Effective reads, catalog stock and commercial simulation deny expired holds. Legacy Seller-only requests retain reserve-on-accept behavior. Quote modes do not reserve stock. 29 focused checks passed.

## Slice 2 · Transactional fulfilment and physical counts

Under the same store lock, recheck all allocations against verified stock before payment, packing and shipment. Customer shipment updates physical quantity and revision with the order. CountRevision preserves the Seller approval baseline while Dispatched records units since count. New absolute counts reset it. Legacy Seller simulations remain virtual. 30 focused tests passed.

## Slice 3 · Expiry history and reconciliation balances

Read-only projections release due holds immediately. The next successful order write under the store lock persists the expired revision and deadline event once. Seller workspace exposes allocated, available and shortage totals per draft variant. 30 focused tests passed with persisted history and post-recount balance checks.

## Slice 4 · Seller reconciliation and Customer deadlines

Seller product screens show allocation, available stock, shortages and units dispatched since count. Both clients display active deadlines. Manual ready-stock exports require consistent inventory arithmetic and use only available units. Seller type checking, 124 Seller tests and 14 Flutter tests passed using generated SQLite exchange data.

## Slice 5 · PostgreSQL concurrency and rollback

Two buyers attempted two units each out of three. Only one succeeded. An injected failure after SaveChanges and before commit rolled back physical inventory and order status together. Two competing shipments then debited once. Both owned PostgreSQL tests and all 14 Customer Flutter tests passed with scripts/test-customer-shopping.ps1.

## Reproducing isolated acceptance

Run these sequentially from the repository root with the local test-live prerequisites and cached Flutter packages.

```powershell
./scripts/test-customer-shopping.ps1
./scripts/test-customer-shopping.ps1 -Sqlite
./scripts/test-platform-acceptance.ps1
```

The PostgreSQL run exercises competing requests and transaction rollback. SQLite covers local persistence only. The default regression skips optional suites. Use generated data with the [private Customer catalog](customer-catalog.md). The single-store checkout retains the first-page THB restriction. Existing receipt and stock JSON carry the new fields without a schema migration or retroactive holds. Expiry affects availability immediately and enters durable history on the next successful order write. There is no scheduled sweep. Multi-store coordination and live settlement remain separate.

## Slice 6 · Isolated lifecycle acceptance

Buyer cancellation, Seller decline and mock refund release stock once. Checkout replay preserves terminal history. All 33 focused checks and six integration inventory checks passed. The platform regression passed before the three additional release cases, with 516 .NET and one Seller Flutter case skipped. Private single-store Stage 2 is complete. Phase 9 launch remains on HOLD pending release approvals.
