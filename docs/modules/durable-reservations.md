# Durable inventory and order lifecycle

Private Seller preview and isolated Customer checkout only. No live payment, publication, managed scopes or paid AI. Phase 9 launch stays on HOLD.

## Slice 1 · Durable checkout holds

New Customer ready-stock requests reserve in the existing store-locked transaction. HoldUntil persists in the receipt for 15 minutes through Seller acceptance. Exact retry never resets it. Effective reads, catalog stock and commercial simulation deny expired holds. Legacy Seller-only requests retain reserve-on-accept behavior. Quote modes do not reserve stock. 29 focused checks passed.

## Slice 2 · Transactional fulfilment and physical counts

Under the same store lock, recheck all allocations against verified stock before payment, packing and shipment. Customer shipment updates physical quantity and revision with the order. CountRevision preserves the Seller approval baseline while Dispatched records units since count. New absolute counts reset it. Legacy Seller simulations remain virtual. 30 focused tests passed.
