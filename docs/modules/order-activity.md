# Isolated order activity

Private generated identities and in-app delivery only. No external notifications, paid AI, publication, managed scopes or live payments.

## Stage 8 · Persist independent Customer and Seller order activity checkpoints

Committed order histories provide the in-app event log. A recipient-specific cursor records the highest acknowledged event per order. Scoped GET requests return summaries or an ordered timeline. An explicit POST cannot mark a future update read. Apply OrderActivityReads only in disposable fixtures. 75 backend tests passed with two opt-in skips.

## Stage 8 · Show multi-store activity and unread delivery updates in Flutter

The signed order response includes all authorized store summaries. Open Inbox for a fresh feed, view an order timeline and explicitly mark displayed updates read. Reopening the app or leaving multi-store checkout refreshes the badge. Lost responses preserve unseen updates. The signed SQLite host restart check and 17 Flutter checks passed.

## Stage 8 · Add seller alerts with scoped acknowledgement and order history links

Open the private storefront as a current approver to see per-order alerts, tracking and unread counts. Expand an alert to acknowledge only through its displayed revision. Seller actions revalidate session, origin, CSRF and store authority. Type checking and 129 Seller tests passed.

## Delivery and recovery

A committed order change also commits its history entry. Each event is identified by the recipient-scoped order key and its one-based position. The isolated in-app provider reads these entries on demand. It does not enqueue remote messages. Repeated refreshes rebuild the same summaries, so a failed request needs no background retry or separate notification copy. Unread counts include all events since the checkpoint. Historical orders start unread. Hold expiry follows the existing effective deadline projection until persisted by a later order write.

GET /api/customer/activity returns the latest update per accessible order across configured stores. GET /api/customer/activity/{key} returns its ordered events. POST /api/customer/activity/read takes key, orderId, storeNumber, revision and confirmed. Seller GET and POST use /api/commerce/simulation/{tenant}/stores/{store}/alerts and a store-local number of 1. Acknowledgement rechecks current access and locks the store. Retrying the same or an older revision cannot move the checkpoint backwards. Refresh after a lost response.

Use ./scripts/test-customer-shopping.ps1 for disposable PostgreSQL and Flutter checks. Use ./scripts/test-android-split.ps1 with a dedicated emulator for the joint SQLite, Next.js and Flutter flow described in [fulfillment](fulfillment.md). No external provider delivery, push permission, device registration or shared database upgrade is part of this acceptance.

## Stage 8 · Verify independent alerts and inbox recovery across browser and Android restarts

Private Stage 8 in-app acceptance passed. The Seller read nine updates and received three more. Android read all twelve and retained that position after restart without clearing another order. The fixture separates Seller setup from browser activity by one rate window. Six PostgreSQL suites, 17 Flutter checks, 129 Seller web tests and six platform checks passed. Phase 9 launch remains on HOLD pending owner approvals.
