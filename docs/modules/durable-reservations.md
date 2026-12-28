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
