# Isolated order activity

Private generated identities and in-app delivery only. No external notifications, paid AI, publication, managed scopes or live payments.

## Stage 8 · Persist independent Customer and Seller order activity checkpoints

Committed order histories provide the in-app event log. A recipient-specific cursor records the highest acknowledged event per order. Scoped GET requests return summaries or an ordered timeline. An explicit POST cannot mark a future update read. Apply OrderActivityReads only in disposable fixtures. 75 backend tests passed with two opt-in skips.
