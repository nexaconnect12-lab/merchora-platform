# Isolated split payments

Development and staging fixtures only. No real payments, transfers, paid AI, managed scopes or publication. Phase 9 launch remains on HOLD.

## Stage 5 · Check seller payment allocations and reconcile simulated THB balances

The deterministic provider works in THB minor units and validates unique allocations against a confirmed total. A delivered seller order can settle once at its original capture less cumulative refunds and the existing 2% simulation fee, rounded half up. Refunds cannot exceed the remaining balance or follow settlement. 71 checks passed and two opt-in checks skipped.

## Stage 5 · Capture accepted split orders in one inventory transaction

POST /api/customer/split/{id}/charge accepts operation, confirmed, total and parts with child, revision and cents. Include all active children and omit cancelled, expired or declined orders. The authenticated owner must retry the exact charge, including part order. Recover via GET /api/customer/split/{id}. Two focused checks passed including unequal allocations, another buyer, stale state, swapped amounts, duplicate capture and legacy command denial.

## Stage 5 · Apply seller-scoped refunds and reconcile delivery settlements

GET and POST /api/commerce/simulation/{tenant}/stores/{store}/split-payments require a configured store and current seller approval rights. Commands require operation, child, revision, action (refund or settle), cents and confirmed. Retry unchanged per child. Partial refunds keep the reservation. A full refund before shipment releases it. Financial adjustments after delivery never restock goods. Two focused tests passed, including fee mismatches and cross-seller denial.

## Acceptance and recovery

The isolated API runs when CustomerShopping is configured with partners in Development or Staging. Existing single-store simulations remain independent. Use ./scripts/test-customer-shopping.ps1 for disposable PostgreSQL acceptance. The split checkout test uses two generated sellers, a signed buyer and unequal order totals. Payment events live inside each seller order receipt in the same transaction as its revision and stock state. No schema migration or background payment worker is required.

After a timeout, read the current checkout or seller report before retrying the original operation. Capture operations are scoped to a checkout. Seller adjustment operations are scoped to a child and actor. Compare captured cents against refunded cents plus fees, settled net and pending balance. A mismatch blocks additional adjustments. A delivered full refund does not imply a physical return. The fixture supports up to 100 refund entries per order and no changes after settlement.

The simulated provider is synchronous and local. The journal verifies arithmetic and event consistency within the database. External statements, bank payouts, webhooks, live credentials, and post-settlement adjustments remain separate.

## Stage 5 · Verify persistent payment recovery and seller statement integrity

Private Stage 5 backend acceptance passed. PostgreSQL tests covered concurrent retries, both allocations rolling back together, settlement recovery on a fresh host and revocation. 72 commerce checks passed with two opt-in skips, plus four PostgreSQL tests, 16 Flutter compatibility checks and six platform checks. Phase 9 launch remains on HOLD pending owner release approvals.

## Stage 6 · Review and recover simulated payments in Flutter

Refresh seller orders after acceptance. Review the THB breakdown and confirm the test payment. The secure checkout journal reuses the operation for identical approved parts after an uncertain response. The receipt shows captured, refunded and remaining amounts. Flutter analysis and 15 tests passed.

## Stage 6 · Add the Seller payment dashboard and confirmed refund and settlement actions

Open Test payments and settlements from the Seller storefront preview with approval access. The dashboard checks the current revision and balance, calculates the expected net in minor units and requires review before adjustments. Refresh the statement after uncertain responses. Type checking, 127 Seller tests and 72 backend tests passed with two opt-in skips.

## Stage 6 · Verify multi-store payment and refund recovery on Android

Run ./scripts/test-android-split.ps1 on a fresh dedicated emulator. Three cold launches verified cancellation recovery, two THB 100 seller shares in a single confirmed payment, a THB 25 refund, THB 1.50 fee and THB 73.50 net settlement. The test used the Flutter UI, generated signed identities and isolated .NET seller actions over loopback. The test APK, port mapping and temporary emulator were removed.

## Stage 6 · Exercise Seller payment review and conflict handling at phone width

Run node tests/split-payments-browser.mjs from apps/seller-web. The dashboard component passed Chromium with synthetic responses, covering excessive refunds, review cancellation, exact settlement and stale revisions. Seller API and Android integration ran separately. No live provider, physical device, production HTTPS or full Seller browser-to-database payment rehearsal is claimed. Private Stage 6 acceptance complete. Phase 9 remains on HOLD pending owner approvals.
