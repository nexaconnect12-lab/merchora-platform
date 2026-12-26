
## Phase 7 · Integration slice 1 — Scoped Customer order ownership

The isolated fixture can bind a requester to an existing Seller rehearsal. Seller access is rechecked and the requester can only read their orders, accept a quote or cancel. The existing public Seller contracts remain unchanged. Joint acceptance follows before Phase 8.

## Phase 7 · Integration slice 2 — Generated private catalog and checkout bridge

WEB_TEST_LINK=1 with the storefront fixture starts a loopback-only Customer API with its own generated issuer. The first page of THB listings uses approved image thumbnails and server-held offer pins. Checkout revalidates through Seller, with subject-specific history, tracking and unread state. No standalone simulated transitions are registered.

## Phase 7 · Integration slice 3 — Flutter Seller preview mode

CUSTOMER_SELLER_LINK enables signed-in catalog refresh, thumbnail display, currency-aware checkout, Seller tracking and status history in debug rehearsals. The linked UI omits simulated Seller actions. Analyzer and ten Flutter tests passed.
