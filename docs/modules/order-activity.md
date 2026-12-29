# Isolated order activity

Private generated identities and in-app delivery only. No external notifications, paid AI, publication, managed scopes or live payments.

## Stage 8 · Persist independent Customer and Seller order activity checkpoints

Committed order histories provide the in-app event log. A recipient-specific cursor records the highest acknowledged event per order. Scoped GET requests return summaries or an ordered timeline. An explicit POST cannot mark a future update read. Apply OrderActivityReads only in disposable fixtures. 75 backend tests passed with two opt-in skips.

## Stage 8 · Show multi-store activity and unread delivery updates in Flutter

The signed order response includes all authorized store summaries. Open Inbox for a fresh feed, view an order timeline and explicitly mark displayed updates read. Reopening the app or leaving multi-store checkout refreshes the badge. Lost responses preserve unseen updates. The signed SQLite host restart check and 17 Flutter checks passed.

## Stage 8 · Add seller alerts with scoped acknowledgement and order history links

Open the private storefront as a current approver to see per-order alerts, tracking and unread counts. Expand an alert to acknowledge only through its displayed revision. Seller actions revalidate session, origin, CSRF and store authority. Type checking and 129 Seller tests passed.
