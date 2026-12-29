# Persistent private Seller analytics

Isolated stores only. No external provider, paid AI, publication, live payment or managed scope activation. Phase 9 launch remains on HOLD.

## Stage 9 · Calculate daily Seller sales and settlement metrics from payment history

The 7-day and 30-day UTC reports use THB minor units and original captured prices. Net sales subtract refunds before settlement fees. Refunds and settlements count on their own event dates. Product rankings report captured units and gross because refunds are recorded against orders. Two focused tests passed, including a refund outside its original sale period.

## Stage 9 · Read authorized sales and stock in one persistent store snapshot

GET /api/commerce/simulation/{tenant}/stores/{store}/analytics/{days} requires current edit and approval authority for a configured split store. The report rebuilds from persisted seller receipts and verified inventory on each read, with no separate data copy or migration. Sales cover captured split payments. Stock includes all active variants and current allocations. 77 backend checks passed with two opt-in skips. Six PostgreSQL suites and 17 Flutter compatibility checks passed including fresh-host recovery and revoked access.
