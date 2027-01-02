# Persistent private Seller analytics

Isolated stores only. No external provider, paid AI, publication, live payment or managed scope activation. Phase 9 launch remains on HOLD.

## Stage 9 · Calculate daily Seller sales and settlement metrics from payment history

The 7-day and 30-day UTC reports use THB minor units and original captured prices. Net sales subtract refunds before settlement fees. Refunds and settlements count on their own event dates. Product rankings report captured units and gross because refunds are recorded against orders. Two focused tests passed, including a refund outside its original sale period.

## Stage 9 · Read authorized sales and stock in one persistent store snapshot

GET /api/commerce/simulation/{tenant}/stores/{store}/analytics/{days} requires current edit and approval authority for a configured split store. The report rebuilds from persisted seller receipts and verified inventory on each read, with no separate data copy or migration. Sales cover captured split payments. Stock includes all active variants and current allocations. 77 backend checks passed with two opt-in skips. Six PostgreSQL suites and 17 Flutter compatibility checks passed including fresh-host recovery and revoked access.

## Stage 9 · Consolidate Seller sales trends, product rankings and inventory in a private dashboard

Open Commerce dashboard from the store or private storefront. Switch between seven and thirty UTC dates and expand Daily sales report for exact values. Current fulfillment, settlement and inventory totals stay independent of the date range. The Seller web proxy accepts only GET for the two windows. Type checks and 130 web tests passed.

## Stage 9 · Reconcile the Seller dashboard against Android checkout and return activity

Run ./scripts/test-android-split.ps1 on a fresh dedicated emulator with the local prerequisites. The joined Next.js, Flutter and SQLite test verified 7 and 30 daily rows at 390 px. The seller share stayed THB 100 gross as refunds rose from zero to THB 100. Net sales and pending settlement fell to zero. Reserved units fell from two to one with one still available. Use ./scripts/test-customer-shopping.ps1 for the separate PostgreSQL recovery checks. Six platform inventory checks passed. Private Stage 9 acceptance complete. Phase 9 commercial launch remains on HOLD pending owner approvals.
