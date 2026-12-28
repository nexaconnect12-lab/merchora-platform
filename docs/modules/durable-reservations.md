# Durable inventory and order lifecycle

Private Seller preview and isolated Customer checkout only. No live payment, publication, managed scopes or paid AI. Phase 9 launch stays on HOLD.

## Slice 1 · Durable checkout holds

New Customer ready-stock requests reserve in the existing store-locked transaction. HoldUntil persists in the receipt for 15 minutes through Seller acceptance. Exact retry never resets it. Effective reads, catalog stock and commercial simulation deny expired holds. Legacy Seller-only requests retain reserve-on-accept behavior. Quote modes do not reserve stock. 29 focused checks passed.
