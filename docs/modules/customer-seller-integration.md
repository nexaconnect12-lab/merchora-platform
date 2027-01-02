# Customer and Seller joint rehearsal

Run `pwsh -File scripts/test-customer-seller.ps1` from the repository root with the Seller live-test prerequisites, Docker, Flutter dependencies restored in apps/customer-mobile, and a dedicated Chrome-enabled emulator-5554 without the Customer package. Leave localhost ports 15880 and 18880 free. Use -NoBuild only with current live Release and Seller web builds.

The driver provisions separate generated identities and removes its Customer package, realm container and reverse mappings on exit. Compare `adb forward --list` before and after testing. Flutter can leave a debug forward behind. Remove only a verified test mapping.

The test uses the existing approved Seller preview and order engine in a disposable database. Customer ownership now uses the [Stage 1 scoped identifier](customer-catalog.md). This debug run discards its database and realm. Preferences and read markers remain temporary. No production Customer endpoint, real purchase, public listing, shared identity activation or release approval is included.

## Phase 7 · Integration slice 1 — Scoped Customer order ownership

The isolated fixture can bind a requester to an existing Seller rehearsal. Seller access is rechecked and the requester can only read their orders, accept a quote or cancel. The existing public Seller contracts remain unchanged. Joint acceptance follows before Phase 8.

## Phase 7 · Integration slice 2 — Generated private catalog and checkout bridge

WEB_TEST_LINK=1 with the storefront fixture starts a loopback-only Customer API with its own generated issuer. The first page of THB listings uses approved image thumbnails and server-held offer pins. Checkout revalidates through Seller, with subject-specific history, tracking and unread state. No standalone simulated transitions are registered.

## Phase 7 · Integration slice 3 — Flutter Seller preview mode

CUSTOMER_SELLER_LINK enables signed-in catalog refresh, thumbnail display, currency-aware checkout, Seller tracking and status history in debug rehearsals. The linked UI omits simulated Seller actions. Analyzer and ten Flutter tests passed.

## Phase 7 · Integration slice 4 — Joint Android and Seller browser acceptance

The isolated run passed in 4m19s. Flutter signed in, restored its session, loaded the approved bag and submitted one request. Seller Chromium reserved stock, recorded mock payment, packed, shipped and delivered. Flutter verified the same order, tracking, six updates, two remaining units and logout. Phase 8 has not started. Paid AI and publication stay disabled.
