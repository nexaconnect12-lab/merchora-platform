# Private multi-store checkout

Isolated synthetic stores only. Paid AI, managed scopes, publication and live settlement stay disabled. Phase 9 launch remains on HOLD.

## Slice 1 · Atomic seller orders

Stage ready-stock THB orders in canonical tenant and store order, then save all sibling reservations in one database transaction. Child IDs bind the buyer, checkout and store. A shared digest inside private request JSON binds the reviewed group without exposing sibling details to sellers. SQLite rollback, ownership and exact replay passed.

## Slice 2 · Authenticated split checkout API

Configure one to four additional CustomerShopping Partners with Tenant, Store, SellerIssuer and SellerSubject under the isolated host. GET /api/customer/split/catalog returns ordered first-page ready-stock catalogs. POST /api/customer/split takes id, address, confirmed and stores (one array of id, cents and quantity picks per catalog). GET /api/customer/split/{id} reconstructs child status from a consistent snapshot. Two SQLite checks passed including signed buyer separation and swapped picks.

## Slice 3 · Independent cancellation and recovery

POST /api/customer/split/{id}/cancel requires child, revision and confirmed. A retry succeeds only for cancellation from that revision. Read the group after uncertain responses. A stale request cannot cancel an accepted sibling. Three PostgreSQL suites and 14 existing Flutter checks passed with test hosts serialized after a parallel host returned 503. Buyer and cancellation races still run concurrently within tests.

## Recovery and limits

Keep the configured store set stable. The caller must retain the checkout UUID and exact reviewed picks before sending. The same UUID is scoped to the buyer and participating stores. After a timeout, read the group by UUID. If no receipt is available, retry the original confirmed basket with the same ID. Do not assume an unavailable receipt proves rollback. Use the child ID and reviewed revision for cancellation. A conflict requires a fresh review. Totals are original per-order cents even after cancellation.

The group has no independent mutable state. Each seller reads and changes only their own order through the existing desk. The group requires current access to all stores. Each ready-stock child follows the [Stage 2 lifecycle](durable-reservations.md). Only requested or accepted children can be cancelled. Paid orders remain subject to separate mock refund handling.

Run ./scripts/test-customer-shopping.ps1 with the existing live prerequisites for isolated database and Flutter regression checks. Stage 3 covered the API. Stage 4 adds the private Flutter workflow below. The tests exercise two synthetic stores, two hosts sharing PostgreSQL, injected rollback and fresh-host recovery. Separate processes, physical devices, real settlement and live release remain pending.

## Slice 4 · Cross-host recovery acceptance

Two API hosts retried one checkout and produced exactly two orders. Injected failure after SQL rolled back both stores. A fresh host recovered the partial cancellation and denied access following sponsor revocation. Passed 35 focused tests, three PostgreSQL tests, 14 existing Flutter checks and six platform inventory checks. Stage 3 private API acceptance complete. Mobile split UI and Phase 9 launch approvals remain separate.

## Stage 4 · Bind Flutter split carts and secure checkout recovery to the signed buyer

The debug HTTPS profile allows confirmed split writes and scoped reads. Save the exact picks and checkout ID before submission. Reopen with a receipt read and require explicit action to resend. Lost responses, buyer isolation and route checks passed.

## Stage 4 · Review Flutter multi-store totals and cancel individual seller orders

Sign in with the isolated shopping debug profile and choose Shop multiple stores in Discover. Review a combined cart with one or more items per configured store. Confirm each cancellation separately. Reopen saved checkouts to read current seller statuses. Flutter analysis and 15 regression tests passed.

## Stage 4 · Verify Flutter split checkout across Android process restarts

Run ./scripts/test-android-split.ps1 -Device emulator-5554 with a booted dedicated emulator and no existing Customer installation. The test-only bridge uses a generated signed Customer against isolated .NET handlers and SQLite on loopback. Two cold launches verified one checkout, one cancellation, secure receipt recovery and independent stock counts of two and three. The APK and reverse mapping were removed. Flutter analysis, 15 tests and six integration inventory checks passed. Private Stage 4 acceptance is complete. Browser sign-in, deployment HTTPS, physical devices and Phase 9 owner release approvals remain separate.
