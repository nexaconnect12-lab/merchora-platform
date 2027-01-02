# Implementation status

## Production Integration · Stage 17 · Slice 5 — Multi-store discount acceptance

[Private SKU promotions](modules/promotions.md) cover seller approval and storage, checkout price validation, Seller controls, Flutter coupon review and PostgreSQL recovery. Two units at THB 100 in each store produced THB 180 after an automatic 10% discount and THB 150 after a 25% coupon. Isolated payment allocations persisted across service restart. Stale prices, changed cents and cross-store offers were rejected.

Passed 45 merchandising tests, nine live PostgreSQL checks, 130 Seller tests, Seller Chromium form and TypeScript checks, Flutter analysis and 17 Flutter tests. The separate Android fixture was skipped. The running manual environment still needs rebuilding to use these features. Phase 9 launch remains on HOLD pending owner approval. Paid AI, publication and managed scopes remain disabled.

## Production Integration · Stage 16 · Slice 8 — Replenishment acceptance

[Seller inventory and Customer availability](modules/replenishment.md) cover renewal reminders, per-SKU alerts, linked shop purchase orders, approved receipts, audited corrections, analytics and explicit cart refresh. Supplier orders are internal records. No external dispatch or automatic availability renewal.

Passed 130 Seller tests, two Chromium form checks, type checking, 43 merchandising tests, eight disposable PostgreSQL checks and 17 Flutter tests including the API contract. The final reservation guard also passed a targeted PostgreSQL rerun. After moving refresh feedback inline, Flutter analysis and all 16 standalone tests passed. The separate Android 37 and Seller browser rehearsal passed refresh, partial cancellation, payment, delivery, return, refund and process recovery. Supplier data and adjustment notes stayed private in the tested Customer catalog. The manual environment requires a rebuild before using these changes. Phase 9 launch stays on HOLD pending owner approval. Paid AI, managed scopes and publication remain disabled.

## Production Integration · Stage 15 · Slice 3 — Recover interrupted Android Chrome setup

[Manual startup](modules/manual-development.md) now recognizes the previous launcher configuration on MerchoraManual14 and preserves unrelated debug settings. All 19 staging and platform tests passed. A real interrupted setup fixture on emulator 5562 recovered automatically during headless verification. Customer catalog access, both Seller HTTPS sessions, four stored drafts and cleanup passed. Phase 9 launch remains on HOLD pending owner approval.

## Production Integration · Stage 15 · Slice 2 — Preserve private approvals across inventory changes

[Store listing approval](modules/return-inspection.md) now survives recounts and approved restocks while current availability still gates checkout. Existing matching approvals upgrade on recount. Previously stale listings require review. Passed 41 merchandising tests and seven disposable PostgreSQL checks. The opt-in Android fixture was skipped. Phase 9 launch remains on HOLD pending owner approval.

## Production Integration · Stage 15 · Slice 1 — Inspect returns and reconcile inventory

[Return inspection](modules/return-inspection.md) adds grading by quantity, approval, quarantine, write-off, recount safeguards and per-variant movement history. Passed 39 merchandising checks, 7 live PostgreSQL checks including recovery, Flutter analysis and 17 tests, Seller type checking and 130 tests, and a mobile-width Chromium component rehearsal. The opt-in Android fixture was skipped. Existing manual staging remains on its prior build. Phase 9 launch remains on HOLD pending owner approval.

## Production Integration · Stage 14 · Slice 1 — Keep private test accounts and stores across one-command local development sessions

Windows manual testing now reopens dedicated Keycloak, commerce and media volumes with a Windows user-protected profile. The dedicated Android emulator and two isolated Seller web sessions verified three account bindings, two unpublished stores and four available tote drafts after restart. Web-only startup, credential lookup, Flutter analysis, 16 Flutter tests and 15 staging and platform checks passed. Verification stopped temporary services and left the local data in place. Use ./scripts/start-manual.ps1 for interactive testing. Phase 9 remains on HOLD pending owner approval.

## Production Integration · Stage 13 · Slice 1 — Exercise Android AppAuth and Seller web across private multi-store HTTPS staging

The private application run passed Android Keycloak callback, Seller web login, two-store checkout, cancellation, simulated payment, shipping, return, refund, inbox, dashboard and restart checks. Four orders and both ledgers reconciled. The Stage 11 and 12 regressions, 16 Flutter tests, 130 Seller web tests and 13 platform and staging checks passed. The Stage 11 debug emulator rerun reported cold starts of 5.70, 6.44 and 2.67 seconds. Device performance remains unqualified. The disposable AVD and staging resources were removed. Phase 9 launch stays on HOLD pending owner approval.

## Production Integration · Stage 12 · Slice 1 — Validate Keycloak session revocation and checkout recovery across HTTPS staging services

The private Docker rehearsal passed genuine Seller and Customer browser PKCE, signed access and refresh denial after logout, unrelated-account isolation, independent API restarts, PostgreSQL order replay and stock reconciliation, fresh login and fail-closed provider outage checks. Owned staging resources were removed. Seven staging tests and six inventory checks passed. Targeted .NET regression passed 45 with one skipped. Native callback delivery, signed app acceptance and production qualification remain separate. Phase 9 launch stays on HOLD pending owner approval.

## Production Integration · Stage 11 · Slice 1 — Unify signed Flutter and Seller checkout on PostgreSQL with host recovery

The Android and Seller browser run passed with generated signed identities, separate API hosts in one test process and one isolated PostgreSQL ledger. Customer host replacement, Seller reopen, refund and settlement replay, stock, inbox and dashboard checks passed. Seven PostgreSQL regressions, 17 Flutter tests, 130 Seller web tests and six inventory checks passed. The separate 80-request smoke run had zero errors and 119.34 ms p95. Interactive provider login, independent process failure, physical devices and production qualification remain open. Phase 9 launch stays on HOLD pending owner approval.

## Production Integration · Stage 10 · Slice 2 — Consolidate private platform acceptance and review release gaps

The four groups passed on the Stage 10 working tree based on 7db3353. Seven staging checks, six inventory tests, 34 release tests, Flutter Seller 49 (one skipped), Flutter Customer 16, .NET 752 (522 skipped), Seller web 130, Studio 13 and the simulator passed with no migration drift. The separate PostgreSQL and Flutter contract group passed. Android and Seller browser verified partial cancellation, payment, shipment, return, restart and 7/30-day dashboards. The disposable emulator was removed. See the [gap review](PLATFORM_INTEGRATION_GAPS.md) for remaining qualification. Private acceptance is complete. Phase 9 remains on HOLD with eleven open items and owner approval pending.

## Production Integration · Stage 10 · Slice 1 — Measure split checkout and verify stock after host recovery

Seven isolated PostgreSQL tests and 17 Flutter Customer checks passed. The two-buyer smoke run recorded 64 reads, 16 writes and zero errors at 60.55 requests/s. Latencies were 9.95 ms median, 133.35 ms p95 and 234.98 ms maximum. Host reopen and checkout replay took 448.12 ms. Both stock counts reconciled. Sustained capacity and disaster recovery remain unqualified. Phase 9 launch stays on HOLD.

## Production Integration · Stage 9 · Slice 4 — Reconcile the Seller dashboard against Android checkout and return activity

Run ./scripts/test-android-split.ps1 on a fresh dedicated emulator with the local prerequisites. The joined Next.js, Flutter and SQLite test verified 7 and 30 daily rows at 390 px. The seller share stayed THB 100 gross as refunds rose from zero to THB 100. Net sales and pending settlement fell to zero. Reserved units fell from two to one with one still available. Use ./scripts/test-customer-shopping.ps1 for the separate PostgreSQL recovery checks. Six platform inventory checks passed. Private Stage 9 acceptance complete. Phase 9 commercial launch remains on HOLD pending owner approvals.

## Production Integration · Stage 9 · Slice 3 — Consolidate Seller sales trends, product rankings and inventory in a private dashboard

Open Commerce dashboard from the store or private storefront. Switch between seven and thirty UTC dates and expand Daily sales report for exact values. Current fulfillment, settlement and inventory totals stay independent of the date range. The Seller web proxy accepts only GET for the two windows. Type checks and 130 web tests passed.

## Production Integration · Stage 9 · Slice 2 — Read authorized sales and stock in one persistent store snapshot

GET /api/commerce/simulation/{tenant}/stores/{store}/analytics/{days} requires current edit and approval authority for a configured split store. The report rebuilds from persisted seller receipts and verified inventory on each read, with no separate data copy or migration. Sales cover captured split payments. Stock includes all active variants and current allocations. 77 backend checks passed with two opt-in skips. Six PostgreSQL suites and 17 Flutter compatibility checks passed including fresh-host recovery and revoked access.

## Production Integration · Stage 9 · Slice 1 — Calculate daily Seller sales and settlement metrics from payment history

The 7-day and 30-day UTC reports use THB minor units and original captured prices. Net sales subtract refunds before settlement fees. Refunds and settlements count on their own event dates. Product rankings report captured units and gross because refunds are recorded against orders. Two focused tests passed, including a refund outside its original sale period.

## Production Integration · Stage 8 · Slice 4 — Verify independent alerts and inbox recovery across browser and Android restarts

Private Stage 8 in-app acceptance passed. The Seller read nine updates and received three more. Android read all twelve and retained that position after restart without clearing another order. The fixture separates Seller setup from browser activity by one rate window. Six PostgreSQL suites, 17 Flutter checks, 129 Seller web tests and six platform checks passed. Phase 9 launch remains on HOLD pending owner approvals.

## Production Integration · Stage 8 · Slice 3 — Add seller alerts with scoped acknowledgement and order history links

Open the private storefront as a current approver to see per-order alerts, tracking and unread counts. Expand an alert to acknowledge only through its displayed revision. Seller actions revalidate session, origin, CSRF and store authority. Type checking and 129 Seller tests passed.

## Production Integration · Stage 8 · Slice 2 — Show multi-store activity and unread delivery updates in Flutter

The signed order response includes all authorized store summaries. Open Inbox for a fresh feed, view an order timeline and explicitly mark displayed updates read. Reopening the app or leaving multi-store checkout refreshes the badge. Lost responses preserve unseen updates. The signed SQLite host restart check and 17 Flutter checks passed.

## Production Integration · Stage 8 · Slice 1 — Persist independent Customer and Seller order activity checkpoints

Committed order histories provide the in-app event log. A recipient-specific cursor records the highest acknowledged event per order. Scoped GET requests return summaries or an ordered timeline. An explicit POST cannot mark a future update read. Apply OrderActivityReads only in disposable fixtures. 75 backend tests passed with two opt-in skips.

## Production Integration · Stage 7 · Slice 3 — Validate Seller browser fulfillment and Android return recovery together

The isolated three-launch acceptance passed through Flutter, Next.js, .NET and SQLite. Separately, five PostgreSQL checks, 16 Flutter compatibility tests and six platform checks passed. Private Stage 7 acceptance complete. Phase 9 commercial launch remains on HOLD pending owner approvals.

## Production Integration · Stage 7 · Slice 2 — Connect Flutter tracking and return requests to Seller review and refunds

The Flutter timeline exposes seller shipment references and dated milestones. A confirmed buyer request opens one return on an eligible seller order. Seller web supports in-transit updates, approval, decline and receipt. The payment dashboard blocks intervening adjustments and displays the exact remaining return refund. 15 Flutter tests and 128 Seller tests passed with analysis and type checks.

## Production Integration · Stage 7 · Slice 1 — Persist shipment milestones and reconcile delivered returns

An authenticated buyer can POST a confirmed child and revision to /api/customer/split/{id}/return after delivery, before settlement. One full child return is supported. Seller approval and receipt are separate steps. Open returns block settlement. Received returns require refund of exactly the remaining capture. Returned stock stays outside verified inventory pending a physical recount. 74 checks passed with two opt-in skips.

## Production Integration · Stage 6 · Slice 4 — Exercise Seller payment review and conflict handling at phone width

Run node tests/split-payments-browser.mjs from apps/seller-web. The dashboard component passed Chromium with synthetic responses, covering excessive refunds, review cancellation, exact settlement and stale revisions. Seller API and Android integration ran separately. No live provider, physical device, production HTTPS or full Seller browser-to-database payment rehearsal is claimed. Private Stage 6 acceptance complete. Phase 9 remains on HOLD pending owner approvals.

## Production Integration · Stage 6 · Slice 3 — Verify multi-store payment and refund recovery on Android

Run ./scripts/test-android-split.ps1 on a fresh dedicated emulator. Three cold launches verified cancellation recovery, two THB 100 seller shares in a single confirmed payment, a THB 25 refund, THB 1.50 fee and THB 73.50 net settlement. The test used the Flutter UI, generated signed identities and isolated .NET seller actions over loopback. The test APK, port mapping and temporary emulator were removed.

## Production Integration · Stage 6 · Slice 2 — Add the Seller payment dashboard and confirmed refund and settlement actions

Open Test payments and settlements from the Seller storefront preview with approval access. The dashboard checks the current revision and balance, calculates the expected net in minor units and requires review before adjustments. Refresh the statement after uncertain responses. Type checking, 127 Seller tests and 72 backend tests passed with two opt-in skips.

## Production Integration · Stage 6 · Slice 1 — Review and recover simulated payments in Flutter

Refresh seller orders after acceptance. Review the THB breakdown and confirm the test payment. The secure checkout journal reuses the operation for identical approved parts after an uncertain response. The receipt shows captured, refunded and remaining amounts. Flutter analysis and 15 tests passed.

## Production Integration · Stage 5 · Slice 4 — Verify persistent payment recovery and seller statement integrity

Private Stage 5 backend acceptance passed. PostgreSQL tests covered concurrent retries, both allocations rolling back together, settlement recovery on a fresh host and revocation. 72 commerce checks passed with two opt-in skips, plus four PostgreSQL tests, 16 Flutter compatibility checks and six platform checks. Phase 9 launch remains on HOLD pending owner release approvals.

## Production Integration · Stage 5 · Slice 3 — Apply seller-scoped refunds and reconcile delivery settlements

GET and POST /api/commerce/simulation/{tenant}/stores/{store}/split-payments require a configured store and current seller approval rights. Commands require operation, child, revision, action (refund or settle), cents and confirmed. Retry unchanged per child. Partial refunds keep the reservation. A full refund before shipment releases it. Financial adjustments after delivery never restock goods. Two focused tests passed, including fee mismatches and cross-seller denial.

## Production Integration · Stage 5 · Slice 2 — Capture accepted split orders in one inventory transaction

POST /api/customer/split/{id}/charge accepts operation, confirmed, total and parts with child, revision and cents. Include all active children and omit cancelled, expired or declined orders. The authenticated owner must retry the exact charge, including part order. Recover via GET /api/customer/split/{id}. Two focused checks passed including unequal allocations, another buyer, stale state, swapped amounts, duplicate capture and legacy command denial.

## Production Integration · Stage 5 · Slice 1 — Check seller payment allocations and reconcile simulated THB balances

The deterministic provider works in THB minor units and validates unique allocations against a confirmed total. A delivered seller order can settle once at its original capture less cumulative refunds and the existing 2% simulation fee, rounded half up. Refunds cannot exceed the remaining balance or follow settlement. 71 checks passed and two opt-in checks skipped.

## Production Integration · Stage 4 · Slice 3 — Verify Flutter split checkout across Android process restarts

Run ./scripts/test-android-split.ps1 -Device emulator-5554 with a booted dedicated emulator and no existing Customer installation. The test-only bridge uses a generated signed Customer against isolated .NET handlers and SQLite on loopback. Two cold launches verified one checkout, one cancellation, secure receipt recovery and independent stock counts of two and three. The APK and reverse mapping were removed. Flutter analysis, 15 tests and six integration inventory checks passed. Private Stage 4 acceptance is complete. Browser sign-in, deployment HTTPS, physical devices and Phase 9 owner release approvals remain separate.

## Production Integration · Stage 4 · Slice 2 — Review Flutter multi-store totals and cancel individual seller orders

Sign in with the isolated shopping debug profile and choose Shop multiple stores in Discover. Review a combined cart with one or more items per configured store. Confirm each cancellation separately. Reopen saved checkouts to read current seller statuses. Flutter analysis and 15 regression tests passed.

## Production Integration · Stage 4 · Slice 1 — Bind Flutter split carts and secure checkout recovery to the signed buyer

The debug HTTPS profile allows confirmed split writes and scoped reads. Save the exact picks and checkout ID before submission. Reopen with a receipt read and require explicit action to resend. Lost responses, buyer isolation and route checks passed.

## Production Integration · Stage 3 · Slice 4 — Cross-host recovery acceptance

Two API hosts retried one checkout and produced exactly two orders. Injected failure after SQL rolled back both stores. A fresh host recovered the partial cancellation and denied access following sponsor revocation. Passed 35 focused tests, three PostgreSQL tests, 14 existing Flutter checks and six platform inventory checks. Stage 3 private API acceptance complete. Mobile split UI and Phase 9 launch approvals remain separate. See [integration notes](modules/split-checkout.md).

## Production Integration · Stage 3 · Slice 3 — Independent cancellation and recovery

POST /api/customer/split/{id}/cancel requires child, revision and confirmed. A retry succeeds only for cancellation from that revision. Read the group after uncertain responses. A stale request cannot cancel an accepted sibling. Three PostgreSQL suites and 14 existing Flutter checks passed with test hosts serialized after a parallel host returned 503. Buyer and cancellation races still run concurrently within tests. See [integration notes](modules/split-checkout.md).

## Production Integration · Stage 3 · Slice 2 — Authenticated split checkout API

Configure one to four additional CustomerShopping Partners with Tenant, Store, SellerIssuer and SellerSubject under the isolated host. GET /api/customer/split/catalog returns ordered first-page ready-stock catalogs. POST /api/customer/split takes id, address, confirmed and stores (one array of id, cents and quantity picks per catalog). GET /api/customer/split/{id} reconstructs child status from a consistent snapshot. Two SQLite checks passed including signed buyer separation and swapped picks. See [integration notes](modules/split-checkout.md).

## Production Integration · Stage 3 · Slice 1 — Atomic seller orders

Stage ready-stock THB orders in canonical tenant and store order, then save all sibling reservations in one database transaction. Child IDs bind the buyer, checkout and store. A shared digest inside private request JSON binds the reviewed group without exposing sibling details to sellers. SQLite rollback, ownership and exact replay passed. See [integration notes](modules/split-checkout.md).

## Production Integration · Stage 2 · Slice 6 — Isolated lifecycle acceptance

Buyer cancellation, Seller decline and mock refund release stock once. Checkout replay preserves terminal history. All 33 focused checks and six integration inventory checks passed. The platform regression passed before the three additional release cases, with 516 .NET and one Seller Flutter case skipped. Private single-store Stage 2 is complete. Phase 9 launch remains on HOLD pending release approvals. See [integration notes](modules/durable-reservations.md).

## Production Integration · Stage 2 · Slice 5 — PostgreSQL concurrency and rollback

Two buyers attempted two units each out of three. Only one succeeded. An injected failure after SaveChanges and before commit rolled back physical inventory and order status together. Two competing shipments then debited once. Both owned PostgreSQL tests and all 14 Customer Flutter tests passed with scripts/test-customer-shopping.ps1. See [integration notes](modules/durable-reservations.md).

## Production Integration · Stage 2 · Slice 4 — Seller reconciliation and Customer deadlines

Seller product screens show allocation, available stock, shortages and units dispatched since count. Both clients display active deadlines. Manual ready-stock exports require consistent inventory arithmetic and use only available units. Seller type checking, 124 Seller tests and 14 Flutter tests passed using generated SQLite exchange data. See [integration notes](modules/durable-reservations.md).

## Production Integration · Stage 2 · Slice 3 — Expiry history and reconciliation balances

Read-only projections release due holds immediately. The next successful order write under the store lock persists the expired revision and deadline event once. Seller workspace exposes allocated, available and shortage totals per draft variant. 30 focused tests passed with persisted history and post-recount balance checks. See [integration notes](modules/durable-reservations.md).

## Production Integration · Stage 2 · Slice 2 — Transactional fulfilment and physical counts

Under the same store lock, recheck all allocations against verified stock before payment, packing and shipment. Customer shipment updates physical quantity and revision with the order. CountRevision preserves the Seller approval baseline while Dispatched records units since count. New absolute counts reset it. Legacy Seller simulations remain virtual. 30 focused tests passed. See [integration notes](modules/durable-reservations.md).

## Production Integration · Stage 2 · Slice 1 — Durable checkout holds

New Customer ready-stock requests reserve in the existing store-locked transaction. HoldUntil persists in the receipt for 15 minutes through Seller acceptance. Exact retry never resets it. Effective reads, catalog stock and commercial simulation deny expired holds. Legacy Seller-only requests retain reserve-on-accept behavior. Quote modes do not reserve stock. 29 focused checks passed. See [integration notes](modules/durable-reservations.md).

## Production Integration · Stage 1 · Slice 7 — Isolated Stage 1 acceptance

27 focused API tests passed including signed quote acceptance, injected owner rejection and conflicting retries. Flutter UI review, abandonment, submission, cancellation and logout passed with SQLite and PostgreSQL response replay. The separate generated Keycloak Android debug bridge and Seller browser passed in 6m52s with cleanup. Consolidated regression at ef91af0 passed with 732 platform tests and 515 skipped, before four additional focused cases. Six integration inventory tests passed. Real HTTPS device qualification, production consent, commercial activation and release remain pending. See [integration notes](modules/customer-catalog.md).

## Production Integration · Stage 1 · Slice 6 — Cross-client API contract acceptance

Run ./scripts/test-customer-shopping.ps1 with the local test-live prerequisites, restored live artifacts and Flutter packages. The PostgreSQL test emits temporary synthetic account, catalog, order and cancellation JSON without tokens. Flutter consumed the exact responses and matched both commands. One live database test and 14 Flutter tests passed. Transport is replayed, not a device or deployed TLS run. See [integration notes](modules/customer-catalog.md).

## Production Integration · Stage 1 · Slice 5 — PostgreSQL restart and replay acceptance

The opt-in CustomerShoppingTests fixture provisions an owned migrated PostgreSQL schema and exercises the signed API using generated Customer tokens and a test Seller identity. Four concurrent exact retries, host restart, Seller readback and revocation passed. No shared migration or real user data. See [integration notes](modules/customer-catalog.md).

## Production Integration · Stage 1 · Slice 4 — Private Flutter HTTPS shopping

Debug only with CUSTOMER_ISOLATED_SHOPPING=true, CUSTOMER_ISSUER and CUSTOMER_API_ORIGIN. Leave both legacy fixture flags off. Default HTTPS stays account-only. Separate session binding, explicit confirmed requests, order refresh and read-only timeline. Flutter analysis and 13 Customer tests passed using controlled transport. See [integration notes](modules/customer-catalog.md).

## Production Integration · Stage 1 · Slice 3 — Persistent signed order workflow

GET and POST /api/customer/orders and POST /api/customer/transition use the same scoped principal. Explicitly confirmed orders bind the buyer, original offer, amount and quantities. Exact retries survive a full API restart. Only revision-matched accept and cancel are available to buyers. History includes a read-only event timeline. 23 focused tests passed with disposable SQLite and signed tokens. See [integration notes](modules/customer-catalog.md).

## Production Integration · Stage 1 · Slice 2 — Authenticated private catalog

CustomerShopping is off by default. Development or Staging only, Mode Isolated, one configured Tenant, Store, SellerIssuer, SellerSubject and explicit Subjects list. GET /api/customer/catalog uses the dedicated Customer scheme, first Seller page and THB only. Scoped offer handles, public-facing fields and authorized thumbnails only. 22 focused checks passed. See [integration notes](modules/customer-catalog.md).

## Production Integration · Stage 1 · Slice 1 — Durable scoped buyer identity

Use the existing persisted PreviewOrders creator with a deterministic UUIDv8 from versioned tenant, store, issuer and exact subject. This is a pseudonym, not a secret. Legacy random creators are never claimed. The sponsor must still have current editing authority. 21 focused tests passed including fresh database contexts, conflicting replay, seller action denial and revocation. See [integration notes](modules/customer-catalog.md).

## Phases 1–17 · Consolidated acceptance slice 4

Joint Android Customer and Seller browser rehearsal passed. Six coverage tests passed. The production plan retains seven checkpoints and eleven open requirements. Next owner decision is candidate scope and accountable roles at P9-C1. See [platform acceptance](PLATFORM_ACCEPTANCE.md). Commercial release remains on HOLD.

## Phases 1–17 · Consolidated acceptance slice 3

Integration review mapped all phases to application boundaries, missing production behavior and verification requirements. See [platform acceptance](PLATFORM_ACCEPTANCE.md). Commercial release remains on HOLD.

## Phases 1–17 · Consolidated acceptance slice 2

The repeatable local runner passed across Flutter, .NET, web, Studio and simulator checks. Opt-in coverage remains separate. See [platform acceptance](PLATFORM_ACCEPTANCE.md). Commercial release remains on HOLD.

## Phases 1–17 · Consolidated acceptance slice 1

All 17 historical records indexed with scope and exclusions. Inventory and negative tests passed. See [platform acceptance](PLATFORM_ACCEPTANCE.md). Commercial release remains on HOLD.

## Phase 17 · Slice 4 — Private accessory try-on acceptance

Owner-approved generated portrait scope closed after 13 Studio, 124 Seller and 34 release checks passed. See docs/PHASE_17_ACCEPTANCE.md for local operation and exclusions. Phase 9 launch stays on HOLD. See [module notes](modules/virtual-try-on.md).

## Phase 17 · Slice 3 — Active project product overlays

Choose an active project preview. Transparent padding is cropped for placement and optional near-white removal can also remove white product details. A single earring appears on both ears. Empty cutouts disable comparison. Thirteen Studio tests passed, including product pixels at all anchors and unchanged source previews. See [module notes](modules/virtual-try-on.md).

## Phase 17 · Slice 2 — Interactive illustrated try-on

Open Virtual try-on in standalone Studio. Compare sample eyewear, earrings and necklaces on three illustrated portraits. Adjust size, offset and rotation or reset. Thirteen Studio tests passed including 360 px browser comparison and reset. See [module notes](modules/virtual-try-on.md).

## Phase 17 · Slice 1 — Generated portrait alignment

Three synthetic portrait proportions define eye, earlobe and neckline anchors. Scale, rotation and position are bounded. Twelve Studio tests passed, including proportional alignment and invalid adjustments. See [module notes](modules/virtual-try-on.md).

## Phase 16 · Slice 4 — Private marker AR acceptance

Owner-approved marker AR scope closed after 10 Studio, 124 Seller and 34 release tests passed. See docs/PHASE_16_ACCEPTANCE.md for generated video evidence, private operation and device exclusions. Phase 9 launch stays on HOLD. See [module notes](modules/augmented-reality.md).

## Phase 16 · Slice 3 — Opt-in local camera overlay

Start camera requests video only. The preview center-crops to 4:3 and hides the tracked mesh when markers disappear. Stop, cancellation, interruption, hiding and closure release camera resources. Ten Studio tests passed with generated video, simulated denial, loss and recovery, stop, close and late-grant disposal. See [module notes](modules/augmented-reality.md).

## Phase 16 · Slice 2 — Interactive mesh placement

Preview the current reconstructed shape against a generated tabletop. Marker movement, manual placement, size, orientation and reset are transient. Chromium measured the rendered mesh following a 140-pixel movement and returning to center. Ten tests passed. See [module notes](modules/augmented-reality.md).

## Phase 16 · Slice 1 — Marker tracking foundation

A magenta and cyan square pair gives normalized midpoint, in-plane roll and apparent separation. Reject clipped, sparse, mismatched and implausibly spaced detections. Ten Studio tests passed. See [module notes](modules/augmented-reality.md).

## Phase 15 · Slice 4 — Isolated visual hull acceptance

Owner-approved visual hull scope closed with 8 Studio, 124 Seller and 34 release checks passing. See docs/PHASE_15_ACCEPTANCE.md for geometry evidence and exclusions. Phase 9 launch stays on HOLD. See [module notes](modules/reconstruction.md).

## Phase 15 · Slice 3 — Interactive mesh review and local OBJ

Save a complete turn, choose background removal strength and build the model. Rotate and tilt the in-memory geometry. Download requires unencrypted export consent and the same saved workspace revision. Eight Studio tests passed including generated image import, 360 px review, changed canvas pixels and OBJ index validation. See [module notes](modules/reconstruction.md).

## Phase 15 · Slice 2 — Local silhouette extraction

Decode matching 48–720 px Studio previews over white, pad to a square without stretching and apply a selectable color difference threshold. Eight tests passed including a generated browser turn with white and transparent backgrounds. No original files or remote image requests. See [module notes](modules/reconstruction.md).

## Phase 15 · Slice 1 — Calibrated silhouette reconstruction

A 48³ orthographic visual hull intersects clockwise binary silhouettes and emits indexed outward quads in normalized frame units. Require clear borders, at least 64 occupied cells and at least 75% projected foreground coverage in every view. Seven Studio tests passed including box dimensions and closed surface checks. See [module notes](modules/reconstruction.md).

## Phase 14 · Slice 4 — Private photography acceptance

Owner-approved isolated scope closed with 5 Studio, 124 Seller and 34 release-policy tests passing. See docs/PHASE_14_ACCEPTANCE.md for local operation, limits and device exclusions. Phase 9 launch remains on HOLD. See [module notes](modules/spin-photography.md).

## Phase 14 · Slice 3 — Interactive rotation and explicit manual export

Review a complete sequence with drag, arrow keys or play and pause. Saved sequences require separate unencrypted download consent and a current workspace revision. ZIP contains numbered rendered previews and turn.json only. Chromium verified controls and the 24-frame download. See [module notes](modules/spin-photography.md).

## Phase 14 · Slice 2 — Guided local capture and encrypted recovery

Select 12 or 24 angles and keep the camera fixed. Capture a single angle or import in file picker order. Explicit saves retain only downscaled previews up to 720 pixels in the existing encrypted workspace. Five tests passed including offline partial recovery at 360 px width. Physical camera behavior remains untested. See [module notes](modules/spin-photography.md).

## Phase 14 · Slice 1 — Turntable sequence foundation

12 or 24 evenly spaced angles, explicit single replacements and atomic batch checks for overlapping slots, duplicate previews, dimensions and bounds. Five Studio tests passed. See [module notes](modules/spin-photography.md).

## Phase 13 · Slice 4 — Advanced analytics acceptance

Owner-approved isolated development closed after 24 focused tests, Chromium and 34 release checks passed. Platform regression passed 729 with 514 skipped. See docs/PHASE_13_ACCEPTANCE.md for the generated totals and private test boundary. See [module notes](modules/advanced-analytics.md).

## Phase 13 · Slice 3 — Interactive seller analytics

Open http://127.0.0.1:4180/analytics.html in the local commerce simulator. Sage provides a generated month. Harbor and Orchard reflect the current isolated checkout after Refresh. The store selector simulates roles without real authentication. Chromium verified both date ranges, mobile width, stock before and after shipment and store switching. See [module notes](modules/advanced-analytics.md).

## Phase 13 · Slice 2 — Product performance and inventory insights

Rank products by net mock sales, retaining zero-sale products. Allocate quotes by cumulative list-price share rounded to currency precision. Refunded units reflect the refund date. Current ready-stock variants exclude expired holds and flag shortages, zero availability and low stock at one or two units. Reports never mutate inventory. 24 focused tests passed. See [module notes](modules/advanced-analytics.md).

## Phase 13 · Slice 1 — Seller dashboard and sales trends

Store and seller scoped 7 or 30 UTC days including today, zero-filled by currency. Gross uses actual mock payment totals including accepted quotes. Refunds count on refund date, so net can be negative. 22 focused tests passed. See [module notes](modules/advanced-analytics.md).

## Phase 12 · Slice 5 — Isolated checkout acceptance

Owner-approved in-memory scope closed after 20 focused tests, Chromium rehearsal and 34 release-policy checks passed. Platform regression passed 725 with 514 skipped. See docs/PHASE_12_ACCEPTANCE.md for rerun details and exclusions. Phase 9 launch stays on HOLD. See [module notes](modules/multi-store-checkout.md).

## Phase 12 · Slice 4 — Local multi-store checkout simulator

Build tools/commerce-simulator in Release, run `dotnet tools/commerce-simulator/bin/Release/net10.0/CommerceSimulator.dll` and open http://127.0.0.1:4180/checkout.html. One shared generated cart per process, with manual time and reset. Chromium passed review, oversell rejection, stale tab conflict, split orders, cancellations, mock payment, quote, shipping, expiry and mobile layout. Next is isolated acceptance. See [module notes](modules/multi-store-checkout.md).

## Phase 12 · Slice 3 — Independent cancellation and balances

Buyers can cancel an eligible child or reduce ready-stock lines before mock payment. The last unit requires whole-order cancellation. Revisions, exact retries, store binding and original deadlines protect independent holds. Buyer totals exclude inactive children and use current quotes. All 20 focused tests passed. Next is browser rehearsal. See [module notes](modules/multi-store-checkout.md).

## Phase 12 · Slice 2 — Atomic seller-specific orders

Explicit confirmation stages affected order books under one coordinator lock and sampled clock. Only a fully validated cart swaps into the simulation. A consumed review cannot create a second order set. Exact retries return original child references. Sellers can only read their scoped receipts. Tests verified competing carts, late conflicts and changed stock revisions. Next add independent decisions and partial cancellation. See [module notes](modules/multi-store-checkout.md).

## Phase 12 · Slice 1 — Combined cart review

The buyer can review up to ten scoped variant lines grouped by tenant, store and fulfillment mode. Reviews pin the generated address, current stock revisions, price, product and listing facts. Pre-order totals are estimates. Duplicate lines, mixed currencies and unavailable stock fail before a hold is taken. Next implement confirmed checkout. See [module notes](modules/multi-store-checkout.md).

## Phase 11 · Slice 6 — Advanced Commerce acceptance

The approved interactive simulator boundary passed 13 targeted cases, Chromium acceptance and 34 release tests. Platform regression passed 718 with 514 skipped. See docs/PHASE_11_ACCEPTANCE.md for local startup, scenario steps and limits. No production persistence or live payment is activated. Next proposed scope is isolated multi-store checkout. See [module notes](modules/advanced-commerce.md).

## Phase 11 · Slice 5 — Interactive local order desk

Build tools/commerce-simulator in Release with .NET 10 and start its DLL. Open http://127.0.0.1:4180 to simulate both roles on generated data. One shared in-memory fixture per process resets on exit. Only use on a trusted computer. No authentication service, real stores, credentials or external calls. The Chromium workflow passed including conflict rejection, expiry, count corrections, fulfillment and pre-order refund. Next run consolidated regression and close isolated development. See [module notes](modules/advanced-commerce.md).

## Phase 11 · Slice 4 — Net stock across simulated channels

A single locked projection supplies all ready-stock variants and a monotonic version to the existing isolated channel simulation. Tests verified two channels after holds, cancellation, expiry and physical corrections, including delayed snapshot rejection. No marketplace calls were made. Next add the loopback interactive simulator. See [module notes](modules/advanced-commerce.md).

## Phase 11 · Slice 3 — Stock counts and reconciliation

Seller-confirmed absolute physical counts use exact stock revisions, atomic batches and immutable history. Counts below reserved quantities expose a shortage, preserve commitments and block new holds and fulfillment until corrected. Release and mock refunds remain possible. Reconciliation compares opening stock plus adjustments less shipped units with physical stock, and held units with active orders. Tests covered failed batches and simultaneous counts and checkout. Next validate the combined scenario. See [module notes](modules/advanced-commerce.md).

## Phase 11 · Slice 2 — Order lifecycle and fulfillment

Seller confirmation keeps the initial unpaid deadline. Only the buyer may accept a pre-order quote, cancel or record mock payment. Seller decline, pre-shipment mock refund and expiry release held units. Shipping consumes once with TEST tracking. Delivery preserves the tracking and history. In the isolated lifecycle, payment and refund are status simulations without ledger or provider effects. Race and replay tests passed. Next reconcile stock. See [module notes](modules/advanced-commerce.md).

## Phase 11 · Slice 1 — Atomic inventory reservations

Generated single-store checkout verifies every line, price, currency, listing and variant before taking any units. The initial test policy holds ready stock for 15 minutes and expires it on the next scoped interaction. Pre-orders do not reserve. Scoped exact operation replay cannot extend a hold. Sixteen concurrent requests for one unit produced one winner. Next implement the actor-specific lifecycle. See [module notes](modules/advanced-commerce.md).

## Phase 10 · Slice 4 — Standalone Studio acceptance

The owner-approved private scope passed offline project and photo recovery after Chromium restart, incorrect passphrase denial, 360-pixel layout and local export checks. Three Studio, 124 Seller web and 34 release tests passed. See docs/PHASE_10_ACCEPTANCE.md. Connected services, native apps, sync and public release remain separate. Phase 9 stays on HOLD. Select the next expansion scope with the owner. See [module notes](modules/standalone-studio.md).

## Phase 10 · Slice 3 — Reviewed manual export

Review a saved project with photos and explicitly acknowledge the unencrypted download. ZIP contents are product.json and ordered, re-encoded PNG or square JPEG files. No original filenames, project IDs or vault credentials are included. Files use the shared Seller Studio formatter and locally installed fflate. The 32 MB export budget applies to rendered photo bytes. Chromium ZIP tests and 124 Seller web tests passed. Next verify standalone operation and recovery across browser restarts. See [module notes](modules/standalone-studio.md).

## Phase 10 · Slice 2 — Private project photos

Import up to six PNG, JPEG or WebP photos per project, at most 4 MB and 25 megapixels per image within the shared workspace limit. Originals and previews stay in the encrypted workspace after explicit save. Local Chromium covered invalid batches, duplicates, reordering, primary selection and unsaved removals. Next prepare manual exports without original file metadata. See [module notes](modules/standalone-studio.md).

## Phase 10 · Slice 1 — Encrypted local projects

The separate loopback app supports multiple product projects, search, explicit saves and manual locking. AES-GCM protects one workspace with a passphrase-derived key. A revision check prevents stale tabs overwriting newer edits. The encoded workspace limit is 32 MiB. Encryption and Chromium tests passed. Next add private original photos and selection. See [module notes](modules/standalone-studio.md).

## Phase 9 · P9-C7 — Launch readiness and decision preparation

The local assessment reconciles frozen acceptance and six generated preparation records across P9-C2 through P9-C6. See docs/PHASE_9_CLOSEOUT.md for the eleven open requirements, proposed owners and decision procedure. P9-C1 assignments and signed builds remain the first blocker. The local HOLD does not confer approval. External data transfers, paid AI, managed scopes and publication stay disabled. See [module notes](modules/operations.md).

## Phase 9 · P9-C6 — Seller beta and Customer feedback preparation

The private local packet covers Seller setup on mobile, draft review on Seller web and debug-only Customer shopping. Both synthetic journeys exercise consent, withdrawal, incident stops and retest routing. See docs/testing/private-beta.md. No participants were contacted and no trial observations were retained. Human acceptance and launch remain pending. See [module notes](modules/operations.md).

## Phase 9 · P9-C5 — TestFlight and store preparation

Six frozen-source packets cover Seller and Customer across TestFlight, App Store and Google Play. See docs/deployment/store-preparation.md for local regeneration and review. Shared source icons need branding review. Signed artifacts, device acceptance, disclosures and distribution authorization remain pending. No upload, invitation or publication occurred. See [module notes](modules/operations.md).

## Phase 9 · P9-C4 — Local production infrastructure qualification preparation

The frozen staging evidence was verified against P9-C1. The local preparation packet covers eight topology layers, nine pending production checks and 90,000 minimum mixed requests. See docs/deployment/phase-9-infrastructure.md for the offline command, worksheet and stop conditions. No production resources were contacted or qualified. Commercial launch stays on HOLD. See [module notes](modules/operations.md).

## Phase 9 · P9-C3 — Frozen independent review and dependency preparation

The local qualification packet reconciles the nine-control frozen review scope and 797 component entries. Internal evidence covers six controls. Independent review, signed candidate binding and six current advisory reports remain pending. See docs/security/phase-9-assessment.md. No external data transfers, paid AI, managed scopes or publication are enabled. See [module notes](modules/operations.md).

## Phase 9 · P9-C2 — Physical device acceptance preparation

The offline packet covers Seller and Customer on iOS 16+ and Android 10+. Run `node scripts/release/devices.mjs` to generate four deferred worksheets. See docs/testing/release-devices.md for evidence fields, approved timing limits, cleanup and validation. No devices were used. P9-C1 signing and roles remain pending, P9-C2 hardware execution is deferred and launch stays on HOLD. See [module notes](modules/operations.md).

## Phase 9 · P9-C1 — Private source freeze and approved targets

The owner approved private synthetic Seller and Customer testing and the P9-C1 budgets in scripts/release/objectives.json. Accepted revision 554d08f and its local evidence are frozen separately from the checkpoint tooling. See docs/PHASE_9_CLOSEOUT.md for verification, target definitions and outstanding assignments. Roles, signed builds and the signed candidate manifest remain pending. Commercial launch stays on HOLD. See [module notes](modules/operations.md).

## Phase 9 · Operations slice 21 — Consolidated Phase 9 local acceptance

Use `pwsh -NoProfile -File scripts/test-phase9.ps1` for the clean-revision acceptance run and inspect `.artifacts/security/phase9.json`. See docs/PHASE_9_ACCEPTANCE.md and docs/PHASE_9_CLOSEOUT.md for historical gaps and the fixed P9-C1 through P9-C7 exit criteria. The local report keeps commercial launch on HOLD. No owner closeout or publication approval has been granted. See [module notes](modules/operations.md).

## Phase 9 · Operations slice 20 — Fixed commercial closeout sequence

The seven checkpoints in docs/PHASE_9_CLOSEOUT.md assign all eleven commercial requirements exactly once. Thirteen release tests passed, including missing and duplicate requirement checks. P9-C1 requires a signed candidate, named owners and agreed budgets. Device testing remains deferred. Independent, production, distribution, trial and launch approvals remain pending. See [module notes](modules/operations.md).

## Phase 9 · Operations slice 19 — Infrastructure qualification evidence

The offline infrastructure verifier inventories six local Docker Desktop images, binds the staging recovery result to the source revision and checks separately signed production evidence against topology, rollback, availability and approved performance objectives. See docs/security/phase-9-assessment.md for the input contract and operator checks. No production deployment, independent approval or complete advisory evidence was available. All three gates remain open. See [module notes](modules/operations.md).

## Phase 9 · Operations slice 18 — Advisory coverage reconciliation

Run `node scripts/release/coverage.mjs` for local inventory refresh and six-family signed scan reconciliation. Exact paths and versions are available for 234 .NET, 432 npm and 131 hosted pub entries. Unknown, stale, missing, mismatched or unresolved results block completion. Native Android, iOS and image coverage depends on candidate-bound scanner attestations. No complete current signed advisory bundle was available. Cached NuGet results alone cannot meet the coverage gate. See [module notes](modules/operations.md).

## Phase 9 · Operations slice 17 — Independent review evidence validation

Run `node scripts/release/evidence.mjs` on a clean checkout. Missing independent evidence exits 2. The verifier regenerates the nine-control packet and checks the detached Ed25519 signature, independently supplied signer pin, candidate, validity window, exact control set and report hash. Self-assessment cannot fill the missing reviewer role. The owner confirmed no independent results are available. Launch stays on hold. See [module notes](modules/operations.md).

## Phase 9 · Operations slice 16 — Authenticated capacity test on local staging

Use `./scripts/test-staging.ps1 -Scale` with cached staging prerequisites. Four concurrent browser launches at a time establish 64 distinct generated Customer sessions. At 1.25-second intervals the test checks exact subjects, issuer and private caching with a Seller billing read every second batch. Across 16, 64 and 16 Customer stages all 5,820 reads passed. Stage p95 was 57, 84 and 24 ms. Peak sustained throughput was 51 requests per second for 100.5 seconds. Session logout, refresh denial and recovery passed. This single-host synthetic read profile excludes production topology, representative write mix and device latency. Launch remains on HOLD. See [module notes](modules/operations.md).

## Phase 9 · Operations slice 15 — Offline dependency audit

Run `./scripts/audit-dependencies.ps1` on Windows with resolved local assets and the NuGet.org advisory cache. Missing evidence stops the run and findings exit 2. Inspect `.artifacts/security/dependencies.json` for input hashes, cache times and findings. Two stale test graphs were refreshed from installed packages. The rerun checked 234 resolved .NET entries with 99 distinct package versions and zero cached matches. Registry and integrity metadata checks passed for 432 npm and 131 hosted pub entries. Cache freshness, npm and pub advisory coverage, installed byte verification and container image assessment remain open. See [module notes](modules/operations.md).

## Phase 9 · Operations slice 14 — Internal security control assessment

Run `./scripts/test-security-assessment.ps1` on a clean checkout. The internal assessment binds the review packet to HEAD, requires both .NET authority suites, release tests, fresh isolated staging and a restarted custody drill. Inspect `.artifacts/security/internal.json` for completion, scope and health evidence digest. Only a completed run for the intended revision counts. This assessment grants no independent approval. Privacy, devices, dependencies and signed candidate review stay open. See [module notes](modules/operations.md).

## Phase 9 · Operations slice 13 — Independent security assessment preparation

Run `node scripts/release/security.mjs` from a clean checkout for a local revision-bound inventory of dependency inputs and evidence references. The assessment guide in docs/security/phase-9-assessment.md defines review boundaries, evidence handling, findings and retests. Eight release tests passed. All nine controls await review and all eleven release gates remain pending. No evidence transfer, publication or paid AI. See [module notes](modules/operations.md).

## Phase 9 · Operations slice 12 — Sustained private HTTPS workload

Run `pwsh -File scripts/test-staging.ps1 -Sustained` on local staging. Ten 30-second windows with eight concurrent requests per batch passed 1,200 requests in 302.592 seconds. Each window checked 15 Customer reads, 15 Seller billing reads, 15 expected denials and 75 health probes. Fresh browser logins separate two rounds. Zero errors, window p95 22–28 ms and maximum 53 ms. Per-window and round latency checks, logout, restore and cleanup passed. This paced local workload leaves production capacity and device performance open. See [module notes](modules/operations.md).

## Phase 9 · Operations slice 11 — Isolated recovery-key custody rehearsal

Run `node scripts/staging/custody.mjs` after local staging. A disposable custodian process returns only a public key, stores encrypted PKCS#8 locally and exits. A new process receives a random unlock secret via stdin, checks the recipient fingerprint and receipt, then restores the encrypted package. Wrong-secret denial and full recovery passed. The harness removes its test directory. This models separate roles under one Windows account. The harness controls the secret and receipt. Actual enrollment, separate access controls, independent fingerprint confirmation and operator-held recovery material remain pending. Never supply live material or import untrusted archives. See [module notes](modules/operations.md).

## Phase 9 · Operations slice 10 — Extended staging performance validation

Run `pwsh -File scripts/test-staging.ps1 -Extended` for 36 paced batches spaced at least two seconds apart, with concurrency 4, 8 and 4. Each batch checks Customer access, exact Seller billing, cross-purpose denial and health. Every phase and the aggregate require exact counts, zero errors, p95 within 2 seconds and maximum within 5 seconds. All 192 requests passed locally with p50 12 ms, p95 24 ms and maximum 34 ms. The independent monitor observed unready then healthy. Restore, private media, identity and cleanup checks passed. This bounded drill leaves production capacity and release on hold. See [module notes](modules/operations.md).

## Phase 9 · Operations slice 9 — Continuous local monitoring

Installed and started the current-user sign-in task. Five tests passed and the independent process recorded idle with no alerts. Use `./scripts/staging-task.ps1 Install -Monitor`, `Status -Monitor` or `Remove -Monitor`. Inspect `.artifacts/operations/watch.json` for the latest 120 samples this session. Check heartbeat age before trusting it. Polling runs every 15 seconds idle and five seconds during announced staging, with pinned local TLS probes and alerts for guest access, backup age over 48 hours and recovery overdue after 26 hours. After a crash check the recorded process and owned resources before clearing orphaned active.json. Alerts stay local. See [module notes](modules/operations.md).

## Phase 9 · Operations slice 8 — Daily recovery verification

Installed the limited interactive Windows task at 09:00 local with missed-start catch-up. Its on-demand scheduler run passed all three cold restores under the retention lock. Use `./scripts/staging-task.ps1 Install`, `Status` or `Remove` in a trusted checkout. Requires the signed-in owner, Docker Desktop, Node and pwsh. Inspect `.artifacts/operations/recovery-status.json` and LastTaskResult. After forced termination check for live writers and owned Docker resources before manually clearing a stale retention lock. This verifies existing backups and does not create daily snapshots. See [module notes](modules/operations.md).

## Phase 9 · Operations slice 7 — Portable recovery architecture

Run `node scripts/staging/replica.mjs` to decrypt the newest staging generation under the current Windows user and seal platform, provider and media together using AES-256-GCM and an ephemeral RSA-3072 OAEP-SHA256 recipient. The sender holds the generation and digest separately. Local disk readback and fresh PostgreSQL recovery passed, including negative tests for substitution, tampering and wrong recipient. The drill removes its package. External transfer stays disabled. Real offsite protection still requires an approved independent destination, pinned recipient, separately protected receipt ledger and key custody, immutable retention and a second-host restore. See [module notes](modules/operations.md).

## Phase 9 · Operations slice 6 — Independent cold recovery and operational acceptance

Three retained generations passed cold restores in isolated containers. The final staging runner again passed all three operations tests, fresh identity sign-in, media integrity, 48 traffic checks with zero errors, cleanup, reopening all three backups and a cold restore of the newest. Local p50 was 8 ms and p95 was 14 ms. Release remains on hold. Next review offsite custody and sustained-load objectives. See [module notes](modules/operations.md).

## Phase 9 · Operations slice 5 — Bounded HTTPS load acceptance

Four workers verified 48 mixed Customer account, Seller billing and expected cross-purpose denials with zero errors. Local p50 was 9 ms and p95 was 14 ms. These are smoke measurements, not production capacity targets. Independent cold recovery follows. See [module notes](modules/operations.md).

## Phase 9 · Operations slice 4 — Private staging monitoring

The local monitor records status codes, timing and transitions without response bodies. During a controlled identity outage, liveness returned 200, readiness returned 503 and anonymous access remained 401. The system recovered to healthy. Bounded load validation follows. See [module notes](modules/operations.md).

## Phase 9 · Operations slice 3 — Identity-provider disaster recovery

The generated Keycloak realms use a dedicated PostgreSQL service. During the drill the original provider stops and an encrypted dump restores into a new database. A replacement provider starts without realm import. Fresh browser sessions match the original Customer subject and Seller billing projection. Monitoring follows. See [module notes](modules/operations.md).

## Phase 9 · Operations slice 2 — Encrypted local recovery points

The Windows staging runner encrypts the PostgreSQL archive and private original with AES-256-GCM. DPAPI protects each file key under the current user. The newest three verified generations are retained outside Git. Rotation, failed recovery and tampering tests passed. Identity disaster recovery follows. See [module notes](modules/operations.md).

## Phase 9 · Operations slice 1 — Docker runtime hardening

Read-only API and gateway containers run as app without Linux capabilities, with bounded temporary storage, diagnostics disabled and no privilege escalation. Process limits, private ingress headers and restart provisioning passed the full staging drill. Encrypted retention follows. See [module notes](modules/operations.md).

## Phase 9 · Staging slice 6 — Consolidated staging acceptance

Run `pwsh -File scripts/test-staging.ps1` for private Docker acceptance. Customer session logout and refresh denial, scoped database privileges, restart, recovery, foreign denial and cleanup passed. Commercial launch remains on hold. Next review retained backup and identity recovery controls. Physical testing stays deferred. See [module notes](modules/private-staging.md).

## Phase 9 · Staging slice 5 — Private media recovery

A Seller API upload created an immutable private PNG original in a dedicated MinIO container. A separate store received the archived bytes using the restored object ID. Both APIs returned the exact original for its owner and denied another Seller. The database comparison includes draft facts, evidence and media bindings. Final staging checks follow. See [module notes](modules/private-staging.md).

## Phase 9 · Staging slice 4 — PostgreSQL backup and independent restore

An in-memory custom-format pg_dump is restored transactionally to a fresh container. Eight table projections, migration history, exact replay, store privacy and foreign denial match through a second API. A clone-only hold raises its event count to fourteen while the source remains at thirteen. Private object recovery and final validation follow. See [module notes](modules/private-staging.md).

## Phase 9 · Staging slice 3 — Persistent staging commerce

The generated Seller provisions an account and an unpublished store. A stranger is denied. Twelve concurrent attempts consume exactly ten available holds. Consume, release, changed replay, missing confirmation and original receipt replay are checked through HTTPS. Thirteen journal events and the billing view survive API restart. Backup and restore follow. See [module notes](modules/private-staging.md).

## Phase 9 · Staging slice 2 — Genuine Customer Keycloak integration

Generated Seller and Customer users authenticate in Chromium through private HTTPS with authorization code and S256 PKCE. The driver intercepts the exact native callback before OS dispatch. Both issuers use explicit basic, profile and email scopes and exclusive API audiences. Customer account read and bidirectional purpose rejection passed. This does not test physical callback delivery. Commerce follows. See [module notes](modules/private-staging.md).

## Phase 9 · Staging slice 1 — Isolated Docker staging deployment

Release API and YARP run under Staging behind loopback Caddy HTTPS. PostgreSQL uses a fresh schema, scoped application role and migration script. A generated Keycloak container and scoped CA support both realms. The disposable run checks readiness and unauthenticated denial. Genuine browser authentication follows. See [module notes](modules/private-staging.md).

## Phase 9 · Services slice 8 — Schema readiness and recovery validation

Readiness now fails on missing commercial columns. The isolated PostgreSQL downgrade test verified populated history cannot be dropped and receipts survive. Regression passed 705 .NET, 124 Seller web, 61 Flutter and six release checks. 514 opt-in .NET tests and one Flutter check were skipped in the default runs. Separate live commerce acceptance passed. Next is authorized staging identity and recovery validation. Publication and paid AI remain off, physical devices deferred, commercial launch on hold. See [module notes](modules/production-services.md).

## Phase 9 · Services slice 7 — Customer identity discovery and readiness

Customer token validation and health checks share bounded HTTPS discovery with redirects disabled. The issuer and Keycloak certificate endpoint must match the configured realm. A wrong signing-key address makes readiness fail without contacting that address. Final regression follows. See [module notes](modules/production-services.md).

## Phase 9 · Services slice 6 — PostgreSQL restart and concurrency acceptance

The opt-in CommercialPersistenceTests fixture migrated an owned schema, used generated Keycloak Seller tokens, rejected a stranger and verified ten of twelve concurrent credit holds. After API restart it read one invoice and ten holds, returned the exact original receipt and denied revoked replay. No production credentials or shared migrations. Final hardening and regression follow. See [module notes](modules/production-services.md).

## Phase 9 · Services slice 5 — Authenticated private commerce API

Commerce__Mode=PrivateSimulation enables the scoped Seller API. Explicit confirmed operations use server-owned synthetic terms. All billing and store projections require current access. No live payments, publishing or AI dispatch. PostgreSQL acceptance follows. See [module notes](modules/production-services.md).

## Phase 9 · Services slice 4 — Persistent store commerce

The journal reconstructs channel drafts, net inventory, mock payment state and settlement reports. Commands load private Seller data inside the transaction. Store access requires current edit and approval rights. Replay checks the original actor and exact operation. No payment provider or publishing adapter. Private service endpoints follow. See [module notes](modules/production-services.md).

## Phase 9 · Services slice 3 — Durable subscription and credit history

CommercialEvents persists tenant-scoped typed events with actor, operation and sequence constraints. Ownership is rechecked before replay. Billing and zero-cost credit decisions rebuild at their original UTC times. Populated downgrade is refused. No live collections. Next is store commerce. See [module notes](modules/production-services.md).

## Phase 9 · Services slice 2 — Customer HTTPS mobile profile

Set Flutter CUSTOMER_ISSUER and CUSTOMER_API_ORIGIN together for the account-only application. Use the dedicated realm and bare API origin without a trailing slash. The native AppAuth flow and secure vault revalidate issuer and subject on restore. No test commerce, session sharing or public storefront. Persistent commercial storage follows. See [module notes](modules/production-services.md).

## Phase 9 · Services slice 1 — Dedicated Customer bearer authentication

Set CustomerIdentity__Issuer to a separate canonical HTTPS realm to enable GET /api/customer/account. It returns issuer and subject only. Requires RS256, an exclusive merchora-customer-api audience, merchora-customer-mobile authorized party and Bearer type. No shared identity settings changed. Next is Flutter sign-in. See [module notes](modules/production-services.md).

## Phase 9 · Slice 7 — Consolidated readiness and launch hold

Local regression passed with 700 platform, 124 Seller web, 59 Flutter and six release-tool tests. 513 platform tests and one Flutter test skipped. Both Android vault checks passed separately. Phase 9 remains open for physical devices, production services, independent validation, distribution, trials and owner launch approval. No paid AI or publication. See [module notes](modules/release-readiness.md).

## Phase 9 · Slice 6 — Seller beta and Customer feedback rehearsal

Synthetic journeys check explicit consent, ordered tasks, finite issue categories, blocker escalation and withdrawal. No real participant contact or collection. Launch review follows. See [module notes](modules/release-readiness.md).

## Phase 9 · Slice 5 — Private catalog security and latency probe

The local probe measures repeated private Seller catalog reads and rechecks guest, subject, tenant and revoked access. Its provisional stall threshold does not establish production capacity. Independent security and load reviews remain open. Beta rehearsal follows. See [module notes](modules/release-readiness.md).

## Phase 9 · Slice 4 — Deployment recovery rehearsal

The in-memory recovery drill verifies readiness loss, continued liveness and restoration of store identifiers. Production deployment, PostgreSQL and media restore evidence remain open. Security and performance follow. See [module notes](modules/release-readiness.md).

## Phase 9 · Slice 3 — TestFlight and store packet preparation

Both development identities, versions, labels and baseline transport settings were checked. Internal store copy and privacy review instructions are prepared. Signed archives, production identity, final disclosures, distribution and submission remain blocked. Deployment rehearsal follows. See [module notes](modules/release-readiness.md).

## Phase 9 · Slice 2 — Native vault and device readiness

Seller and Customer native storage tests passed on emulator-5554. Both temporary app installations were removed. Physical iPhone and Android trials are deferred by the owner. Store preparation follows. See [module notes](modules/release-readiness.md).

## Phase 9 · Slice 1 — Release assessment and gap review

The [release assessment](PHASE_9_ACCEPTANCE.md) lists all eleven release gates. A revision-bound report records HOLD even for a clean branch. Device testing follows. See [module notes](modules/release-readiness.md).

## Phase 8 · Slice 7 — Integrated commercial acceptance

The owner-approved isolated Phase 8 boundary passed all six areas in a joint Seller rehearsal. [Acceptance record](PHASE_8_ACCEPTANCE.md) covers nine focused tests, 698 passing .NET tests with 513 skipped, no migration drift, web type checks and 124 passing web tests. Phase 9 has not started. Next is release-readiness review. Live commercial activation, paid AI and publication remain disabled. See [module notes](modules/commercial-rehearsal.md).

## Phase 8 · Slice 6 — Mock AI credit ledger

Tenant invoice allowances support atomic holds, one completion per request, release on mock failure and term-bound usage history. Only deterministic zero-cost mock usage is accepted. The entitlement adapter is isolated from runtime registration. Next is integrated acceptance. See [module notes](modules/commercial-rehearsal.md).

## Phase 8 · Slice 5 — Tenant subscription billing simulation

The fixture supplies plan prices, store limits, credits and feature flags. UTC calendar invoices, declines, retries, cancellation at period end and explicit new term purchases run in memory per tenant. No automatic charge or production entitlement changes. Next is AI credit accounting. See [module notes](modules/commercial-rehearsal.md).

## Phase 8 · Slice 4 — Channel inventory synchronization

The fixture supplies a monotonic source version and current net ready stock from Seller. All staged channels update together by unique size and color. Delayed counts, ambiguous variants and unverified quantities fail closed. Restaged listings require fresh synchronization. Next is subscription billing. See [module notes](modules/commercial-rehearsal.md).

## Phase 8 · Slice 3 — Seller settlement simulation

Only delivered orders with a matching captured amount can enter a statement once. The sandbox rounds configurable basis-point fees per order, separates currencies and rejects stale refunds after reconciliation. Statements are read-only projections. No payouts or bank integration. Next is inventory synchronization. See [module notes](modules/commercial-rehearsal.md).

## Phase 8 · Slice 2 — Mock payment provider

The in-process provider checks the accepted order, final quote, currency precision and payment revision. Declines, retries, authorizations, voids, captures and full refunds have scoped operation receipts. No card data, provider credentials or money movement. Next is settlement reconciliation. See [module notes](modules/commercial-rehearsal.md).

## Phase 8 · Slice 1 — Private marketplace staging

Use a separate in-memory commercial sandbox per authorized store. Shopee, Lazada and TikTok staging accepts current approved listing snapshots, validates bindings and prices and records exact operation receipts. No external client, public route or publication. Next is mock payment processing. See [module notes](modules/commercial-rehearsal.md).

## Phase 7 · Integration slice 4 — Joint Android and Seller browser acceptance

The isolated run passed in 4m19s. Flutter signed in, restored its session, loaded the approved bag and submitted one request. Seller Chromium reserved stock, recorded mock payment, packed, shipped and delivered. Flutter verified the same order, tracking, six updates, two remaining units and logout. Phase 8 has not started. Paid AI and publication stay disabled. See [module notes](modules/customer-seller-integration.md).

## Phase 7 · Integration slice 3 — Flutter Seller preview mode

CUSTOMER_SELLER_LINK enables signed-in catalog refresh, thumbnail display, currency-aware checkout, Seller tracking and status history in debug rehearsals. The linked UI omits simulated Seller actions. Analyzer and ten Flutter tests passed. See [module notes](modules/customer-seller-integration.md).

## Phase 7 · Integration slice 2 — Generated private catalog and checkout bridge

WEB_TEST_LINK=1 with the storefront fixture starts a loopback-only Customer API with its own generated issuer. The first page of THB listings uses approved image thumbnails and server-held offer pins. Checkout revalidates through Seller, with subject-specific history, tracking and unread state. No standalone simulated transitions are registered. See [module notes](modules/customer-seller-integration.md).

## Phase 7 · Integration slice 1 — Scoped Customer order ownership

The isolated fixture can bind a requester to an existing Seller rehearsal. Seller access is rechecked and the requester can only read their orders, accept a quote or cancel. The existing public Seller contracts remain unchanged. Joint acceptance follows before Phase 8. See [module notes](modules/customer-seller-integration.md).

## Phase 7 · Slice 9 — Private Flutter acceptance

2026-12-26. The owner approved Phase 7 private Flutter development closeout upon successful regression, isolated API and Android emulator acceptance. [Slice 9 acceptance](PHASE_7_ACCEPTANCE.md) passed with synthetic stores and temporary test orders. Shared identity activation, actual Seller integration, iOS validation, external push, payments and release remain separate. Keep paid AI, publication and managed scopes disabled.

## Phase 7 · Slice 8 — Private account preferences

Save a sample display alias and default demo address with revision checks and account isolation. Signing out or losing a session clears order data, preferences, cart and local favorites. The configured login uses the shared identity protocol. No actual customer address is collected. Nine Flutter tests and server checks passed. See [module notes](modules/customer-mobile.md).

## Phase 7 · Slice 7 — Customer notifications

Every order change adds an in-app event. Refresh the inbox and acknowledge updates for the current order revision. Read status is subject-bound in the temporary API. No external push service. Eight Flutter tests and fixture checks passed. See [module notes](modules/customer-mobile.md).

## Phase 7 · Slice 6 — Private checkout and order tracking

Signed-in customers can review a test order with a synthetic address. A loopback-only in-memory fixture validates catalog prices, mode, stock and owner on every operation. Unchanged cart retries retain the same request ID. Explicit demo actions simulate a seller quote at the estimated price, shipment and delivery. No Seller data or payment provider is connected. Seven Flutter tests, analysis and dotnet fixture checks passed. See [module notes](modules/customer-mobile.md).

## Phase 7 · Slice 5 — Single-store cart

Combine variants and edit quantities within one sample store and mode. Ready stock uses fixture limits and pre-orders allow up to ten units per variant. Totals use integer cents. Flutter analysis and seven tests passed. See [module notes](modules/customer-mobile.md).

## Phase 7 · Slice 4 — Product search and variant details

Shop all products or browse one store. Filter by category and favorites, sort by title, and select variants. The catalog uses four existing synthetic Phase 2 images and integer USD cents. Flutter analysis and six tests passed. See [module notes](modules/customer-mobile.md).

## Phase 7 · Slice 3 — Private store discovery

Debug builds support guest discovery of two synthetic stores by city, name or description with a following filter. Release builds have no public directory. Flutter analysis and five tests passed. See [module notes](modules/customer-mobile.md).

## Phase 7 · Slice 2 — Shared identity protocol and private session

Customer uses its own AppAuth system-browser PKCE client, callbacks and secure vault. Only debug builds can target generated customer realms. The local test API checks issuer, audience, client, subject and expiry. Restore revalidates before exposing account state. The shared mobile client remains disabled. Three tests, Flutter analysis and the .NET fixture build passed. See [module notes](modules/customer-mobile.md).

## Phase 7 · Slice 1 — Flutter foundation

Separate Android and iOS targets with Discover, Cart, Orders, Inbox and Account navigation. Flutter analysis and the signed-out navigation test passed. See [module notes](modules/customer-mobile.md).

## Phase 6 · Slice 8 — Private rehearsal closeout

2026-12-26. The owner approved closing Phase 6 for private Seller web rehearsals if regression, browser and live PostgreSQL checks passed. [Slice 8 acceptance](PHASE_6_ACCEPTANCE.md) passed. Public storefronts, guest access, real customers, live orders, payments, delivery and external notifications remain separate. Paid AI, publication and managed scopes remain disabled.

## Phase 6 · Slice 7 — Fulfilment and private activity inbox

The store rehearsal inbox shows status changes on refresh, with an ordered activity history and simulated payment, packing, tracking and delivery. Only fixed TEST- tracking references are accepted. A simulated refund before shipment releases the hold. Shipped and delivered quantities remain consumed in this rehearsal store. No provider traffic, notifications outside the app, live payments or shipments. Fifteen scoped API tests, TypeScript, 124 Seller tests and browser checks passed. See [module notes](modules/order-management.md).

## Phase 6 · Slice 6 — Seller confirmation and test reservations

Only current product approvers with editing rights may reserve, decline or quote. Store and draft locks serialize ready-stock acceptance. Active reservations reduce remaining preview quantities without changing physical counts. Requesters can cancel before packing. Pre-orders and personal shopping require explicit sourcing verification, a positive final quote and requester acceptance. Every acceptance checks current offers. Thirteen API and 124 Seller tests plus TypeScript passed. See [module notes](modules/order-management.md).

## Phase 6 · Slice 5 — Persistent private order requests

Confirm a single-store cart with a demo address. The server reloads scoped offers under locks, checks exact revision, currency and price, and stores a private receipt with a creator-bound replay key. Retry an unchanged uncertain request in the same tab. The development fixture caps history at 100 orders per store. Editors see their own orders and product approvers with editing access see the store queue. Ten scoped API tests, 124 Seller tests, Chromium and TypeScript passed. See [module notes](modules/order-management.md).

## Phase 6 · Slice 4 — Single-store preview cart

Add up to ten variants of one mode and currency. The tab keeps cart snapshots for browsing between pages. Edit quantities, remove lines or clear the cart. Totals use integer minor units. No reservations occur in the cart. TypeScript, 123 tests and Chromium reload and isolation checks passed. See [module notes](modules/customer-shopping.md).

## Phase 6 · Slice 3 — Product details and preferences

Switch variants to see their current price and verified quantity or an estimate requiring confirmation. Follow the preview store or mark favorites. Only identifiers persist within this tab and session. TypeScript, 122 Seller tests and mobile-width Chromium preference isolation passed. See [module notes](modules/customer-shopping.md).

## Phase 6 · Slice 2 — Private discovery and product links

Search approved titles, brand, category or model across catalog pages. Filter by exact category and mode and sort by catalog name. Product URLs recheck the same store authorization and current listing. Nine scoped tests, TypeScript and 122 Seller tests passed. See [module notes](modules/customer-shopping.md).

## Phase 6 · Slice 1 — Private storefront preview

From the private catalog, open Preview storefront for grid and list views. A scoped read checks current editor access, active product, approval, photo, availability and prices. Only customer-facing fields and internal preview references cross this boundary. Unavailable entries are omitted from each twelve-candidate page. Nine API tests, TypeScript and 122 Seller tests passed. See [module notes](modules/customer-shopping.md).

## Phase 5 · Slice 8 — Private manual export closeout

2026-12-26. The owner approved closing Phase 5 for private Seller web manual export if regression, browser ZIP and live Android emulator checks passed. [Slice 8 acceptance](PHASE_5_ACCEPTANCE.md) passed. Official templates, direct integrations, physical devices and release remain separate. Paid AI, publication and managed scopes remain disabled. No further owner closeout is pending for this scope. Phase 6 has not started.

## Phase 5 · Slice 7 — Listing validation and download history

Readiness checks reject invalid stock, prices, duplicate SKUs, missing fields and incomplete Shopee tiers. The ZIP reports checks and image enlargement. Retry by reviewing again. Identical bytes yield a stable reference. The current tab retains up to 20 deduplicated request references scoped by store and session, without product data. This is request history only, with no claim of filesystem delivery or publication. TypeScript, 122 Seller tests and image checks passed. See [module notes](modules/marketplace-publishing.md).

## Phase 5 · Slice 6 — Channel image formatting

The approved image is re-encoded locally. Store packages use native dimensions in PNG. TikTok Shop, Shopee and Lazada use 1200, 1000 and 1600 pixel square JPEG working presets respectively. Full-frame fit uses white padding. Metadata records source and output sizes and enlargement. Corrupt or oversized images stop the package. TypeScript, 121 tests and Chromium pixel checks passed. See [module notes](modules/marketplace-publishing.md).

## Phase 5 · Slice 5 — Lazada manual worksheet

Lazada groups delivery details, package weight, color, size, selling price and quantity under each seller SKU. Pre-orders carry a null quantity. TypeScript and 121 Seller tests passed. See [module notes](modules/marketplace-publishing.md).

## Phase 5 · Slice 4 — Shopee manual worksheet

Shopee models reference consistent size and color option indexes. A partially filled tier blocks export. Shipping weight is converted from grams to kilograms. TypeScript and 120 Seller tests passed. See [module notes](modules/marketplace-publishing.md).

## Phase 5 · Slice 3 — TikTok Shop manual worksheet

Choose TikTok Shop after approving the corresponding listing. The additional JSON worksheet groups seller SKUs, options, prices and verified quantities under each product. Check regional codes in Seller Center. Worksheets are Merchora transfer aids with no direct import compatibility guarantee. TypeScript and 119 Seller tests passed. See [module notes](modules/marketplace-publishing.md).

## Phase 5 · Slice 2 — Destination mappings

Review category and brand codes, the destination model attribute, shipping service and packed weight for each download. These package-only inputs never modify confirmed facts. Ready stock uses the verified count and other modes carry no stock commitment. TypeScript and 118 tests passed. See [module notes](modules/marketplace-publishing.md).

## Phase 5 · Slice 1 — Private manual packages

Select one to five products in the private catalog, check readiness and explicitly download a ZIP. The current editor session must still have access to every selected product and immutable approved photo. Only current approved listings qualify. Each package contains JSON and re-encoded images. Review the contents before sharing outside Merchora. Seller TypeScript and 117 tests passed. See [module notes](modules/marketplace-publishing.md).

## Phase 4 · Slice 12 — Private Seller web closeout

2026-12-26. Phase 4 closed for private Seller web development under the owner's conditional approval after [Slice 12 acceptance](PHASE_4_ACCEPTANCE.md). Paid AI, publication and managed scopes remain disabled. Marketplace export, order reservations, physical devices and release remain separate. The live test followed a synthetic product from sourcing to private approval and rechecked the listing after a Seller web restart. Phase 5 marketplace export is next on the roadmap.

## Phase 4 · Slice 11 — Private listing previews and approval

Each store product keeps separate store, Shopee, Lazada and TikTok Shop listing drafts. Edit title and description, review the selected approved photo reference, active variants and destination prices, then explicitly submit. Approval and rejection require product approval rights in addition to editing rights. Stale inputs require a fresh draft. Archive remains private. No published transition, public endpoint, external call or paid AI. Eight scoped tests, TypeScript and 115 Seller tests passed. Consolidated acceptance remains. See [module notes](modules/product-catalog.md).

## Phase 4 · Slice 10 — Catalog browsing and batch management

Browse 12 products per page. Search by product name or variant SKU, sort by name and filter archived status or approved photos. Select up to 50 of one status across pages. Review then confirm an atomic archive or restore. The server rejects unauthorized, stale, duplicate and mixed-status operations. Seven scoped tests, TypeScript and 115 Seller tests passed. Private listing controls are next. See [module notes](modules/product-catalog.md).

## Phase 4 · Slice 9 — Explicit private product conversion

A Ready draft with an active variant can be converted after review. Each source draft has one private master ID. Confirmed attributes, active variant details and the highest approved photo reference are copied on explicit creation or refresh. The photo may be absent. Costs, seller notes and stock are separate. Six scoped tests, TypeScript and 115 Seller tests passed. Catalog browsing is next. See [module notes](modules/product-catalog.md).

## Phase 4 · Slice 8 — Store and channel prices

Keep independent private prices for the current store, Shopee, Lazada and TikTok Shop per variant. Enter destination units per source unit (up to eight decimals, exactly one for the same currency). Conversion and converted unit cost round to nearest, ties away from zero. Destination overrides recalculate estimated profit using the base fee rate. Repricing invalidates dependent quotes. No exchange feed, marketplace integration or publication. Five scoped tests, TypeScript and 115 Seller tests passed. Private catalog conversion is next. See [module notes](modules/pricing.md).

## Phase 4 · Slice 7 — Unit pricing and profit

Set per-unit shipping, handling, packaging, tax and promotional costs in the purchase currency. Fees are a seller-entered percentage of selling price. Margin divides total cost by one minus fee and target fractions. Markup multiplies cost by one plus markup before dividing by one minus fee. Round suggested prices up to the minor unit, fees and displayed percentages to nearest with ties away from zero. Overrides recalculate profit and can show a loss. Changed cost, source, draft or variant requires repricing. Four API and calculation tests, type checks and 115 Seller tests passed. Currency conversion is next. See [module notes](modules/pricing.md).

## Phase 4 · Slice 6 — Physical counts by variant

Save an absolute count only after inspecting that variant. Positive counts require current ready-stock verification. Rechecking availability, changing the variant, expiry, or a changed source removes the effective balance until recount. Previous counts stay visible. Reservations and order acceptance remain separate. Scoped API, TypeScript and 115 Seller tests passed. Pricing is next. See [module notes](modules/inventory.md).

## Phase 4 · Slice 5 — Product variants and seller SKUs

Each draft supports up to 100 size and color combinations including one standard option with both fields blank. Archived options reserve the combination and SKU. Store-wide seller SKU checks include draft and variant writes under a shared store lock. Manufacturer SKUs remain separate. API, TypeScript and 115 Seller tests passed. Inventory is next. See [module notes](modules/product-catalog.md).

## Phase 4 · Slice 4 — Fulfilment and availability

Store editors can [configure ready stock, pre-order or personal shopper sourcing](modules/inventory.md) and record purchase status. A seller check is current for up to 24 hours. Purchased, physically verified ready stock qualifies for review only. No stock counts, reservations, order acceptance, paid AI, publication or managed activation. Phase 4 remains open. Product variants and variant SKUs are next.

Release builds, migration alignment, TypeScript, 673 .NET tests (513 opt-in skips), 115 Seller tests and both mobile-width photo checks passed. A controlled browser test covered expiry and stale saves. The live 390 px Keycloak and PostgreSQL browser test verified all three modes, explicit confirmation, persistence and invalidation after changing to returned. The development migration and restart preserved all seven fingerprint groups for 17 drafts. No new emulator or physical-device acceptance is claimed.

## Phase 4 · Slice 3 — Private receipts and supporting documents

[Source shop evidence](modules/product-sourcing.md) supports explicit private uploads, pending upload recovery, authorized downloads, archiving and restoration. Authenticity evidence remains unverified. Phase 4 stays open with ready-stock, pre-order and personal shopper configuration next. Paid AI, publication and managed scopes remain disabled.

Release builds, migration alignment, TypeScript, 671 .NET tests (513 opt-in skips), 114 Seller tests and both mobile-width photo checks passed. A live 390 px browser with generated Keycloak identity, PostgreSQL and MinIO verified receipt and simple PDF byte equality, anonymous denial, missing CSRF denial, archive, blocked retrieval and restore. Temporary storage was removed. After the isolated development migration and service restart, seven fingerprint groups matched across 17 drafts. No new emulator or physical-device acceptance is claimed. PDF format checks do not provide malware scanning.

## Phase 4 · Slice 2 — Private purchase costs and discounts

Store editors can [record unit prices and purchase costs](modules/product-sourcing.md) for each linked source shop. The selected currency is saved independently of the shop default. Phase 4 remains open. Receipt attachments and authenticity evidence are next. Paid AI, publication and managed scopes remain disabled.

Release builds, migration alignment, TypeScript, 670 .NET tests (513 opt-in skips), 113 Seller tests and both mobile-width photo checks passed. The live 390 px browser workflow against generated Keycloak identities and isolated PostgreSQL verified THB discount preview, independent purchase cost, save and reload, JPY input reset and cancellation. The additive migration on the persistent development fixture preserved all seven fingerprint groups for 17 drafts. No emulator acceptance was performed for this slice.

## Phase 4 · Slice 1 — Private product sourcing

Store editors can [create and reuse source shops](modules/product-sourcing.md), edit shared shop details and save a private supplier reference and notes against a saved draft. Shop creation and draft assignment are separate actions. No inventory, cost, AI or publication operations are enabled. Phase 4 remains open. Purchase costs, discounts and currency handling are next.

Release build and migration alignment passed. 663 .NET tests passed with 513 opt-in skips, alongside 110 Seller tests, TypeScript and both mobile-width photo checks. The private-original fault test runs separately to avoid competing for decoder slots. The generated Keycloak, PostgreSQL and private storage browser run passed with sourcing at 390 CSS pixels, including independent creation, explicit assignment, shared branch edits and reload. The isolated development migration retained all seven Phase 3 fingerprint groups across 17 drafts. This slice has no new device acceptance claim.

## Phase 3 · Slice 11 — Private Photo Studio closed

2026-12-25. The owner approved closing Phase 3 upon passing pinned checks for private Seller web Photo Studio including Android emulator Chrome. [Slice 11 acceptance](PHASE_3_ACCEPTANCE.md) passed. Physical devices, native release, external AI, export and publication remain separate. Paid AI, managed scopes and publication stay disabled.

Candidate 13f2071 passed the live generated Seller browser and Android workflow, including a Seller web restart. A separate restart of the persistent test database, object store, API and web preserved all seven fingerprint groups. Phase 4 product sourcing, pricing and catalog is next and has not started. Earlier pending entries below are historical.

## Phase 3 · Slice 10 — Studio Gallery integration

Gallery cards show the latest saved private version, with read-only history and separate capture access. Processing and approval filters apply before pagination. Batch review refreshes both indicators without changing identification readiness. No schema change, paid AI, managed scopes or publication.

Local validation passed with 661 .NET tests (513 skipped), 109 Seller tests, TypeScript and both mobile-width Chromium workflows. Live-stack, emulator and restart validation remain for Slice 11. Phase 3 stays open pending that evidence and explicit owner closeout.

## Phase 3 · Slice 9 — Output sizes and private thumbnails

Seller web offers five exact listing sizes within the existing 1,024 px limit. JPEG and WebP quality is part of immutable edit history and replay. Version history displays encoded byte counts and lazy, authorized 160 px PNG thumbnails generated from saved versions. No schema change, provider, export, publication or Gallery preview change. Paid AI and managed scopes remain disabled.

Type checking, 109 Seller tests, mobile-width Chromium and 660 .NET tests passed. 513 .NET tests were skipped. Live deployment and emulator acceptance remain for exit. Next is Slice 10 for Gallery integration. Phase 3 remains open through Slice 11 and explicit owner closeout.

## Phase 3 · Slice 8 — Guided automatic framing and product protection

Private Seller web now estimates a product outline locally, suggests centered crops with adjustable padding and keeps manual control. The editor requires a fresh detail check for each risky edit before saving a private version. No change to storage, permissions, approval, draft facts or readiness. Paid AI, publication and managed scopes remain off.

Seller type checking, 107 tests and the mobile-width Chromium editor workflow passed. Live backend and emulator acceptance were not repeated for this slice. Slice 9 covers output sizes and private thumbnails. Phase 3 remains open through Slice 11 and owner closeout.

## Phase 3 · Slice 7 — Native setup startup

PR run 51704965136 passed browser logout but both setup runs stopped before the first Flutter phase. The XCTest assistant now requests accessibility during bootstrap and waits for the scoped sign-in phase before searching Safari. Early termination fails the handoff. The PR Android driver also stopped after connecting while the parallel branch job passed. Hosted checks and owner closeout remain pending.

## Phase 3 · Slice 7 — WebKit polling correction

All 12 PR jobs passed on 2925aa9. The follow-up branch run 51702313243 timed out before logout submission. Restore the successful consent and exact label query, retaining the single button lookup and single frame read per poll. The test still requires actual provider logout and signed-out relaunch. Owner closeout remains pending.

## Phase 3 · Slice 7 — iOS logout verification

PR run 51697144093 passed native browser and full setup on 2925aa9. The concurrent branch run lost a Safari snapshot during logout. Both checks now capture the enabled logout button's location during polling, require a hittable target inside the app and avoid repeat consent scans once Safari presents the web view. The 11 local fixture tests passed. Owner closeout remains pending.

## Phase 3 · Slice 7 — PR #1 iOS retry

Run 51622747481 attempt 2 passed native browser restoration. Setup stopped at the username assertion before password entry. Both tests now type into the WebKit username field directly, check a fresh field query and allow one bounded correction of incomplete fixture input before password entry. Both exact username checks remain mandatory. Hosted verification and owner closeout remain pending.

## Phase 3 · Slice 7 — PR fixture follow-up

The iOS browser and process restoration check passed on PR run 51618300125. Android storage passed with DDS restored. The discovery scenario now retries only an initial AppAuth discovery failure once. Both ADB reverse mappings must succeed. A parallel consent run also exposed a null response socket during pipelined traffic. Owned proxies take the local port from the incoming request socket while retaining exact host checks. The real disposable consent workflow, 102 Seller tests, syntax checks and Dart analysis passed locally.

## Phase 3 · Slice 7 — Hosted fixture reliability

PR #1 reached a real iOS token exchange and two API reads before a stale accessibility snapshot during handoff. The UI test now inspects the mirrored prompt in one snapshot. The three macOS checks run sequentially within each workflow to limit queue contention. Android retains DDS because Flutter's integration test comparator stream requires it. Allow one retry for an explicit DDS startup failure before test interaction. Assertion failures remain fatal.

Disposable PostgreSQL setup and recovery wait for TCP rather than accepting the initialization socket. The Admin browser host has a separate migration startup deadline. Local checks covered 102 Seller tests, five fixture operations, generated candidate MFA, 15 Admin read and 10 command browser cases. The read run began before the readiness change. These are local results. Hosted native validation and Phase 3 owner closeout remain separate.

## Phase 3 · Slice 7 — PR #1 follow-up

The permission migration refuses downgrade before EF can remove its history row. It preserves the specific retained-consent refusal ahead of the general staged or quarantined schema check. All 28 disposable operation-consent and seven withdrawal sweep cases passed locally. The source persistence job now allows 35 minutes for the full sequence with unchanged per-suite deadlines. The informed consent network test passed locally and in PR run 51613228278.

The iOS fixture reuses only warmed public Keycloak styles and scripts. The simulator test refreshes a stalled browser viewport before entering credentials in the same authorization session. All 101 Seller tests passed locally. Native execution requires the hosted macOS check. No login, permission or withdrawal assertion was removed.

## Phase 3 · Slice 7 — PR #1 database permission correction

The Studio original, evidence and photo version trigger functions inherited PostgreSQL's default PUBLIC execution grant. This caused the Admin database checks to reject the schema. Apply `20261224100157_RestrictStudioTriggerExecution` after PhotoApprovals. It removes those three grants without replacing triggers or changing saved data. Downgrade intentionally keeps the narrower permissions. No Admin role checks or activation settings changed.

## Phase 3 · Slice 7 — Consolidated acceptance and gap review

The [acceptance ledger and fixed finish plan](PHASE_3_ACCEPTANCE.md) record the six-slice workflow on Android emulator Chrome against the isolated live stack. Version 6 of the Canvas pouch was approved. Version 7 restored version 5 exactly. Restart checks, anonymous denial, database fingerprints, 657 backend tests, 100 Seller tests and controlled browser recovery passed.

Next is Slice 8 for guided framing and product protection. Phase 3 remains open through Slice 11 and explicit owner closeout. Paid AI, publication and managed scopes remain disabled.

## Phase 3 · Slice 6 — Private photo restoration and recovery

[Restoration](modules/product-studio.md#restore-an-earlier-photo) appends a byte-identical unapproved copy to immutable photo history. Scoped editors can restore an earlier version without approval permission. The original approvals remain attached to their original versions. No new schema change is required beyond Slice 5.

The Seller production build, 657 non-live .NET tests and 100 Seller tests passed. API coverage includes exact JPEG and PNG recovery, stale requests, cross-store denial, edit permission loss, replay after history advances, create/restore operation conflicts, and unchanged draft and approvals. In apps/seller-web, `node tests/cutout-browser.mjs` verified cancellation, explicit confirmation, interrupted-response retry and retained approval labels at 390 px using simulated responses. Live-stack and device validation remain outstanding.

Phase 3 remains open pending consolidated acceptance and owner closeout. Paid AI, publication and managed scopes remain disabled.

## Phase 3 · Slice 5 — Private photo review and approval

Seller web supports [side-by-side comparison and explicit approval](modules/product-studio.md#review-and-approve-a-private-photo). Approval belongs to one immutable version. No automatic promotion or publication occurs. Apply migration `20261224070834_PhotoApprovals` before rollout.

The production Seller build, 656 non-live .NET tests, 100 Seller tests and rebuilt EF model check passed. API tests covered revocation, stale revision and version count, scoped denial, replay, duplicate protection and retained history. In apps/seller-web, `node tests/cutout-browser.mjs` verified comparison, confirmation reset, exact retry and history in 390 px Chromium with simulated responses. A disposable PostgreSQL 17 fixture with a minimal draft table exercised the three photo migrations, immutable approval and version guards, and populated downgrade refusal. The complete live stack and devices were not tested. No shared migration was applied.

Phase 3 remains open pending later work and owner closeout. Private restoration is proposed next. Paid AI, publication and managed scopes remain disabled.

## Phase 3 · Slice 4 — Local photo enhancement

[Photo Studio](modules/product-studio.md#enhance-a-photo) now compares brightness, contrast, saturation and sharpening adjustments against the same cropped and isolated source. The private version record stores the four settings alongside any cutout. The combined recipe fits the existing 256-character column. Deploy Seller web and API together. No migration is required.

The production Seller build, 655 non-live .NET tests and 100 Seller tests passed. API tests covered decoded pixels, transparent edges, solid fills, replay conflicts for each setting, unchanged draft and parent bytes, and recipe serialization. Running `node tests/cutout-browser.mjs` in apps/seller-web verified comparison pixels, reset and the save request in 390 px Chromium using synthetic input and a simulated save. Live stack, physical devices and real product color accuracy remain unverified for this slice.

Phase 3 remains open pending later work and owner closeout. Photo review and explicit approval are proposed next. Paid AI, publication and managed scopes remain disabled.

## Phase 3 · Slice 3 — Local foreground isolation

Seller web and the server renderer support [edge-connected background removal](modules/product-studio.md#isolate-a-product). Optional corner, tolerance and background settings use the existing immutable edit record. No schema change is required. Update the API and Seller web together. Paid AI, publication and managed scopes remain disabled.

All 654 non-live .NET tests and 99 Seller tests passed, along with the production Seller build. API tests decoded saved versions, checked foreground and enclosed details, replay conflicts, empty-mask rejection, unchanged drafts and prior bytes. From apps/seller-web, run `node tests/cutout-browser.mjs` to check the editor at 390 px with a synthetic image and simulated save. This passed separately from API persistence tests. Live stack, real product accuracy and physical devices were not exercised in this slice.

Phase 3 remains open pending later slices and owner closeout. Local product-preserving enhancement is proposed next.

## Phase 3 · Slice 2 — Interactive photo editing

Seller web now saves cropped, rotated and resized PNG, JPEG and WebP images as immutable private versions. See [Photo Studio](modules/product-studio.md#phase-3--private-photo-versions) for usage and migration order.

Release build, EF model check, 653 non-live .NET tests, 98 Seller tests and production Seller build passed. Tests cover crop pixels, invalid edits, changed-operation conflicts, parent versions and format handling.

In the isolated development store, mobile-width Chromium at 412 px saved Canvas pouch versions 3–5 as JPEG (480 × 384), WebP (240 × 240) and PNG (180 × 120). All five reopened after reload. Database fingerprints matched the baseline for the 17 products, facts, evidence, source media and all three pre-existing version payloads. Only the isolated database received the migration. Physical-device validation remains separate.

Phase 3 remains open. Next proposed work is local background removal and product segmentation. Paid AI, publication and managed scopes remain disabled.

## Phase 3 · Slice 1 — Professional Photo Studio

[Private photo versions](modules/product-studio.md#phase-3--private-photo-versions) are implemented. The development database received the additive migration. Release solution and production Seller builds passed, as did 652 non-live .NET tests, 95 Seller tests and EF model alignment. API checks cover exact replay, stale revisions, replaced angles, corrupt sources, immutable retrieval, scope isolation and revoked edit access.

In the isolated store, mobile-width Chromium created two versions for Canvas pouch (Gallery sample) and one for Harbor test tote. Verified original, preview and second-angle selection, saved history after reload, older image retrieval, anonymous denial and PostgreSQL mutation guards. All 17 drafts remained Ready with previews. Database fingerprints for drafts, 199 confirmed details, 239 evidence entries, 13 original bindings and seven angles were unchanged.

Android Chrome rejected the local issuer certificate. Browser acceptance used a separate Chromium process pinned to the development certificate. Emulator and physical-device validation remain open for this slice. Next proposed work is seller-controlled crop, resize and rotation. Phase 3 remains in progress. Paid AI, publication and managed scopes stay disabled.

## Phase 2 post-closeout - First preview on a saved draft

Seller web supports one explicit preview attachment to a saved draft without a preview. The API and Seller builds, 9 Studio tests and 95 Seller tests passed. In Android emulator Chrome, removing the staged photo kept the test pouch at revision 1. Saving it advanced to revision 2 with identical six-field evidence history, Ready status and working thumbnail and enlarged preview. Batch review reported 15 Ready with previews. Physical camera acceptance remains separate. No owner closeout is pending for the private development scope.

## Phase 2 post-closeout - Equivalent Harbor GTIN scans

Android Chrome read Harbor EAN-13 `2000000000022` and GS1 QR `02000000000022` in both orders. Each unsaved review retained a single selected GTIN and DEMO-02 match. The saved tote remained Ready at revision 2 with eight unchanged values. The production Seller build and 95 tests passed. Physical camera testing on Android and iPhone remains separate.

## Phase 2 post-closeout - Android emulator upload retest

The standard development TLS proxy now supports Studio preview saves, original uploads and sync with route-specific limits. All 93 Seller tests passed. Android Chrome recognized the Orchard EAN and QR as one GTIN, extracted five OCR fields and matched mock DEMO-01. A new preview save reached duplicate SKU rejection. The existing private mug saved at revision 2 and its 530,254-byte PNG downloaded byte-for-byte after reload. All eight fields remain pending seller confirmation. Next, repeat with physical camera and gallery pickers on Android and iPhone. Device acceptance remains separate from the closed development scope.

## 2026-12-23 - Phase 2 slice 23 - owner-approved development closeout

**Phase 2 private Seller web development is closed.** The owner conditioned closeout on pinned validation. Candidate `ecf60b6d9ec2cc2a2486744c9e17ea707c3a7f95` passed 650 non-live .NET cases, 93 Seller cases, type and build checks, EF alignment, offline Chromium, one live Seller workflow and owned storage cleanup. See the [22-slice ledger, limitations and owner decision](PHASE_2_ACCEPTANCE.md). No further closeout decision remains for this scope.

Physical devices, native clients, real provider and independent verification, identity, Admin operations and release remain separate. Paid AI, publication and managed scopes stay disabled. Earlier progress entries below are historical.

## 2026-12-23 - Phase 2 slice 22 - integrated Gallery status and recovery

[Gallery workflow and recovery](modules/product-studio.md#gallery-workflow-and-recovery) delivered in private Seller web. Migration tested in disposable resources only. Paid AI, publication and managed scopes stay disabled.

Next is Slice 23, consolidated exit validation against a pinned revision and the owner decision. The development boundary and final owner closeout remain pending. Physical devices, identity, Admin operations and release remain separate.

## 2026-12-23 - Phase 2 slice 21 - specifications and evidence history

[Extended specifications and evidence history](modules/product-studio.md#extended-specifications-and-evidence-history) delivered for private Seller web drafts. The migration was exercised on disposable resources only. Paid AI, publication and managed scopes remain disabled.

Next is Slice 22, integrated Studio Gallery status, retry and review. The proposed development boundary and final owner closeout remain pending. Physical devices, identity, Admin operations and release remain separate.

## 2026-12-23 - Phase 2 slice 20 - local QR and mock recognition

[Local QR and recognition](modules/product-studio.md#local-qr-and-recognition) delivered for Seller web. Consolidated acceptance passed. Matching is limited to synthetic references. Evidence is temporary. Paid AI, publication and managed scopes remain disabled.

Next is Slice 21, extended facts and durable provenance. The proposed development boundary and final owner closeout remain pending. Physical devices, identity, Admin operations and release remain separate.

## 2026-12-22 - Phase 2 slice 19 - guided capture and photo editing

[Guided capture](modules/product-studio.md#guided-capture-and-photo-editing) includes local hints, retakes, batch import and explicit layout sync. The consolidated runner passed with synthetic camera and image fixtures and disposable PostgreSQL and MinIO. No shared migration applied. Physical devices, identity, Admin operations and release stay separate.

Next is Slice 20, local QR and provider-independent recognition. The development boundary and final owner closeout remain pending. Paid AI, publication and managed scopes remain disabled.

## 2026-12-22 - Phase 2 slice 18 - resumable private sync

[Quick capture sync](modules/product-studio.md#resumable-sync) adds explicit resumable transfer, private ordered photos, current permission checks, exact replay and revision conflict handling. Migration tested on disposable resources only. Paid AI, publication and managed scopes remain disabled.

Next is Slice 19, guided capture and photo editing. The Phase 2 development boundary and final owner closeout remain pending. Physical devices, identity, Admin operations and release remain separate.

## 2026-12-22 - Phase 2 slice 17 - offline quick capture delivered

[Seller web quick capture](modules/product-studio.md#offline-quick-capture) supports multiple local products and photos, encrypted storage, manual cleanup and offline restart. The consolidated run passed 647 .NET tests, 86 Seller tests, type checks, Release and production builds, the persistent Chromium restart test and isolated live browser acceptance. No physical-device claim. Paid AI, publication and managed scopes remain disabled.

Next is Slice 18, explicit resumable sync with current authority and private multi-photo bindings. No local draft uploads yet. Device and Admin workstreams remain separate. Development-boundary approval and owner closeout are pending.

## 2026-12-22 - Phase 2 slice 16 - consolidated Studio acceptance and gap review

[Acceptance ledger and finish plan](PHASE_2_ACCEPTANCE.md) cover slices 1–15 and all ten roadmap areas. At f6f69a6 the Release build, 647 non-live .NET tests, Seller type check, 83 web tests, production build and one selected live Chromium test passed with owned storage cleanup. Slice 10 remains partial. No fresh physical-device or release claim.

Next is Slice 17, protected offline quick capture. The proposed seven-slice plan ends with Slice 23 and explicit owner closeout. The development boundary needs owner approval. Physical devices, Admin operations and release remain separate. Paid AI, publication and managed scopes remain disabled.

## 2026-12-22 - Phase 2 slice 15 - Studio Gallery readiness delivered

[Gallery readiness](modules/product-studio.md#gallery-readiness) filters saved identification status before counting and paging. Cards and read-only batch review show missing fields and pending confirmations without additional fact values. Paid AI, publication and managed scopes remain disabled.

Release test build and 647 .NET tests passed with 513 opt-in skips. Seller type checks, 83 tests and production build passed. The separate PostgreSQL and Chromium run verified combined filters, cross-page review, unchanged facts and revisions, stale selection rejection, preservation of unsaved edits and owned cleanup. Next recommended work is consolidated Studio acceptance against the Phase 2 roadmap. Phase 2 remains open pending further work and owner closeout. Physical device and Admin operational approvals remain separate.

## 2026-12-22 - Phase 2 slice 14 - identification readiness delivered

[Readiness summaries](modules/product-studio.md#identification-readiness) cover missing facts, identifier issues, validation and confirmation status. Review acknowledgement stays local. Paid AI, publication and managed scopes remain disabled.

Type checks, 83 Seller tests and production build passed. Isolated Chromium verified duplicate feedback, missing fields, read-only review, acknowledgement reset, pending confirmations and saved revision display. Temporary storage and data were removed. Next recommended work is read-only readiness indicators and filtering in the private gallery. Phase 2 remains open for implementation and owner closeout. Physical-device and Admin operational approvals remain separate.

## 2026-12-22 - Phase 2 slice 13 - unified identification review delivered

[Unified review](modules/product-studio.md#unified-identification-review) compares barcode and OCR readings against loaded draft facts and unsaved edits. Per-field decisions stage unconfirmed edits only. Paid AI, publication and managed scopes remain disabled.

Type checks, 79 Seller web tests and production build passed. Isolated Chromium with generated identities and disposable storage verified nested dialog cancellation and reopening, real decoding of synthetic images, combined conflict resolution, locked facts and cleanup. Next validate the combined workflow with real packaging on physical iPhone Safari and Android Chrome. Device and Admin approvals remain separate. Phase 2 remains open for further implementation and owner closeout.

## 2026-12-22 - Phase 2 slice 12 - structured OCR suggestions delivered

[Local label review](modules/product-studio.md#local-label-ocr) suggests product name, brand, model and SKUs. Each suggestion requires approval before staging. Pending and saved confirmations remain locked. Paid AI and publication remain disabled.

Type checks, 77 Seller tests and production build passed. Isolated Chromium exercised actual English OCR on a generated four-line image, approval reset, SKU destination selection, simultaneous staging of two approved edits, preservation of unchecked and confirmed values, save and owned cleanup. Next test varied real labels and performance on iPhone Safari and Android Chrome alongside the outstanding physical barcode checks.

## 2026-12-22 - Phase 2 slice 11 - local English label OCR delivered

[Seller-reviewed label extraction](modules/product-studio.md#local-label-ocr) stages one editable text field per reading. Saved and pending confirmations stay protected. No additional database writes, paid AI or publication were enabled.

Type checks, 75 Seller web tests and production build passed. Isolated Chromium with generated identities and disposable storage exercised actual Tesseract recognition of a generated English PNG, cancellation, same-origin requests, manual correction, staging and confirmation locks. Owned cleanup passed. Next validate real labels, memory and recognition performance on iPhone Safari and Android Chrome alongside the open slice 10 scanner gate.

## 2026-12-22 - Phase 2 slice 10 - phone acceptance in progress

[Android emulator checks](modules/product-studio.md#phone-acceptance) covered Chrome permission recovery, live rotation, cancellation and gallery review. Type checks, 73 Seller tests, production build and isolated Chromium integration passed, including simulated permission denial and rejected continuous-focus constraints. Next run the physical matrix on iPhone Safari and Android Chrome, including real-label autofocus. Neither phone was connected. Paid AI and publication remain disabled.

## 2026-12-22 - Phase 2 in progress - local barcode scanning delivered

[Seller web scanning](modules/product-studio.md#phase-2---local-barcode-scanning) reads camera frames and local photos. Explicit review stages a validated GTIN. Only a separate save checks store duplicates and persists facts. Paid AI, publication and managed scopes remain disabled.

Seller type checks, 73 tests and production build passed. The isolated Chromium run with generated Keycloak identities, PostgreSQL and temporary MinIO passed after changing the simulated camera to emit continuous frames. It covered track shutdown, preview, cancellation, invalid photos, equivalent GTIN conflicts, confirmation, reload and cleanup. Next recommended work is physical iOS and Android browser acceptance with real labels.

## 2026-12-22 - Phase 2 in progress · manual GTIN management delivered

[Manual barcode entry](modules/product-studio.md#phase-2--manual-barcode-entry) supports GTIN-8, GTIN-12, GTIN-13 and GTIN-14. Entered digits and individual seller confirmation are preserved. Store-scoped duplicate checks use a 14-digit comparison key. No external lookup, scanning, paid AI, publication or managed activation was introduced.

Release build and EF consistency passed. The .NET suite passed 646 tests with 513 opt-in skips. Seller web type checks, 68 tests and production build passed. The separate live PostgreSQL test verified competing equivalent identifiers, direct invalid check-digit rejection and unique index enforcement. Chromium with generated Keycloak and disposable MinIO verified invalid entry, retained duplicate edits, deliberate confirmation, reload, gallery privacy and owned cleanup.

Migration 20261222013756_StoreScopedStudioGtin ran only in disposable resources. Shared deployment and physical device checks remain open. Next recommended slice is local barcode scanning with explicit review before saving.

## 2026-12-22 - Phase 2 in progress · SKU management delivered

[Product identification](modules/product-studio.md#phase-2--product-identification) adds seller and manufacturer SKUs to private Seller web drafts. Each type reserves its own trimmed, case-insensitive identifier per store. Independent confirmation, explicit replacement and clearing use the existing revision and permission checks. The API and UI preserve leading zeros and spelling.

Release build and EF consistency passed. The .NET suite passed 641 tests with 513 opt-in skips. Seller web type checks, 67 tests and production build passed. Live PostgreSQL checks verified competing connections produced a single winner and the unique index rejected a direct duplicate. Chromium with generated Keycloak and disposable MinIO verified duplicate feedback, retained input, confirmation, replacement, persisted provenance, reload and owned cleanup.

Migration 20261222013023_StoreScopedStudioSkus ran only in disposable resources. Shared deployment and physical device checks remain open. Paid AI, publication and managed scopes remain disabled. Next recommended slice is barcode and GTIN entry with check-digit validation.

## 2026-12-22 - Phase 2 in progress · structured draft facts delivered

Seller web and the scoped draft API support [brand, category, model and description](modules/product-studio.md#phase-2--structured-draft-facts) with independent seller-entered and seller-confirmed provenance. Explicit changes, clearing and the name save share one revision and transaction. Gallery and review summaries omit these private details.

Release build and EF model consistency passed. The .NET suite passed 639 tests with 513 opt-in skips. Seller web type checks, 66 tests and production build passed. Live Chromium with generated Keycloak, PostgreSQL and disposable MinIO verified individual confirmation, editing after ticking confirmation, authorized replacement, reload, four persisted values and sources, gallery privacy and owned cleanup. API tests covered invalid fields, forged provenance, atomic conflict handling, clearing, omission, sibling store isolation and revoked permission.

Migration 20261222005907_StructuredStudioFacts was applied only in disposable resources. Shared rollout and physical device checks remain open. Provenance records current seller input only. Paid AI, publication and managed scopes remain disabled. Next recommended slice is private SKU fields and store-scoped duplicate checks.

## 2026-12-22 - Phase 2 in progress · Studio Gallery batch review delivered

Seller web supports [read-only review](modules/product-studio.md#phase-2--read-only-batch-review) of up to 48 selected drafts across gallery pages and filters. The client keeps selection in memory. Each review retrieves only saved summaries after current scoped permission and exact revision checks. Stale and inaccessible selections return no partial data. No schema change, approval, original media read, paid AI, publication or managed activation was introduced.

Release build and EF consistency passed. The .NET suite passed 637 tests with 513 opt-in skips. Seller web type checks, 64 tests and production build passed. Live Chromium with generated Keycloak, PostgreSQL and disposable MinIO passed selection order, hidden counts, page selection and removal, preserved editor input, unchanged confirmed names, stale revisions, revoked access and cleanup. Physical devices were not tested.

Next recommended slice is structured private draft facts with per-field provenance and confirmation.

## 2026-12-22 - Phase 2 in progress · Gallery filters and sorting delivered

[Private Studio Gallery](modules/product-studio.md#phase-2--private-studio-gallery) combines literal name search, ascending or descending name order, seller name confirmation and saved preview availability. Filtering precedes counts and paging within the current authorized store. Choices persist across pages and reset on navigation. No migration, original storage read, paid AI, publication or managed activation was added.

Release build and EF consistency passed. The .NET suite passed 636 tests with 513 opt-in skips, including gallery coverage for duplicate names, filtered paging, invalid values and isolation. Seller web type checks, 63 tests and production build passed. The separate Chromium run with generated Keycloak identities, PostgreSQL and MinIO passed combined filters, descending pagination, empty results, clear, retained edits, phone-width layout, revoked access and fixture cleanup. No physical device was tested.

Next recommended slice is private gallery multi-selection and read-only batch review.

## 2026-12-22 - Phase 2 in progress · private Studio Gallery delivered

[Studio Gallery](modules/product-studio.md#phase-2--private-studio-gallery) adds 12-item pages, literal name search, confirmation state and authorized PNG thumbnails and previews. No schema change, original media read, paid AI or publication is required. Managed scopes remain disabled.

Release build and EF model consistency passed. The .NET suite passed 636 tests with 513 opt-in skips. Tests cover duplicate names across pages, literal search, store and tenant mismatches, wrong issuer, revoked access and image throttling. Seller web type checks, 62 tests and production build passed. Two early Chromium runs timed out in the settings flow. The final fixture separates gallery and setup sellers and the API budgets image traffic independently from seller commands. The complete Chromium rerun passed against generated Keycloak, PostgreSQL and disposable MinIO, including 13 drafts across two pages, no matches, unsaved edits, phone-width gallery layout, image dimensions, anonymous and revoked denial, original recovery, settings and cleanup.

This is Seller web coverage only. Pages are live reads and can shift during concurrent edits. Next recommended slice is gallery filtering and sorting.

## 2026-12-21 - Phase 2 in progress · private originals delivered

Seller web supports explicit attachment and download of one [private original](modules/product-studio.md#phase-2--private-originals) per saved draft. The API validates images, checks current owner and edit grants, pins an immutable digest and uses conditional object creation. The initial preview and confirmed facts remain independent.

Release build and EF model consistency passed. The .NET suite passed 634 tests with 513 opt-in skips. Coverage includes JPEG, PNG, WebP, invalid content and limits, lost replies, byte mismatch, scoped denial, revoked editing and recovery. Seller web type checks, 62 tests and production build passed. The separate live Chromium test passed with generated Keycloak identities, PostgreSQL and disposable MinIO. It checked explicit PNG upload, CSRF denial, byte-exact retrieval, identical retry, anonymous object denial, rejected database mutation and owned fixture cleanup.

No shared migration, storage provisioning or physical device test was performed. Originals stay unavailable until the API has private storage settings. Shared bucket policy, backup and retention approval remain deployment work. Paid AI, publication and managed scopes remain disabled. Next recommended slice is a paginated private Studio Gallery.

## 2026-12-21 - Phase 2 in progress · first Studio slice delivered

[Private Seller draft creation and capture](modules/product-studio.md) is available in Seller web after the additive migration. It includes explicit versioned saves, one optional immutable preview per new draft, seller-confirmed name protection and a deterministic center-pixel mock. Authority is checked against the current scoped owner and product editing grant. No paid AI, catalog write, publication, managed activation or shared database migration was performed.

Release build and EF model consistency passed. The .NET suite passed 631 tests with 513 opt-in skips. Seller web type checks, 62 tests and production build passed. The separate live Chromium Seller test passed against generated Keycloak identities and disposable PostgreSQL, including preview upload, confirmation, explicit replacement, reload, exact row count and revision, tenant ownership and unpublished state. The test uses a synthetic PNG. Physical cameras and native apps were not exercised.

Next recommended work is private original media storage and scoped retrieval. The current capture is a preview only. Phase 1 remains closed and [Admin operational approvals](deployment/admin-s6-operations.md) remain open.

## 2026-12-21 - Phase 1 Seller P1-C3 complete

The owner directed foundation closeout. Rechecked the [pinned Seller report](PHASE_1_ACCEPTANCE.md) against GitHub run 50204747601 at a192992. Seven required jobs passed across attempts. The separate Admin job failed and the overall run remains failed. No new runtime, native or physical-device tests were executed for this documentation review.

The [S6 review](deployment/admin-s6-operations.md#operational-decision-record) matched the tracked implementation digest. Five approvals remain open. Managed scopes stay disabled and recovery stays blocked. Identity, Admin and device/release work continue separately. Next when requested is Phase 2 private Smart Product Studio draft capture.

---

Earlier entries describe status at delivery time.

## 2026-12-21 — Phase 1 P1-C3 awaiting owner closeout · Admin S6 owned consumer acceptance passed

The [S6 readiness record](testing/admin-s6-readiness.json) confirms only the scoped generated effects. Keycloak ended one candidate session and retained the operator session. Two independently keyed SQLite processes applied and retained denial, including an offline store and a dropped acknowledgment. The active store denied the stale candidate before materialization. Current PostgreSQL state, cohort, drain, quarantine and off-marker checks passed. Managed scopes stayed disabled and recovery stayed fenced.

Local Release build passed without warnings or errors. The final build passed 630 deterministic .NET tests, 16 Node contracts and all 12 S6 phases with Keycloak 26.4.7, Chromium 159 and PostgreSQL 17.7. Existing cutover and consent browser modes passed nine phases each. The persistence, service and combined withdrawal regressions passed 31, 20 and 7 cases respectively before the final S6-only stale-session check. All live drivers confirmed owned cleanup. The initial provider probe found an inactive session after code replay. S6 now exercises code replay on the incident login and requires positive active candidate and operator controls before delivery. Hosted CI and a new full S4 release run were not executed.

**Readiness decision** — shared operation and activation remain blocked. The [runbook](deployment/admin-s6-operations.md) records outstanding ownership, retention and key custody, independent restore, deployed inventory, cutover and incident evidence. Next is owner review of those artifacts. No shared deployment or real subject has been changed. Seller closeout remains independent.

## 2026-12-21 — Phase 1 P1-C3 awaiting owner closeout · Admin S5 disposable browser acceptance complete

The [S5 browser gate](deployment/admin-s5-consent.md) passed all nine phases on Keycloak 26.4.7, Chromium 159 and PostgreSQL 17.7. It verified signed generated identity, decline and reconsideration, separate unchecked candidate and operator confirmations, original-operation admission recovery after response loss, withdrawal cancellation, audit rollback, wrong-key refusal, restart, exact retry and post-withdrawal denial. Managed scopes stayed off. Browser processes, hosts, containers and owned artifacts were removed.

Release build passed with zero warnings or errors. All 630 deterministic tests, eight provider contracts, nine existing provider cutover phases and 47 PostgreSQL regressions passed with no skips. The three PostgreSQL modes were acquisition (20), service (20) and authenticated withdrawal sweep (7). An early same-origin form failed because the browser suppressed its origin under the initial referrer policy. The final host uses same-origin referrers and exact POST origin enforcement. The lost-response test verifies committed state and exact replay independently of browser error events.

The test runner provisions opaque cookies in the contexts that completed genuine MFA. Only the browser-facing host restarts. Generated assertions do not establish real human suitability. Hosted CI and the full 21-mode S4 release runner were not rerun. The S4 report remains bound to its prior revision. Next is separately scoped S6 external acknowledgment and operational readiness. Seller closeout, real activation and publication remain separate.

## 2026-12-21 — Phase 1 P1-C3 awaiting owner closeout · Admin S4 disposable guarded/fenced acceptance complete

The [S4-C report](testing/admin-s4-coverage.json) covers 15/15 dependency paths, 47/47 action requirements and 162/162 variants. The combined fixture observed 59 guarded and 103 fenced variants, including 19 retired credentials. Managed scopes stayed off before and after. No unknowns, failures or skips in the final run.

Local Release validation passed 630 deterministic .NET tests, 8 provider contracts, 9 genuine Keycloak 26.4.7 / Chromium 159 provider phases and 376 PostgreSQL 17.7 cases in 21 source modes. All drivers confirmed cleanup. Input SHA-256 `2a0ce54cbd152f710b43c65055ddd83c3dfccfb94ea8939c44febf128f423d4d` covers the staged executable revision over base `b972965`. The test assembly and module are bound separately. See [reproduction and comparison](testing/identity-source-consent-invalidation.md#admin-s4-c-release-candidate).

Earlier attempts exposed a partial downgrade and intermittent fixture failures during lifecycle setup and callback inspection. The staged downgrade now stops before any protection is removed. The final run used serial drivers and consolidated owner connections for provisioning, counts, inspection and teardown. No earlier failed attempt supplied final evidence.

Hosted CI and shared deployment were not exercised. Next recommended Admin work is S5 genuine owned identity and consent browser acceptance. External operations, activation and Seller P1-C3 remain separate.

## 2026-12-21 — Phase 1 P1-C3 awaiting owner closeout · Admin S4-B complete

The [authenticated withdrawal sweep](testing/identity-source-consent-invalidation.md#admin-s4-b-authenticated-withdrawal) verified 59 guarded variants across DEP-01–07 and DEP-12 in a combined disposable fixture. Eight admissions and three withdrawals yielded 11 source operations, 11 audits, 11 receipts and three recovery-blocked manifests. Review history and unrelated business data stayed intact. Managed scopes remained off.

Release build passed with zero warnings or errors. All 630 deterministic and 90 disposable PostgreSQL tests passed without skips across the sweep (7), inventory (3), service (20), decisions (25), cutover (18), lifecycle flow (5) and base persistence (12). Each driver confirmed cleanup. PostgreSQL rejected an early missing-guard deletion attempt. The passing test hides a single guard from non-owner roles using fixture-only row security.

Next is [S4-C](deployment/admin-s4-closeout.md), observed fences for 103 variants and revision-bound closeout. Generated credentials only. Hosted CI, genuine provider rerun and full host census remain unverified here. Seller closeout remains separate.

## 2026-12-21 — Phase 1 P1-C3 awaiting owner closeout · Admin S4-A complete

[Executable S4 inventory](deployment/admin-s4-closeout.md) covers 15 paths, 47 action requirements and 162 variants with 25 expected surfaces. The disposable PostgreSQL census checked 41 generated roles (22 retained, 19 retired). The verifier rejects missing, extra, stale, unobserved and substituted evidence. Synthetic evidence is confined to tests. No path observations were added to the ledger. Other paths remain fenced and managed scopes disabled.

Release build passed with no warnings or errors. All 630 deterministic tests including ten inventory cases and 38 PostgreSQL cases passed without skips on the final run. Inventory (3), cutover (18), lifecycle flow (5) and base persistence (12) confirmed cleanup. One earlier cutover case failed opening an owner connection during fixture setup. Role provisioning now reuses one owner connection per fixture. No provider, hosted CI or actual host census was run.

Two slices remain. Next is S4-B authenticated withdrawal validation across guarded variants. S4-C must verify remaining fences and issue the final closeout report.

## 2026-12-21 — Phase 1 P1-C3 awaiting owner closeout · Admin S4 review complete, acceptance open

[Consolidated dependency review and fixed closeout plan](deployment/admin-s4-closeout.md). Four paths have guarded private operations, four mix guarded and fenced functions and seven depend on fences alone. The review reconciled 15 path names and 47 action requirements with the application contract and verified linked files and named CI modes. A source-only observation ledger cannot certify other fixture inventories. Managed scopes remain disabled.

Release build passed with no warnings or errors. Reran 620 deterministic .NET tests, eight Node provider-contract tests, 18 disposable cutover cases and five consolidated lifecycle cases without skips. Both PostgreSQL drivers confirmed owned cleanup. Other evidence is from the cited prior work. No genuine provider, browser, hosted CI, shared deployment or complete all-path sweep was run for this review.

Three slices remain. Start with S4-A executable inventory and negative coverage checks, then S4-B authenticated withdrawal sweep and S4-C observed fences and final evidence. No runtime or schema changes in this review.

## 2026-12-21 — Phase 1 P1-C3 pending owner closeout · Admin S4 consolidated lifecycle validation passed

Seller P1-C1/C2 evidence remains pinned. The separate Admin S4 workstream now has [consolidated disposable lifecycle evidence](architecture/decisions/0069-source-lifecycle-flow.md). A single identity-bound enrollment progressed through MFA validation, independent review and activation with fresh sessions. Original receipts were recovered after simulated response loss and after activation. Four between-action withdrawals preserved earlier history and blocked further consumption. Managed scopes stayed disabled.

Release build passed without warnings or errors. All 620 deterministic tests and 76 disposable PostgreSQL cases passed without skips across consolidated flow (5), consumption (19), lifecycle projections (22), cutover (18) and base persistence (12). All drivers confirmed cleanup. Generated fixtures and private adapters only. No real provider, HTTP, browser, shared database or hosted CI run.

Next recommended work is a consolidated S4 dependency coverage review against the remaining fenced paths before selecting further integration work. This validation does not authorize managed cutover.

## 2026-12-21 — Transactional source-bound MFA proof consumption

[ADR 0068](architecture/decisions/0068-source-step-consumption.md) commits the disposable lifecycle transition, audit, operation, receipt and exact reference consumption together. Exact retries require current dependencies and the original live sessions. Other paths stay fenced and managed scopes disabled.

Release build passed without warnings or errors. All 620 deterministic tests and 134 distinct disposable PostgreSQL cases passed without skips on completed gates. Coverage included consumption (19), step reads (17), derivation (17), lifecycle reads (22), lifecycle writes (19), cutover (18), broker (10) and base persistence (12). The existing four-stage lifecycle assertion failed once. Its cause is unknown. Two consecutive full lifecycle reruns passed. Drivers confirmed cleanup. Generated fixtures only. No hosted CI, browser, genuine provider or shared database validation.

Next recommended work is a consolidated disposable end-to-end lifecycle test from source-bound ValidateMfa through independent Review and Activate, with fresh sessions, receipt recovery and withdrawal between actions. Keep runtime activation separate. Seller Phase 1 closeout remains unchanged.

## 2026-12-21 — Stored candidate MFA proof-step eligibility

[ADR 0067](architecture/decisions/0067-stored-step-eligibility.md) adds a private SELECT-only reader. Both snapshots verify the exact stored step and current dependencies. Other paths remain fenced and managed scopes disabled.

Release build passed without warnings or errors. All 620 deterministic tests and 125 disposable PostgreSQL cases passed without skips. Coverage included stored reads (17), derivation (17), roots (15), callback reads (14), lifecycle projections (22), cutover (18), broker (10) and base persistence (12). PostgreSQL rejected two initial fixture updates to protected proof history. The corrected fixtures insert a short-lived step and a foreign-scope envelope directly. The full gate passed on rerun. All drivers confirmed cleanup. Generated data only. No real provider, browser, shared database or hosted CI run.

Next recommended work is disposable transactional proof-step consumption bound to the exact lifecycle operation and receipt, with replay, withdrawal ordering and rollback checks. Seller Phase 1 closeout remains separate.

## 2026-12-21 — Source-bound candidate MFA proof steps

[ADR 0066](architecture/decisions/0066-source-candidate-steps.md) adds private derivation from the sealed root for the original operation and reference. The writer revalidates dependencies before and after insertion. Managed scopes remain off and other paths fenced.

Release build passed with no warnings or errors. All 620 deterministic tests and 114 disposable PostgreSQL cases passed without skips. Coverage included steps (17), roots (15), callback reads (14), consent and claims (28), cutover (18), candidate broker (10) and base persistence (12). All drivers confirmed cleanup. Generated fixtures only. No genuine provider, browser, hosted CI or shared database run.

Next recommended work is disposable read-only eligibility for the exact stored proof step with fresh dependency, expiry, revocation and withdrawal checks. Keep consumption and lifecycle mutation separate. Seller Phase 1 closeout is unchanged.

## 2026-12-21 — Source-bound candidate MFA proof roots

[ADR 0065](architecture/decisions/0065-source-candidate-roots.md) adds one encrypted root per claimed challenge, reusing issued sessions. The existing unique challenge index enforces consumption. Managed scopes remain disabled and other paths fenced.

Release build passed without warnings or errors. All 620 deterministic tests and 123 disposable PostgreSQL cases passed without skips across roots (15), callback reads (14), consent and claims (28), reservations (26), cutover (18), candidate broker (10) and base persistence (12). The initial callback cancellation case failed opening an owner connection during fixture setup. The entire callback suite passed on rerun. Drivers cleaned up owned fixtures. Generated facts only. No real provider, browser, hosted CI or shared database validation.

Next recommended work is disposable source-bound proof-step derivation with exact operation binding, dependency revalidation, withdrawal ordering and rollback tests. Seller Phase 1 closeout remains separate.

## 2026-12-21 — Claimed challenge callback eligibility

[ADR 0064](architecture/decisions/0064-claimed-callback-eligibility.md) adds a private SELECT-only check against generated candidate MFA facts. Both snapshots verify current dependencies, sessions, reservation, consent and claim. Other paths remain fenced and managed scopes stay off.

Release build passed with zero warnings or errors. All 620 deterministic tests and 90 disposable PostgreSQL cases passed without skips. Coverage included claimed callbacks (14), consent and claim (28), challenge eligibility (18), cutover (18) and base review persistence (12). All five fixtures confirmed cleanup. No genuine provider, browser, shared environment or hosted CI run.

Next recommended work is disposable source-bound candidate MFA proof root persistence with atomic one-shot consumption, withdrawal ordering and rollback checks. Seller Phase 1 closeout stays separate.

## 2026-12-20 — Candidate operation consent and one-shot claim

[ADR 0063](architecture/decisions/0063-candidate-operation-consent.md) adds private consent and claim roles, explicit operation-specific confirmation and immutable evidence in disposable PostgreSQL. Exact consent retries preserve the first record. Only one claim succeeds. Other paths remain fenced and managed scopes remain off.

Release build passed without warnings or errors. EF reported no pending model changes. Passed 620 deterministic tests and 146 disposable PostgreSQL cases without skips. The 28 new cases include 16 withdrawal orderings and both rollback paths. Regressions covered reservations (26), eligibility (18), decisions (25), lifecycle (19), review persistence (12) and staged cutover (18). An initial empty downgrade exposed a SQL delimiter error. The corrected migration passed both round trip and exact populated-history rejection tests. All drivers confirmed cleanup. Synthetic inputs only. No provider, browser, hosted CI or shared database run is claimed.

Next recommended work is a read-only claimed-challenge eligibility check against generated candidate MFA callback facts. Seller Phase 1 closeout stays separate.

## 2026-12-20 — Reservation withdrawal and rollback coverage

Extended [ADR 0062](architecture/decisions/0062-source-challenge-reservations.md) acceptance with the reverse proposer and independent reviewer lock orders and two queued withdrawals behind forced rollbacks. All 26 disposable reservation cases passed without skips. The Release build passed with zero warnings or errors and the driver removed its owned fixture. No runtime changes or managed activation. Other paths remain fenced. The next recommended slice remains operation-specific candidate consent and one-shot claim.

## 2026-12-20 — Candidate challenge reservations and deny-only cancellation

[ADR 0062](architecture/decisions/0062-source-challenge-reservations.md) adds an unregistered reservation writer and separate local cancellation profile. Reservation holds the ordered union of participant dependency locks through commit. Exact retries require current eligibility. Cancellation survives withdrawal and only marks the original reservation withdrawn. Other paths remain fenced and managed scopes remain off.

Release build passed without warnings or errors. Passed 620 deterministic tests and 121 disposable PostgreSQL cases with no skips. The 22 new cases include eight withdrawal orderings and both rollback paths. Regressions covered challenge eligibility (18), issued lifecycle reads (22), broker (10), lifecycle (19), review persistence (12) and cutover (18). An initial issued lifecycle run failed during source fixture seeding with InvalidOperationException. All 22 passed unchanged on a fresh database. The cause was not isolated. All drivers confirmed cleanup. No real provider, browser or hosted CI execution is claimed.

Next recommended work is disposable operation-specific candidate consent and one-shot challenge claim with withdrawal-order and rollback tests. Seller Phase 1 closeout stays separate.

## 2026-12-20 — Candidate challenge binding and eligibility

[ADR 0061](architecture/decisions/0061-source-bound-candidate-challenge.md) adds an unregistered SELECT-only challenge adapter for issued operator and candidate sessions. It checks an opaque, short-lived binding on two snapshots. No operation reservation, consent recording, proof creation or token release occurs. Other paths stay fenced and managed scopes remain off.

The Release build passed with zero warnings or errors. All 620 deterministic tests and 121 disposable PostgreSQL cases passed without skips. The 18 new cases ran with separate regressions for candidate sessions (21), issued operator lifecycle reads (22), candidate broker (10), security API (20), review persistence (12) and cutover (18). All drivers confirmed cleanup. Authentication facts were synthetic. No genuine provider, browser or hosted CI execution is claimed.

Next recommended work is disposable challenge reservation and deny-only cancellation with dependency locks and withdrawal-order tests. Seller Phase 1 closeout remains separate.

## 2026-12-20 — Source-bound candidate sessions

[ADR 0060](architecture/decisions/0060-source-bound-candidate-sessions.md) adds an unregistered candidate issuer, validator and deny-only local revocation adapter. Both withdrawal orderings passed for all three operations. Only candidate session roles and audited withdrawal participate after staging. Managed scopes remain off.

The Release build passed without warnings or errors. All 620 deterministic tests and 102 disposable PostgreSQL cases passed without skips. The 21 new cases ran with separate regressions for issued operator lifecycle projections (22), candidate broker (10), private lifecycle (19), review persistence (12) and staged cutover (18). All drivers confirmed cleanup. Authentication facts were synthetic. No genuine provider, browser, shared database or hosted CI validation was performed.

Next recommended work is a disposable candidate challenge binding and read-only eligibility check using issued operator and candidate sessions. Keep proof creation, token release, lifecycle commands, BFF and workers fenced. Seller Phase 1 closeout remains separate.

## 2026-12-20 — Issued security sessions for lifecycle reads

[ADR 0059](architecture/decisions/0059-issued-security-session-lifecycle-reads.md) connects private issued handles to guarded lifecycle context, confirmation and known-operation receipts. Both read-only snapshots derive the scoped lookup independently. Stored digests and legacy hashes fail closed. Token release, lifecycle mutation, broker, BFF and workers stay fenced in this fixture. Managed scopes remain off.

Release build passed without warnings or errors. All 620 deterministic tests and 100 disposable PostgreSQL cases passed without skips. The expanded 22-case lifecycle gate ran with issued handles. Separate regressions covered issuance (14), validation and revocation (16), private security API (20), security web (10) and staged cutover (18). All drivers confirmed cleanup. No genuine provider, browser or hosted CI execution is claimed.

Next recommended slice is disposable source-bound candidate session issuance, validation and deny-only revocation with withdrawal-order tests. Seller Phase 1 closeout remains separate.

## 2026-12-20 — Source-bound security session issuance

[ADR 0058](architecture/decisions/0058-source-bound-security-session-issuance.md) adds an unregistered private issuer for generated security callers. It holds admission and source locks through commit, serializes the live session limit and returns a local handle only after success. Withdrawal first prevents issuance. Issuance first permits subsequent denial and local revocation. Token release, lifecycle mutation, broker, BFF and workers remain fenced. Managed scopes remain off.

Release build passed without warnings or errors. Passed 620 deterministic tests and 93 owned PostgreSQL cases with no skips. The 14 issuance tests ran alongside regression coverage for session validation and revocation (16), lifecycle projections (14), review persistence (12), private lifecycle (19) and staged cutover (18). All drivers confirmed cleanup. No provider, browser, hosted CI or shared environment validation was performed.

Next recommended work is to exercise issued sessions directly in guarded lifecycle projections. Lost commit acknowledgements have no handle recovery. Seller Phase 1 closeout stays separate.

## 2026-12-20 — Source-bound security session validation and revocation

[ADR 0057](architecture/decisions/0057-source-bound-security-sessions.md) adds an unregistered disposable adapter for owner-seeded security sessions. Validation requires current dependencies under shared root locks. Exact local revocation remains possible after withdrawal and advances the session epoch once. No token retrieval, session issuance, lifecycle mutation, broker, BFF, worker or managed activation is included.

Release build passed with zero warnings and errors. All 620 deterministic tests and 79 disposable PostgreSQL cases passed without skips. The session gate covered 16 cases including both observed withdrawal orders, rollback, concurrent revocation, authority loss, expiry and credential fences. Regressions covered lifecycle projections (14), review persistence (12), private lifecycle (19) and staged cutover (18). All owned databases were removed. No provider, browser or shared environment was used.

Next recommended slice is disposable source-bound security session issuance with withdrawal-order tests. Seller Phase 1 closeout remains separate.

## 2026-12-20 — Source-bound security lifecycle projections

[ADR 0056](architecture/decisions/0056-source-bound-lifecycle-reads.md) adds an unregistered SELECT-only adapter for lifecycle context, confirmation and known original receipts. It rechecks session, scope, authority, admission provenance and applicable participants in a fresh snapshot. Generated history is seeded before quarantine. Mutation, broker, BFF and worker paths stay fenced and managed scopes remain off.

Release build passed without warnings or errors. Passed 620 deterministic tests and 138 disposable PostgreSQL cases across lifecycle projections (14), cutover (18), completions (20), decisions (25), review persistence (12), lifecycle (19), security API (20) and security web (10). Owned fixtures were removed. Initial fixture failures required retiring the additional source roles and capping synthetic MFA lifetime at source expiry. A parallel decision regression run reported SQLSTATE 40P01 during lock observation and teardown. All 25 passed in isolation without changing the gate. Parallel timing remains a test risk.

No genuine provider, browser or runtime dispatch of this adapter was exercised. Next recommended work is disposable source-bound security session validation and revocation under withdrawal. Seller Phase 1 closeout remains separate.

## 2026-12-20 — Source-bound decisions with independent actor/completer dependencies

[ADR 0055](architecture/decisions/0055-source-bound-decisions.md) delivers the requested unregistered disposable decision adapter/profile. It holds the shared admission budget and one canonical union of applicable actor/completer dependency locks before existing business locks and through commit/rollback. Approval requires an exact source-bound completion and distinct current independent participants. Replay and SELECT-only original receipts retain encrypted actor/completer/admission/completion pins, current authority/conflict/source checks and the fresh final read snapshot. Every managed read probe enforces both participants for source-format-one decision receipts. Actor-only decisions bind no unrelated completer. Additional deferred invoker obligations reject raw operations missing source-bound receipts; existing status/revision/audit constraints, immutable history and off-state fences remain.

Executed locally: **25 new PostgreSQL cases**, including both participants and observed withdrawal-first/decision-first queues, all five transition edges, exact concurrent replay, encrypted original bindings, source/authority loss, expiry after waits, rollback/retry, timeout/cancellation, raw operation/status denial, overgrant/read loss and migration/history protection. **All 254 PostgreSQL cases pass** (25 new plus all 229 existing regressions), zero skips with owned cleanup. **620 deterministic .NET cases**, **eight Node provider-contract tests**, Release solution build with zero warnings/errors and EF model consistency pass. The **nine-phase genuine generated Keycloak/TLS/Kestrel/PostgreSQL source/cutover regression and separate owned cleanup** pass again (Keycloak 26.4.7, PostgreSQL 17.7, Chromium 159.0.8154.6). That gate validates retained source-only provider/fence behavior, not new decision adapter dispatch. CI registers the new database gate; hosted execution is not claimed. The [runbook](deployment/source-bound-decisions.md) records corrected reason-sequence/fact/count and narrow-role assertion attempts separately from final evidence.

DEP-03 now has a guarded unregistered SQL validation adapter alongside prior completion/read/source fixtures. No public API/BFF/controller/client/worker or shared resource was enabled; other nonparticipating paths remain fenced and all managed scopes remain off. Coarse schema admission coordination is not a production throughput gate; real source/consent/reviewer approval, genuine decision workflows, full SAI/LBI/VRI/deployment DEP and external recovery/restore/operator acceptance remain open. Phase 1 Seller P1-C1/C2 evidence remains pinned and P1-C3 awaits owner closeout. Next recommended bounded request: source-bound security lifecycle read/confirmation and known-operation receipt projections in disposable resources, retaining mutation/broker/BFF/worker fences and off scopes.

## 2026-12-20 — Source-bound completion writes, replay and receipts

[ADR 0054](architecture/decisions/0054-source-bound-completions.md) delivers the requested unregistered disposable completion adapter/profile. Shared admission-budget and canonically ordered dependency locks precede business locks and survive commit/rollback. Current source/actor/authority/case/revision/reference checks precede new writes and original replay. Original operation-bound source pins are encrypted in the immutable receipt and audit; format-zero historical completions cannot be adopted. A deferred invoker obligation rejects raw managed completion commits without their source-bound receipt. SELECT-only receipt reads require current sources and exact original pins through the fresh final snapshot. Generic legacy receipts reject managed profiles.

Executed locally: **20 new PostgreSQL cases**, including actual observed withdrawal-first/completion-first waits, exact concurrent replay, encrypted original pins, consent/source-generation denial, rollback/exact retry, expiry/revocation after waits, timeout/cancellation, privilege overgrant/read loss, raw missing-receipt commit rejection and empty/populated migration guards. **All 229 PostgreSQL cases pass** (20 new plus all 209 existing regressions), zero skips with owned cleanup. **620 deterministic .NET cases**, **eight Node source-provider contracts**, Release solution build with zero warnings/errors and EF model consistency pass. The existing **nine-phase genuine generated Keycloak/TLS/Kestrel/PostgreSQL cutover regression and separate owned cleanup** also pass (Keycloak 26.4.7, PostgreSQL 17.7, Chromium 159.0.8154.6). That genuine gate validates the retained source-only fences; it does not dispatch the new completion adapter. The new database CI command is registered; hosted success is not claimed. Corrected command/envelope/DTO/raw-json/source-approval and older downgrade-test attempts are recorded in the [runbook](deployment/source-bound-completions.md), separately from final passes.

DEP-02 now has a guarded unregistered SQL validation adapter while its API/BFF host remains absent. All other nonparticipating profiles/paths remain fenced, all managed scopes remain off and no shared database/provider/client/source changes were made. The admission-budget lock is conservative and schema-wide; no production throughput, genuine completion API/BFF, real enrollment/consent, full SAI/LBI/VRI/deployment DEP or external recovery acceptance follows. Phase 1 Seller P1-C1/C2 evidence remains pinned and P1-C3 awaits owner closeout. Next recommended bounded request: source-bound decision writes/replay/receipts with current independent actor/completer dependency locking and both withdrawal orderings/rollback in disposable resources; retain other fences and keep managed scopes off.

## 2026-12-20 — S4 disposable staged dependency guarding and cutover

[ADR 0053](architecture/decisions/0053-staged-source-cutover.md) delivers the requested **fence-first staging slice**, with immutable off-state/participant/coverage storage, serialized owner-only schema quarantine and exact old-role revocation/connection draining. The unregistered SELECT-only read probe checks current actor/completer source dependencies, normalized authenticated roots/latest source events and existing authority/case/policy bindings before contexts or original receipts. It discards the initial projection and reauthorizes from a fresh final transaction snapshot. A withdrawal committed before that snapshot denies private output. Existing strict source-purpose admission/deny-only withdrawal remains guarded.

In the generated source-only stack all DEP-01–15 paths have explicit guarded/fenced dispositions: review/private session/broker/outbox, legacy and trusted source-reader/materializer profiles retire; nonparticipating BFF/worker/recovery hosts remain absent and representative read/write routes deny. **Every managed scope remains off**, including after complete observations. Coverage records are private owner observations, not an activation attestation or proof about omitted external hosts. Database constraints, no activation API, populated downgrade rejection and retained recovery fences prevent accidental enablement. No shared resources or Phase 1 Seller scope changed.

Executed locally: **620 deterministic .NET cases** (five new), **209 PostgreSQL cases** (18 new staged-cutover plus all 191 existing regressions), zero skips and owned cleanup; **eight Node provider-contract cases**; **all nine genuine Keycloak/TLS/Kestrel/PostgreSQL cutover phases and separate owned cleanup**. Observed Keycloak 26.4.7, PostgreSQL 17.7, Chromium 159.0.8154.6. Final Release solution build: zero warnings/errors; EF model consistency passes. CI invokes the new PostgreSQL gate and genuine `--cutover` mode; hosted execution is not claimed. The [runbook](deployment/staged-source-cutover.md) records corrected token/route/decryption/concurrency/stale-host attempts and their failed runs separately from final passes.

Limitations: this is a dedicated disposable schema quarantine, not shared-tenant rollout, active BFF cache eviction, full managed write/replay integration, distributed external quiescence or provider recovery. Full SAI/LBI/VRI and real deployment DEP acceptance remain open. P1-C1/C2 remain pinned to their existing Seller evidence; P1-C3 awaits owner closeout. Next recommended bounded request: source-bound completion-write/replay/receipt integration under canonical dependency locking, with both withdrawal orderings and audit rollback tests; retain all other fences and keep scopes off.

## Genuine source-provider human MFA and service credentials — Admin workstream, 2026-12-20

Delivered [ADR 0052](architecture/decisions/0052-genuine-source-provider-acquisition.md) and the [runbook](deployment/genuine-source-provider-acquisition.md). Four fresh owned Keycloak realms provide independent issuer/key/client/audience/role/mTLS profiles. Operator, candidate and incident each complete actual password/TOTP/browser PKCE/nonce/state ceremonies; lower assurance/wrong OTP and code replay deny. A dedicated Source service account acquires only client credentials; wrong secret, password grants and human service grants deny. Original real tokens are verified using scoped authenticated discovery/JWKS by Node and independently by the .NET fixture; provider mode cannot mint/modify tokens. No shared provider/client/source configuration changes.

A separate explicit provider-issued profile retains exact signature/type/purpose/client/grant/certificate/role/time checks while accepting only the approved scope/resource-role shape and bounded opaque provider references. Full `jti` bytes remain bound; a versioned issuer/purpose/kind/reference mapping supplies local session UUIDs without case/prefix normalization. Fresh browser sessions/repeated service tokens cannot adopt authority or recovery. The fixture profile remains separate and unchanged. No migrations or new runtime enrollment/session-grant API were added.

Executed locally: **all eight genuine Keycloak/TLS/Kestrel/PostgreSQL phases pass**, including real credential acquisition, scoped trust/certificate/ID/tampered/cross-purpose denial, one-shot admission/exact replay, fresh provider session/token and actual reader-privilege denial, owner session revocation, incident audit rollback/exact retry/replay and candidate consent/source-generation self-denial. Eight-phase completion is distinct from **owned cleanup**, which also passes. Observed versions: Keycloak **26.4.7**, PostgreSQL fixture **17.7**, Chromium **159.0.8154.6**. **615 deterministic .NET cases** (23 new), **eight new Node provider-contract cases**, Release solution build with zero warnings/errors and EF model consistency pass. All **191 existing PostgreSQL regressions** pass again (source service 20, acquisition 20, persistence 31, review 12, v2 10, lifecycle 19, security API 20, candidate 10, security web 10, v2 API 23, legacy Admin 8, verification 8), zero skips and owned cleanup. The eight genuine phases are additional evidence, not additional xUnit cases. An independent hosted source-provider job is registered; hosted success is not inferred.

Corrected attempts: OpenSSL peer common names and provider realm storage IDs initially exceeded length limits and were shortened with regressions. An initial provider-ID parser assumed local GUID syntax; bounded opaque provider IDs now map exactly without rewriting tokens or broadening the fixture profile. The standalone source API fixture needed an explicit content root to start; the corrected harness completes. Initial xUnit analyzer violations were fixed without suppressions. Failure diagnostics contain only fixed stage/purpose/status/file-line categories. None of the failed attempts is counted as passing evidence.

The signed provider `cnf` is an exact private-client mapping plus API mTLS possession check, not a dynamically certificate-authenticated RFC 8705 provider endpoint. Private source/human mappings, session/permit bootstrap and synthetic identity/consent assertions remain fixture-owner artifacts. Three committed deny-only manifests stay RecoveryBlocked and unrelated business snapshots stay unchanged. This closes the requested genuine credential-acquisition gate, not any full SAI/LBI/VRI/DEP matrix. Next recommended request: S4 staged all-path guarding/cutover in disposable resources with every applicable path guarded or fenced before activation. Real identity/source suitability, informed consent/BFF BindIdentity, external consumers/acknowledgment/quiescence, key/retention/restore/incident governance and owner activation remain open. Phase 1's approved Seller boundary/P1-C3 are unchanged.

## Authenticated source admission and deny-only withdrawal service — Admin workstream, 2026-12-20

Delivered the requested generated service portion of S3 under [ADR 0051](architecture/decisions/0051-authenticated-source-admission-withdrawal-service.md) and the [runbook](deployment/authenticated-source-service.md). A separate default-off `SourceTesting` host registers only five exact private POST commands and mTLS liveness, with no Seller/other Admin/BFF/worker routes. Four independent issuer/key/client/audience/certificate profiles verify actual RS256 signatures, exact purpose/role/MFA or service grant, certificate confirmation, finite token/session times and closed unambiguous claims. No discovery/key URL is fetched; no shared provider/client/source configuration changes.

An additive encrypted immutable session-grant table and SELECT-only Authentication role establish owner-provisioned exact caller/human/session, scopes and known acquisition/withdrawal references. Only owner denial can advance session revocation; runtime cannot mint/expand/reset grants. Strict service adapters resolve immutable operator/incident dependencies before canonically locking all roots, then lock/recheck current session/purpose/scopes/expiry/dependency heads after waits. Network calls hold no database/root/session locks. Admission uses only saved verified acquisition; withdrawal derives caller dependencies server-side, requires explicit confirmation and preserves atomic tombstone/audit/receipt/recovery-blocked manifests. Candidate/source self-denial returns the initial receipt and loses ordinary replay; independent incident replay stays exact behind current authority.

Executed: **20 new owned Kestrel mTLS/JWT/PostgreSQL cases pass, zero skips**, covering four purposes, scope/generation/root restrictions, exact incident replay/conflict, mapped candidate withdrawal after consent expiry with fresh authentication, post-wait session revocation and token expiry, actor dependency loss, revocation during HTTP, audit rollback/retry, no-certificate/purpose borrowing, raw-route/closed-body/privacy/rate checks, unsafe startup/privileges and empty/populated session migration/history. **592 deterministic .NET tests pass, zero skips** (19 new); Release solution build has zero warnings/errors and EF reports no pending model changes. All **171 existing PostgreSQL cases** pass again (source acquisition 20, source persistence 31, review 12, v2 10, lifecycle 19, security API 20, candidate 10, security web 10, v2 API 23, legacy Admin 8, verification 8), for **191 total** with owned cleanup. CI invokes the new source-service gate; hosted success is not inferred.

Corrected attempts: an unused fixture override field first failed warnings-as-errors and became a property. Initial 16-case service runs exposed repeated verification reusing a cached provider backed by a disposed per-request RSA key; per-key provider caching is disabled, repeated valid verification is regression-tested, and the complete 16-case gate then passed. The final expanded 20-case gate also passes with every negative/exact-effect assertion retained. No failed attempt is counted as passing evidence.

MFA assurance claims are fixture-signed, not a genuine Keycloak/browser credential ceremony. Source/human suitability, session-grant/permit bootstrap, informed consent and real authority enrollment remain owner artifacts. This completes only the requested generated service boundary. Next recommended request: genuine generated Keycloak operator/candidate/incident MFA and source-service credential acquisition for this isolated profile. Every full SAI/LBI/VRI/DEP matrix, all-path/legacy cutover, BFF BindIdentity, provider/session consumers/acknowledgment/quiescence, restore/retention/custody and activation stay open. Phase 1's approved Seller boundary and P1-C3 owner closeout remain unchanged.

## Generated source acquisition and provenance — Admin workstream, 2026-12-20

Delivered the unregistered S3 acquisition portion under [ADR 0050](architecture/decisions/0050-generated-source-acquisition-provenance.md) and the [runbook](deployment/generated-source-acquisition.md). Independent generated Kestrel sources use distinct RS256 signing keys and private mTLS identities. Exact source-only type/key/service/recipient, canonical closed bounded schemas, nonce/request/target/source and reviewer generations, policy/consent/identity digests and finite original times are verified. Arbitrary endpoints/metadata, redirects, human tokens and key fallback are refused. No provider/client configuration or API/BFF/DI registration changes.

Two additive immutable private tables and a separate narrow Acquisition role retain owner-selected session-bound requests and encrypted verified fact/provenance pairs. Budgets retain at most 100 requests/schema and 20/source generation, without eviction. Network I/O spans no database transaction/root locks. Settlement reacquires current source/credential guards and rechecks owner permit/policy/expiry/S1; verified acquisition/evidence commit atomically. Admission reloads the exact persisted pair under its existing locks, with one consumption/audit/receipt. Old trusted S2 fixtures cannot enter the acquired-admission method. Current source withdrawal denies acquisition and original admission replay; no late source response can resurrect authority.

Executed locally: **20 new generated-source mTLS/network/PostgreSQL cases pass, zero skips**, covering independent transport/signature failures, purpose/key/metadata/nonce/target/policy/consent/size denial, exact concurrent preparation/settlement, adapter reconstruction, source withdrawal during paused HTTP, cancellation/exact retry, actual post-wait expiry, evidence/admission audit rollback, immutable provenance/budgets, narrow roles/overgrant/loss and empty/populated migration behavior. **31 existing source persistence cases** pass. Release solution build passes with zero warnings/errors; **573 deterministic .NET tests pass, zero skips**, including 22 new canonical/signature/profile cases. EF model consistency passes. The source CI job registers the acquisition gate; hosted results are not inferred.

Final PostgreSQL regression evidence: all **120 pre-existing cases** pass (review 12, v2 10, lifecycle 19, security API 20, candidate 10, security web 10, v2 API 23, legacy Admin 8, verification 8), plus 31 source and 20 acquisition cases, for **171 total**, zero skips and owned cleanup. V2/candidate were rerun as complete sequential gates; lifecycle/security web also ran sequentially.

Corrected attempts are explicit: EF startup-project selection initially lacked Design; the existing infrastructure design-time factory generated the migration. Initial signature positives caught fixture-only JsonElement/canonical encoding mismatch, fixed with strongly typed serialization. The initial 18-case network run passed 17 cases but failed retry after a signed wrong-nonce identity reached consent; immediate identity/request validation fixed the boundary and the expanded 20-case gate passed. Parallel existing v2/candidate runs each failed one fixture-initialization case while creating generated review roles; these are not counted as passes or assigned an unverified cause. Their final complete sequential gates pass without assertion changes.

Stored verification receipts contain typed facts and key/service/certificate/signing-input/signature digests, never raw compact tokens, keys, evidence or consent text. Digests are traceability, not an independently re-verifiable original signature archive. Operator/session, bootstrap and real human consent suitability remain owner/private-port facts; no new operator JWT/MFA ceremony is claimed. This completes the requested acquisition portion, not full S3 or any full SAI/LBI/VRI/DEP row. Next recommended request: isolated authenticated admission/deny-only withdrawal service boundary. S4 all-path guards/legacy cutover, S5 genuine consent/browser and S6 external/restore/operator gates remain separate; security BFF BindIdentity stays unavailable. Phase 1 Seller acceptance and P1-C3 remain unchanged.

## Disposable source admission/dependency/withdrawal persistence — Admin workstream, 2026-12-19

Delivered unregistered S2 under [ADR 0049](architecture/decisions/0049-disposable-source-admission-persistence.md) and the [runbook](deployment/source-admission-persistence.md). Thirteen additive private tables store encrypted owner trust/acquisitions, normalized guards, exact source operation/assertion/head/admission/dependency history, audit/receipts, immutable cohort members and CAS materialization. Five independent narrow source roles are validated before calls; runtime cannot seed trust, mutate business/reviewer state, erase history, use DDL or invoke owner functions. No source API/BFF/DI registration is added.

Admission re-evaluates S1 using locked current facts, exact actor/acquisition session and policy, appends immutable event versions and commits one-shot consumption/guards/links/audit/receipt together. Symmetric shared-UUID fences reject source versus existing review/legacy operation reuse without changing v2 formats. Withdrawal exclusively locks its root, checks scoped current credentials/caller dependencies and cohort selection, and commits a parented monotonic tombstone/epoch, audit/receipt and durable recovery-blocked manifest atomically. Deferred database checks reject missing obligations, unparented state changes and cursor/child history mismatch. The SELECT-only isolated reader observes denial before fanout and rejects superseded source-event eligibility. Sixteen-item CAS batches resume without clearing recovery or claiming provider/session success. A 128-retained-admission fixture budget preserves full-cohort withdrawability; no uncertain/history eviction occurs.

Executed locally: **31 new owned PostgreSQL source cases pass, zero skips**, including real queued lock-order outcomes, post-wait expiry, timeouts/cancellation, concurrent exact and competing-operation replay, newer source-event history, rollback at audit/receipt/manifest/materialization, nineteen-member multi-batch progress and 128-admission capacity/withdrawal, raw parent/CAS tampering, private-key/role/overgrant loss, two-way family fences and empty/populated migration tests. Existing **120 PostgreSQL regression cases** also pass (review 12, v2 persistence 10, lifecycle 19, security API 20, candidate 10, security web 10, v2 API 23, legacy Admin 8, verification 8), for **151 total** with owned cleanup. Release solution build, **551 deterministic .NET** tests and EF model consistency pass. The independent hosted `source-persistence` gate is registered; hosted success is not claimed.

Review corrections: consolidated the new undelivered migration before delivery; added deferred root-operation and child-materialization parent checks; checked current authority for manifest preview; normalized event-head envelopes; enforced fixture admission capacity before it could exceed withdrawable cohorts. An initial multi-batch fixture included the proposer's synthetic human as a target; the corrected independent fixtures passed. One capacity stress attempt failed during fixture seeding without a fixed diagnostic cause; the subsequent fresh final 31-case gate passed without weakening assertions. Earlier compile/test attempts are not successful evidence.

Source service identity, signatures, approved provenance/consent and incident permits remain trusted owner fixtures. The new dependency reader has a coherent database snapshot authorization point, not an implemented final HTTP/BFF guard. No existing DEP authorization path/legacy cutover, real source/person/consent collection, provider/session consumer/acknowledgment/quiescence or operational restore/activation gate is closed. All full SAI/LBI/VRI/operator rows remain open. Phase 1 Seller acceptance and pending P1-C3 owner closeout remain fixed.

Next recommended request: S3 isolated private source identity/consent admission and withdrawal acquisition using generated independent service identities, pinned mTLS and actual source signature/recipient/nonce verification against the owned stack. S4 all-path runtime integration and S5/S6 genuine workflow/external/operational gates remain separately requested work.

## Offline source enrollment/admission, dependency guards and withdrawal proposals — Admin workstream, 2026-12-19

Delivered S1 under [ADR 0048](architecture/decisions/0048-offline-source-admission-withdrawal.md) and the [offline runbook](deployment/offline-source-admission-withdrawal.md). A separate unregistered application namespace validates external source/bootstrap ceilings and independent human/service identities, exact identity/consent/nonce/policy/action bindings, independent source versus reviewer generations, earliest deadlines and source-event version/replay comparisons. Admission returns immutable facts plus one-shot/event-reservation/audit obligations. The bounded dependency guard checks all supplied participant roots, epochs/revisions/digests, target/use, expiry and graph closure/cycles; missing/unavailable or extended-horizon snapshots never become eligibility.

Withdrawal returns a tentative root tombstone/receipt plus seven mandatory transaction obligations, with no external success or mutation. It validates current source credentials, candidate-owned consent or current scoped incident dependencies, exact cohort/revision/epoch/cutoff/reason/event/operation and overflow boundaries. Replay cannot rebase historical metadata, reconsume acquisition or bypass current source/consent authority. A consumed original acquisition may be read back after its short request deadline while original admitted facts/current guards remain eligible. No existing runtime source pin, role mask, v2 canonical digest, API/BFF registration, database model or Seller state is changed.

Executed locally: full Release solution build zero warnings/errors; **551 deterministic .NET tests passed, zero skips**, including **93 new synthetic cases**. EF reports no pending model changes. Tests cover bootstrap/self-human/provenance restrictions, independent generations, bad purpose/service/nonce/policy/consent/time/bounds, source event ordering, dependent participant epochs, malformed/cyclic/disconnected/duplicate graphs, exact and tampered historical replay, source/candidate/incident withdrawal, scope/credential loss, Int64 and culture/UTC/order stability, immutable inputs and redacted diagnostics. Review tightened immutable admission horizons and full original-snapshot comparison, required current service credential roots and separated exact consumed replay from fresh acquisition expiry.

All inputs remain trusted typed facts, not signatures or actual approved sources. S1 does not enforce HTTP/body parsing, actual source-event uniqueness, transaction/locking/audit/tombstone/manifest writes, all-path participant discovery, BFF denial, real withdrawal or provider acknowledgment. No PostgreSQL/provider/browser/network tests were run or claimed for this offline slice. Pure portions are mapped in the [SAI plan](testing/identity-source-consent-invalidation.md); every full SAI/LBI/VRI/operator row remains open. Phase 1's pinned Seller acceptance and pending P1-C3 owner closeout are unchanged.

Next recommended request: unregistered disposable source/consent/admission/dependency/tombstone/audit/receipt/manifest PostgreSQL persistence with exact event/operation reservations, coordinated locks, bounded fanout and concurrency/rollback/migration/runtime-privilege tests (S2). Shared migration/source/client changes, acquisition, all-path cutover, real workflow and external consumer/operational gates remain separate.

## Reviewed source/consent admission and audited withdrawal contracts — Admin workstream, 2026-12-18

Delivered design-only [ADR 0047](architecture/decisions/0047-reviewed-source-consent-admission-withdrawal.md), the [security contract](security/identity-source-consent-admission.md), [28 planned SAI cases and 15-path inventory](testing/identity-source-consent-invalidation.md) and [delivery/operator gates](deployment/identity-source-consent-admission.md). These specify independent source bootstrap/provenance, distinct identity/consent/operation-MFA/operator authority, exact source versus target generations, versioned admission/consent epochs, bounded private assertion acquisition, immutable audited withdrawal/tombstone/manifests and current dependency checks before new use, original receipt/replay and session restoration. Read/write linearization, dependent completer/proposer/reviewer invalidation, source-wide fanout, legacy/direct-adapter fencing, shared-subject containment and monotonic recovery/restore are explicit.

Code review confirms the gap: current target source pins constrain lifecycle/proof eligibility, but Active authority, business reads/replay, dependent participants, BFF restoration and legacy paths do not all consult a separately admitted current source/consent guard. The existing candidate consent digest is not independent admission-policy provenance. No generated fixture toggle or previous MFA/BFF pass closes that gap. All SAI cases are Planned; existing full LBI/VRI/operator rows remain open. The path inventory requires each future participating path to be guarded or demonstrably fenced/drained/disabled, with old credentials and original history included.

Validation for this slice is documentation/source-reference, local-link, ID/mapping, scope, whitespace and credential review only. No runtime code/configuration/schema, provider/client/database mutation, actual source/person/consent collection or withdrawal is delivered; no new build, deterministic, PostgreSQL, provider/browser, invalidation or external-postcondition pass is claimed. ADR 0046's recorded results remain historical foundation evidence. Phase 1 P1-C1/P1-C2 stay complete at their pinned Seller source; P1-C3 still awaits owner acceptance.

Executed documentation checks: 248 local references across 12 changed Markdown files resolve; 28 SAI and 15 DEP primary rows are unique/sequential; all 24 existing LBI and 20 VRI row texts remain unchanged against the prior commit. Documentation-only scope and staged whitespace/credential checks pass. These checks validate the plan, not runtime invalidation.

Next recommended implementation boundary: pure offline source enrollment/identity/consent admission, dependency-epoch guard and audited withdrawal proposal contracts with deterministic synthetic tests (S1). Persistence, private signature acquisition, all-path runtime integration/cutover, genuine workflow and external acknowledgment/quiescence/operational activation remain separate later gates.

## Isolated security confirmation and lifecycle BFF — Admin workstream, 2026-12-18

Delivered [ADR 0046](architecture/decisions/0046-isolated-security-confirmation-lifecycle-bff.md) and the [security workspace runbook](deployment/isolated-security-lifecycle-bff.md). The separate default-off `apps/security-web` has independent generated client credentials, cookie/CSRF purpose and encrypted PostgreSQL login/session/intent storage. A narrow private mTLS state service independently verifies actual security JWTs and current database authority/session pins. Confirmation remains SELECT-only and exposes only fixed generated aliases, exact enrollment/generation/revision/authority binding and sorted capability codes. Three exact lifecycle GET forms and one transition POST are allowed; no identity binding, arbitrary proxy, subject/scope input or browser proof reference input is added.

Deliberate preparation captures immutable confirmation and canonical operation semantics. Candidate challenge creation, consent/MFA callback, private proof derivation/replacement and unchecked final confirmation remain separate actions. Callbacks never dispatch. CAS prevents concurrent intent updates; sending state precedes I/O; unknown/conflicting results preserve the original operation and use receipt-first explicit recovery without rebasing. Current authority loss ends access; an unavailable dependency does not imply noncommit. A self-denial receipt is visible only in its confirmed POST response. A fresh authorized session may read its actor's known original receipt but cannot adopt/retry an earlier session's intent. Local revocation is acknowledged before logout cookie clearing; genuine provider logout is separately exercised.

Executed locally: full Release solution and owned host builds pass with zero warnings/errors; EF reports no pending model changes; **458 deterministic .NET**, **120 owned PostgreSQL** cases (10 new security web plus 110 regressions), **10 security web**, **45 Seller web/fixture** and **37 business Review web** Node tests pass, zero skips. The production security BFF gate passes **four genuine security prerequisite phases and nine BFF phases**, including actual operator/candidate MFA, independent review, proof replacement, privacy, restart, missing-receipt conflict, committed-response loss with receipt-first recovery and no duplicate send, dependency/current-grant loss, revocation/self-denial, actual provider logout, fresh-session original receipt read and denial of the old session-bound intent. Keycloak 26.4.7, PostgreSQL 17.7 and Chromium 159.0.8154.6; owned process/container/certificate/private artifact cleanup is confirmed. The separate hosted `security-lifecycle-bff` job is registered; a hosted pass is not claimed.

Independent existing network modes also passed again: eight default security phases, nine candidate/security phases (including real nonce/target denials) and seven business read-only phases. Each confirmed owned cleanup. The privacy fixture matches complete JWT structure rather than a three-character sequence that can occur randomly in ciphertext.

Corrections: fixed two new test fixtures (JSON node ownership and preexisting session-secret count), normalized the private broker's loopback fixture address to the app's strict localhost profile, used the design-enabled Infrastructure project for the EF command and reran Seller fixture tests with the required temporary junction/certificate permissions. Failed attempts are not counted as successful evidence. No dependency version or existing acceptance assertion was weakened.

Real identity-source admission/withdrawal, human/consent-policy provenance, invalidation across every authorization path, business-input supplier, external provider/session consumers, distributed acknowledgment/quiescence and operational key/retention/restore remain open in Admin. Initial BindIdentity and source/human roots are fixtures. Proof-acquisition uncertainty cannot silently repeat; linked candidate requests are withdrawn on the candidate surface. No shared migration/realm/client activation, real enrollment/approval or publication is included. All full LBI/VRI/operator rows remain open. Phase 1 P1-C1/P1-C2 stay complete at their pinned Seller source; P1-C3 still awaits owner acceptance.

Next recommended Admin request: reviewed independently sourced identity/consent admission and audited withdrawal contracts with explicit all-path invalidation acceptance; keep external consumer/acknowledgment/quiescence and real activation gates separate. This does not add a Phase 1 exit criterion.

## Consolidated Seller acceptance passed — 2026-12-18

[P1-C2 evidence](PHASE_1_ACCEPTANCE.md) is complete at source a192992 / [run 50204747601](https://github.com/nexaconnect12-lab/merchora-platform/actions/runs/50204747601). All seven required Seller jobs passed: build/web, live security, Android builds, iOS build/storage, Android native read-only + full setup, iOS read-only and iOS real-backend full setup. Android native retry logged one successful test for each scenario with zero failures/skips; native job cleanup succeeded. Full iOS setup explicitly confirmed real API/PostgreSQL, isolation/conflict, secure restoration and provider logout; iOS retry/storage cleanup succeeded. Initial failed attempts and temporary GitHub retry refusal remain recorded; no assertion was weakened.

The unrelated Admin job remains failed at PostgreSQL full-stack operational validation (fixed category fixture-operation) in that baseline workflow and is tracked separately; the whole workflow is not described as green. No physical-device/signing/release pass or real verification/publication follows. Under the approved plan, P1-C1/P1-C2 are complete and P1-C3 awaits owner acceptance of the final report. Later Admin broker work has its own local/hosted evidence and cannot extend the fixed Phase 1 checklist.

## Isolated candidate MFA attestation-broker acquisition — Admin workstream, 2026-12-18

Delivered [ADR 0045](architecture/decisions/0045-isolated-candidate-mfa-broker-acquisition.md) and the [broker runbook](deployment/isolated-candidate-mfa-broker.md) after adbd55e. A separate default-off generated host has a browser consent/callback TLS listener and a pinned mTLS/security-JWT/current-session private listener. It creates an immutable operation-bound challenge, requires deliberate action-specific consent/Origin/CSRF, performs server-held S256/state/nonce/full-MFA code exchange and independently verifies access/ID signatures, purposes, subjects, sessions and times. Candidate login needs no API role or active grant and never dispatches a lifecycle action.

Encrypted PostgreSQL state uses a distinct session-purpose key; lifecycle-consumable roots/steps use the proof-purpose key. The new BrokerAcquisitionV2 profile cannot read session secrets/audit/business tables, change grants/status or write lifecycle ledgers. Callbacks atomically record a candidate session/root; a separate current-authorized private call derives/replaces one bound step. Canonical operation semantics stay unchanged. Withdrawal revokes only the bound candidate session/root and unused steps, including after consumption, while retaining consumed provenance/receipts. Existing schema is reused; provisioning remains fixture-owner-only.

Executed locally: Release solution build zero warnings/errors; EF reports no pending changes; **455 deterministic .NET** tests (25 new signed/profile cases), **110 owned PostgreSQL** cases (10 new broker + 100 regressions), **44 Seller web/fixture Node** tests and **nine genuine candidate/security network phases** passed with owned cleanup. Genuine candidate mode uses an independent candidate client secret and no fixture-created candidate session/MFA root. It proves real wrong-nonce and wrong-target denial, deliberate consent, wrong OTP, callback replay/no-dispatch, source/operator/session binding, exact private derivation/replacement and separate lifecycle consumption. Keycloak 26.4.7, PostgreSQL 17.7, Chromium 159.0.8154.6. Independent default-security mode passed eight phases and read-only mode passed seven; each reported owned cleanup. The new separate hosted candidate-attestation job is registered; registration does not claim a hosted pass.

Corrections: evaluate issued references against unchanged canonical semantics; use canonical nonce fixtures; scope TLS for ad hoc browser test requests; tamper actual redirects when testing nonce rejection; use same-origin referrer policy for native consent form Origin and no-referrer for callbacks; separate state/proof keys and action CSRF. An attempted Windows rebuild overlapped an owned running host and hit assembly locks; the subsequent sequential build passed after shutdown. No failed run is counted as successful evidence.

Source/human/consent-policy roots, identity BindIdentity and operator local-session acquisition remain fixtures. Real identity-source admission/withdrawal across all authorization paths, security BFF/informed confirmation, business-input supplier, provider/session consumers, distributed acknowledgment/quiescence, operational key/retention/restore and real activation remain unproved. All full LBI/VRI/operator cases remain open **in Admin**, independently of Phase 1. No shared realm/client/database change, dependency, actual human approval, provider logout or publication is included.

Next Admin request: isolated security confirmation projection and deliberate lifecycle BFF intents using the broker with independent sessions/keys, explicit confirmation and original-operation recovery. Phase 1 continues only its approved Seller acceptance/closeout checklist.

## Approved Phase 1 boundary and consolidated Seller acceptance — 2026-12-18

The owner explicitly approved the [development-foundation boundary](PHASE_1_EXIT_REVIEW.md). P1-C1 is complete; [P1-C2 execution](PHASE_1_ACCEPTANCE.md) is in progress against source a192992 / Foundation CI run 50204747601. Build/web/live-security, Android builds, iOS build/storage and full native iOS setup passed. The initially failed iOS read-only gate passed its targeted retry. The Android native setup job initially failed; its targeted retry was accepted after GitHub temporarily blocked simultaneous reruns. No pass or Phase 1 closeout is claimed while it remains unresolved.

Identity readiness, full Admin/lifecycle completion and physical-device/signing/release work are separate. The separately requested candidate MFA broker belongs to Admin and cannot add a Phase 1 exit criterion. No shared activation or publication is authorized. Earlier pending-approval entries are historical.

## Phase 1 exit review and fixed completion proposal — 2026-12-18

Completed the [exit review](PHASE_1_EXIT_REVIEW.md) against d6b5421. Original shared-account/Seller/tenant/store/owner-isolation/dashboard/web/mobile development capabilities have recorded delivery evidence. No single measurable phase-exit checklist existed; later Admin/lifecycle and device/operational gates kept the phase open. Identity registration/email/recovery and Google/Apple requirements also lack complete executed readiness evidence; template flags are not proof.

Recommended, pending owner approval: bound Phase 1 to the Seller development foundation; retain identity readiness, physical-device/release and full Administration lifecycle/operational completion as explicit separate workstreams. Finish in three milestones: approve scope, run consolidated Seller acceptance at an applicable recorded source and fix only checklist defects, then obtain acceptance and close out to Phase 2. This is not an approved deferral or a claim of Phase 1 completion. The review lists the larger remaining packages if the current expanded Admin boundary is retained.

Documentation-only review: relevant agreement/roadmap/status/runbooks/identity templates/risks/VRI/LBI contracts reviewed; Markdown links/anchors, whitespace, intended scope and credential patterns checked. No application build, database/provider/browser/native/physical-device test or activation was run or claimed for this review. Earlier implementation evidence stays historical. Next action is the owner boundary decision, rather than automatic candidate-broker implementation.

## Genuine generated security operator MFA and private lifecycle validation — 2026-12-18

Delivered [ADR 0044](architecture/decisions/0044-genuine-v2-security-operator-validation.md) and its [runbook](deployment/genuine-v2-security-operator-validation.md) atop dd9c72a. An optional generated realm profile supplies independent security operators with exactly management/review/denial roles, preserving the existing read-only fixture. Genuine password/TOTP/S256/state/nonce/access-ID verification and code replay denial feed real security bearer tokens to the private API over scoped pinned mTLS. The API itself fetches genuine allowlisted discovery/JWKS with process-scoped CA trust; genuine fixture mode cannot mint replacement tokens or install static signing metadata. Local pins are explicitly owner-provisioned from independently verified generated session metadata; no BFF/session acquisition is implied.

All six actions, independent peer Review, concurrent exact replay, changed-binding conflict, original-actor receipt isolation, replay after action-grant loss, dropped committed response recovery, current authority/SELECT privilege loss and self-denial pass. A fresh genuine provider sid cannot reuse the previous local binding. Candidate/business/completer/legacy/public/ID/forged tokens and missing/borrowed sessions deny. External expected counts prove exactly seven operations/audits/receipts, four consumptions and six denial obligations with unchanged unrelated business state. Reconciliation stays Pending; no external logout success is claimed.

Executed: Release solution build **zero warnings/errors**, **no pending EF changes**, **430 deterministic .NET** tests, **100 owned PostgreSQL** cases (20 security API + 19 lifecycle + 12 internal review + 10 reference/receipt + 23 business API + 8 Admin + 8 verification), **43 Seller web/fixture Node** tests, **eight genuine security network phases** and **seven existing read-only network phases**. Keycloak **26.4.7**, PostgreSQL **17.7**, Chromium **159.0.8154.6**. Final genuine phases and marker/label-checked cleanup passed; no environment blocker remains. Initial fixture subject-column mismatch, provider error-status expectations and reused TOTP-step timing were corrected before final acceptance.

No runtime/schema/dependency/shared provider/client/database change is included. Private proof references stay in the stdin/stdout control channel; only fixed diagnostics reach logs. Generated credentials, tokens, PKI and build output are excluded from the commit. Candidate identity/MFA/source/consent/step facts and local sessions remain fixtures, even though candidate login genuinely proves purpose isolation. Candidate broker acquisition, informed real source/human approval, security BFF, audited all-path invalidation, external provider/session consumers, distributed/operational recovery and shared activation are unproved. **Phase 1 and all full LBI/VRI/operator rows remain open.**

Next recommended request: isolated candidate-purpose MFA attestation-broker challenge/callback/session and bound step issuance with generated source/consent fixtures against the genuine owned stack. Keep real source approval, security confirmation BFF, audited all-path source invalidation, external consumers and activation separate.

## Isolated v2 security-purpose lifecycle API and private integration — 2026-12-17

Delivered [ADR 0043](architecture/decisions/0043-isolated-v2-security-lifecycle-api.md) and the [private API runbook](deployment/isolated-v2-security-lifecycle-api.md) atop 0d037d5. ReviewV2:SecurityEnabled separately selects a generated VerificationTesting private host; SecurityTransitionsEnabled independently registers the one POST/writer/proof key. A new LifecycleReaderV2 profile is SELECT-only and cannot read proof ciphertext/session secrets/audit/business tables or write state. Existing business/legacy profiles, wire formats and shared clients remain independent. No new schema/dependency or startup migration/provisioning is required.

The host binds only loopback HTTPS with a generated short-lived server certificate and exact pinned client certificate/service identity/EKU/time bounds. Each private request also independently validates actual RS256 signature/security issuer/client/single audience/token kind/MFA-claim freshness/exact roles and a canonical service-held local-session hash. A certificate, token or header alone grants nothing; current database actor/provider sid/local epoch/enrollment/generation and signed+granted scope still govern access. There is no developer/header identity override, certificate forwarding, cookie or business authentication fallback. Production loading enables no key export or certificate-store trust; Windows uses temporary user key containers without PersistKeySet.

Only transition-context, known-operation receipt and independently enabled transitions are registered. GETs use read-only snapshots and current source/proposer/reviewer/grant/review pins; context actions are not proof acquisition or activation. Responses are closed/minimal/no-store; proof/human/provider/session/audit data stays private. POST retains 4096 streamed bytes, exact v2/reason/reference/revision parsing and ADR 0042's one actual locked transaction for proof consumption/state/audit/receipt/denial epochs/obligations. Audit now binds verified acting assurance/authentication time and grant/enrollment/generation/conflict/signed-capability metadata without tokens. Current-authorized exact replay precedes fresh action/proof eligibility; self-denial loses subsequent ordinary access. Reconciliation includes older related unsafe subject work rather than treating a newer satisfied denial as global logout success.

Executed: Release solution build zero warnings/errors; no pending EF model changes; **430 deterministic .NET cases** and **100 owned PostgreSQL cases** passed without skips: **20 new security API + 19 lifecycle + 12 internal review + 10 reference/receipt + 23 business API + 8 Admin + 8 verification**. New cases use actual Kestrel TLS/mTLS and RSA-signed tokens, covering missing/wrong service keys, purposes/roles/claims, borrowed/revoked sessions, all lifecycle actions, independent-reviewer/current-grant loss, replay/receipt/self-denial, actual authority waits, receipt/outbox rollback, wrong proof key, older unknown reconciliation, closed schema/media/streamed bounds, startup overgrant/mixed flags and rates. Every container and normal/failed-start certificate fixture was ownership-cleaned. Initial Windows key-export/SChannel and unmapped-route test failures were corrected; no environment blocker remains.

Static approved signing metadata replaces genuine provider discovery/MFA. Candidate/session/source/consent roots and provider evidence remain synthetic owner fixtures. No Keycloak/browser/candidate acquisition, BFF UI/confirmation, audited source invalidation, external provider/session worker or shared configuration/activation/publication changed. The original acquisition ports remain unregistered. This adds partial API/transport/transaction evidence only: all full LBI/VRI/operator items and Phase 1 remain open.

Next recommended request: genuine generated Keycloak security-purpose operator MFA and private TLS/session-bound lifecycle API validation against owned PostgreSQL, including purpose isolation, exact operation recovery, denial/privacy and owned cleanup; keep candidate/broker acquisition, security BFF, source workflows and external consumers separate. Earlier entries retain delivery-time boundaries.

## Disposable v2 lifecycle, proof/session and denial persistence — 2026-12-17

Delivered [ADR 0042](architecture/decisions/0042-disposable-v2-lifecycle-persistence.md) and the [owned database runbook](deployment/v2-lifecycle-persistence.md) atop 1c55dd1. Twelve additive tables retain current session/source/containment/subject roots, encrypted session/challenge/root/step payloads, saved independent-review pins, immutable v2 lifecycle receipts, single-use consumption and denial obligations. Composite generation parents, unique revision/effect history and deferred operation/audit/state/proof/denial checks preserve old kind-3 history without backfill. Empty Down/up preserves earlier data; populated new tables refuse downgrade.

A new LifecycleV2 profile preserves the five earlier profiles; separate Session/Broker/Source/Outbox roles have exact actual table/column/ownership/membership/DDL/function bounds. Source is read-only pending separately implemented audited invalidation. Lifecycle cannot select session secrets; outbox cannot read proofs/sessions/audit/grants or edit targets/clear roots. Separate purpose-derived AES-GCM envelopes reject wrong key/purpose/AAD/tamper. No key/password or generated output is committed.

The unregistered lifecycle adapter owns the actual transaction and ordered operation/scope/authority/subject/containment/enrollment/session/source/challenge/root/step locks. Current security/session/source, exact operation/reference, target candidate session and saved prospective grant/typed decision permissions are rechecked after waits. Consumption, normalized state, audit, receipt, review pin, session epochs, proof withdrawal and fixed-plan obligations commit or roll back together. Current-authorized exact replay precedes fresh proofs/actions; self-denial loses subsequent access. Managed v2 roots fence legacy lifecycle updates, late minting and same-subject generation reuse. Scope-uncovered provider effects become Blocked while local denial commits. SQL independently rejects forged provider targets/plans/events. Existing business SELECT-only reads deny immediately after committed suspension.

Database-only outbox claim/expire/settle/probe/block uses subject/root locks and a real version-CAS UPDATE. Competing claims have one winner; counters/backoff persist across adapter restarts; stale root/lease changes reject; unknown delivery and favorable probes retain recovery fences. No provider call, session cookie deletion, fence clearing, reactivation or worker process is implemented.

Executed: Release solution build zero warnings/errors; EF has no pending model changes; **430 deterministic .NET** passed and **80 disposable PostgreSQL cases** passed with no skips: **19 new lifecycle + 12 internal review + 10 v2 reference/receipt + 23 business API/decision + 8 Admin command + 8 verification**. New tests include actual lock waits, session/source withdrawal races, exact replay/revision competition, current read denial/self-denial, typed-grant re-review, old-kind collision, immutable consumption, audit/receipt/consumption/outbox rollback, wrong key/purpose/AAD/tamper, runtime overgrant, forged effect target, CAS/budgets/unknown delivery, stale subject reuse and empty/populated downgrade. Every driver reported owned cleanup. Initial migration syntax/assertion failures were fixed; no environment blocker remains.

No genuine lifecycle Keycloak/browser/TLS/YARP/worker test, shared migration/client/provider/role change, real policy/human evidence or actual operation occurred. Stored source/consent facts and outbox postconditions/quiescence are synthetic trusted fixtures. Real source acquisition/audited all-path invalidation, broker admission/callbacks, security/candidate BFF acquisition, multi-instance business session deletion and provider permission/quiescence remain open. The original acquisition ports have no runtime registration. Partial PostgreSQL LBI evidence closes no full LBI/VRI row; Phase 1 remains open.

Next recommended request: isolated generated v2 security-purpose lifecycle authentication/context/transition/known-operation API with transaction-bound private session/attestation integration against owned PostgreSQL; keep candidate/BFF acquisition, audited source invalidation, provider/session workers and shared activation separate. Earlier entries retain delivery-time boundaries.

## Pure offline v2 lifecycle, attestation/session/consumption and reconciliation — 2026-12-17

Delivered [ADR 0041](architecture/decisions/0041-pure-v2-lifecycle-attestation-reconciliation.md) and the [local runbook](deployment/pure-v2-lifecycle-contracts.md) atop 4673436. Application-only snapshots preserve candidate purpose, separate provider/local-session epochs, source/provenance/withdrawal and consent/root/step/reference bindings. Format-2 lifecycle pins include current prospective grants and separate case Suspend/Reopen permissions; a v2 independent-review pin prevents fresh activation proofs from approving an altered grant. Existing business format-1 hashes/wire DTOs and the old public lifecycle evaluator retain their semantics through an assembly-private checked-time seam.

New transaction-explicit session/attestation/denial interfaces have no implementations. Consumption planning checks the full step and returns a proposal only; original-operation classification checks current security session/scoped signed-and-granted authority before exact versioned reservation replay and never re-demands fresh action/proofs. Denial obligation proposals bind successful evaluation, caller transaction operation/digest, event/target/generation/next revision and containment plan. Shared-scope refusal creates Blocked obligations. Closed deny-only effects, canonical idempotency pins, bounded claim/settle/probe proposals, complete required-target projection and subject-wide quiescence fences cannot execute I/O or restore authority.

Executed: Release solution build with zero warnings/errors; **430 deterministic .NET cases passed, zero failed/skipped**, including **71 new cases**. All 42 state/action pairs, current target/proposer/reviewer independence, purpose/session/source/reference and transaction mismatches, expiry/post-denial/stored-MFA ordering, independent operator step derivation, stale reviewed grants/typed permissions, current-authorized replay, independent session/source and existing business golden vectors, target/scope/lease/idempotency bindings, finite backoff/probe exhaustion, missing effects and unknown-delivery/quiescence fences pass. Static documentation/scope/whitespace/secret/default checks are recorded in the runbook. No environment blocker remains for this local gate.

No Live PostgreSQL, provider/browser/TLS/YARP/worker scenario was run; supplied trusted facts and transaction tokens establish neither signatures/current enrollment nor real lock/CAS/consumption/outbox atomicity. No dependency, DI/route, infrastructure/model/migration, shared client/provider/role or production reason change occurred. Candidate callbacks, durable proof/session/receipt/review-pin/outbox storage, actual denial/logout and generation-conditional provider effects remain separate. LBI receives partial synthetic evidence only; all 24 full LBI and 20 full VRI rows and Phase 1 remain open.

Next recommended request: unregistered disposable PostgreSQL lifecycle receipt/review-pin, session/source/root/step/consumption and denial-outbox/containment persistence, with exact replay, actual transaction/locking/concurrency/rollback/downgrade and narrow runtime privilege tests in fresh owned resources. Keep runtime security/broker/worker activation closed. Earlier entries retain delivery-time scope.

## Reviewed v2 lifecycle, candidate/MFA broker and denial-reconciliation design — 2026-12-17

Delivered documentation-only [ADR 0040](architecture/decisions/0040-isolated-v2-lifecycle-broker-reconciliation-design.md), the [integration contract](security/isolated-v2-lifecycle-broker-reconciliation.md), [24 planned LBI cases](testing/isolated-v2-lifecycle-broker-reconciliation.md) and [delivery/operator gates](deployment/isolated-v2-lifecycle-broker-reconciliation.md) atop d8a9f8a. Separate security/candidate/source/worker purposes, current independent authority, six transitions and denial-only self-removal are specified. Candidate login cannot become a manager token or reviewed human binding. The design separates root authentication facts from operation/action/operator-session-bound steps and requires deliberate proof replacement, versioned authority/source/session pins, an explicit shared transaction for consumption/state/audit/receipt/outbox and original-operation replay before fresh proof eligibility.

Future security/candidate encrypted session and minimal revocation pins use one PostgreSQL transaction domain with separate narrow roles/keys; existing business SQLite sessions stay unchanged. A separately validated confirmation projection precedes any security UI. Atomic local denial and durable effect obligations precede external work; scoped provider/session consumers use bounded leases/delivery/probe budgets without enable/reset rights. Shared-subject effects require reviewed containment scope and actor coverage of all affected roots, otherwise Blocked obligations. Unknown old deliveries fence Activate/new generations/subject reuse; favorable probes and lease expiry do not prove quiescence. Identity-source withdrawal epochs must invalidate all affected managed authorization paths without a cache delay. Self-denial grants no receipt-access bypass.

Source review confirms current security/attestation flags reject, old internal kind-3 lifecycle consumes same-profile trusted target authentication and records audit obligations only, candidate-purpose signature tests are not a broker, and typed resolver signatures do not establish transaction participation. The later pure/persistence/API/broker/BFF/provider/multi-instance gates remain independently requested work. Every LBI row is Planned/not executed; the 20 VRI IDs are preserved and every full VRI/operator item stays open. ADR 0039's 359 deterministic .NET, 23 v2 PostgreSQL, 108 Node and genuine business BFF results are historical foundation evidence, not rerun or promoted to lifecycle proof here.

Validation for this slice is documentation links/IDs/mappings, consistency with current source boundaries, docs-only scope, secret-pattern/whitespace checks and unchanged disabled shared Admin/empty production reasons. No runtime build/test, PostgreSQL migration, generated provider/browser, worker or deployment was run for this documentation-only change. No code/DI/schema/provider/client/role configuration, real criteria/evidence/human enrollment/decisions, actual denial/logout/worker execution, shared cutover/activation or publication changed. Phase 1 remains open.

Executed static review: all 19 changed files are Markdown; 340 relative links resolve; LBI-01–24 are unique and consecutive with valid VRI mappings; all 20 original VRI IDs remain. Credential-pattern and whitespace checks pass. Shared Admin remains disabled with zero clients; production reasons remain empty and security/attestation startup rejection is unchanged. No environment blocker affected these documentation checks.

Next recommended request: pure offline lifecycle target-attestation/session/consumption-binding and denial/reconciliation state contracts with deterministic synthetic tests, preserving old evaluator behavior and business canonical vectors. No runtime registration or I/O should accompany that pure slice. Earlier entries retain delivery-time boundaries.

## Isolated v2 decision BFF intents and known-completion selection — 2026-12-17

Delivered [ADR 0039](architecture/decisions/0039-isolated-v2-decision-bff-intents.md) and the [runbook](deployment/isolated-v2-decision-bff.md) atop 23af963. REVIEW_WEB_DECISIONS independently defaults off under the generated Review profile. Approve requires opening and explicitly selecting a supplied Effective completion with matching current case/binding and an offered reason; no latest/queue lookup or automatic completion exists. Nonapproval uses offered current-case command/reason with null completion. Signed command snapshots stay encrypted/server-held; current API authority and locking remain authoritative. Display digest plus Origin/session/action/command/reason/reference CSRF bind preparation. A separate unchecked confirmation submits only saved facts.

Independent versioned AES-GCM decision intents bind original target/status/all seven pins/command/reason/completion/operation, hashed session/handle and expiry/phase/version. Limits are 20/session and 100 per family, at most five minutes/session lifetime and a 15-second transactional lease. Saved opaque links support Next restart. CAS prevents duplicate send; late/key/tamper/expiry/session-loss results cannot rewrite or resurrect records. Existing unresolved selections require explicit discard before replacement. Check and receipt-first identical retry preserve original operation/body; missing receipts never establish noncommit, and changed current eligibility cannot rebase. An unavailable selected completion after current case authorization preserves a conflict. Current 401/403 clears sessions and associated intents. Original Decision receipts are a separate closed minimal read variant, distinct from current state and Completion receipts.

Executed: Review type check/production build and zero-vulnerability production dependency audit; **37 Review + 42 Seller/fixture + 29 Admin Node cases (108 total)**; Release build zero warnings/errors; **359 deterministic .NET** and **23 existing v2 read/completion/decision PostgreSQL API/fence cases**, no skips. EF has no pending model changes. Sixteen new decision Node cases exercise known selection, closed exact/lossless body/receipt variants, transition/null/state/reason restrictions, independent connections/CAS, ciphertext restart/tamper/key/capacity, session/lease expiry, immutable conflicts and committed/missing receipt recovery. No backend, migration, shared primitive, dependency or provider/client configuration change is required.

The genuine owned decision gate passes **14 BFF/eight network phases**, including all five transitions, explicit selection/preview/confirmation, actual Next restart, current Decide removal/original receipt, actual policy-selection conflict/discard, committed-response loss with receipt-first recovery, missing receipt with explicit byte-identical retry, duplicate confirmation and prepared-intent deletion/saved-cookie replay denial after current Read loss. Scope/actor/kind/target/count/status/revision and unrelated snapshots are checked. Browser requests never carry API bearers; HTML/storage/private artifacts are checked for credential leakage. All private control/fault injection stays in owned stdin/TLS fixture code. The accelerated test uses the unchanged rate window, not a relaxed limit.

Initial browser execution timed out in the last transition/retry group after the core decision phases passed. Added rate-window pacing and fixed status-only diagnostics; no application authorization/rate/MFA limit was weakened. Final review made denied/expired decision POST recovery explicitly use 303 to the sign-in GET after removing session/intents, with a genuine revoked-grant submission assertion. Final genuine evidence and the independent completion/read-only regression results are recorded below. CI adds --decision-bff and a 55-minute MFA job ceiling; hosted success is not claimed. Earlier 38 persistence/legacy database cases and standalone legacy genuine MFA/command-browser results are historical, not newly rerun here. Production retention/key custody/rotation/backup/distributed/hard-kill recovery, real criteria/evidence/humans and shared cutover remain open. No security/lifecycle/proof/supplier/outbox/worker integration, actual activation or publication. Phase 1 and all full [VRI rows](testing/versioned-review-lifecycle-api.md) stay open.

Final decision regression passes all **14 BFF/eight network phases**, including denied-submission 303 recovery, actual intent deletion and saved-session replay denial. Owned processes/containers/private artifacts are removed; no environment blocker remains.

Independent regression gates pass: completion-only **13 BFF/seven network phases** and read-only **nine BFF/seven network phases**, with decisions disabled in each profile. All 269 relative Markdown links resolve; changed-file credential-pattern, syntax/whitespace, disabled zero-client shared Admin and 20 unique VRI-row checks pass.

Next recommended request: reviewed isolated v2 reviewer-lifecycle/candidate-MFA attestation-broker and authority-denial reconciliation integration design and acceptance contracts before security-purpose runtime activation. Earlier sections retain delivery-time boundaries.

## Isolated v2 completion-bound decisions and reviewed cutover fences — 2026-12-17

Delivered [ADR 0038](architecture/decisions/0038-isolated-v2-decisions-and-cutover-fences.md), [runbook](deployment/isolated-v2-decisions.md) and [cutover contract](security/v2-decision-cutover.md) atop c2a2650. A separate default-off generated Decision-role API supports all five transitions. Approve requires the exact effective v2 completion, current completing/deciding authority and different identity/human references. Exact special case grants bind signed Suspend/Reopen to current enrollment/generation/grant revision independently of legacy/security masks. Current expected seller/input/policy pins, valid evidence/reasons, canonical locks and post-wait time checks govern new work. Legacy ReviewCompleted is ignored. Existing current-original-actor Read replay precedes fresh decision/completion eligibility.

An additive disposable migration adds immutable managed markers, separate case grants, kind-4 decision receipts, unique seller/revision history and parent/transition/deferred atomicity triggers, plus an SQL-only completion lock marker. Runtime changes only expected seller verification status/revision and appends operation/audit/receipt; readiness, ownership/membership/settings and publication remain unchanged. The completion row is locked/reloaded after participant locks, rejecting concurrent withdrawal or actor rebinding. Reader/completion roles remain independent; no owner fallback, runtime migration/provisioning or marker activation occurs. Minimal Decision receipts use the existing known-operation GET; legacy operations are not reinterpreted.

Updated legacy application reads/context/receipts/replay/commands hide managed cases; the database fence rejects legacy ledger inserts and rolls back status/event attempts. Marker insertion serializes on seller and checks reconciled contiguous history/status. Empty Down/up preserves old history, while populated markers/grants/receipts refuse downgrade. The offline acceptance contract requires drain, uncertain-operation resolution, credential/read/session fencing, history preservation and independent owner review; supplied booleans are not attestations or authorization. Old binaries/raw SQL readers retaining credentials are not stopped by application filters. Shared multi-host cutover, actual credential/session controllers and activation remain unimplemented and separately authorized.

Executed: Release build zero warnings/errors; **359 deterministic .NET**, **61 PostgreSQL** (23 v2 API, ten v2 persistence, 12 review persistence and 16 legacy) and **92 Node** (42 Seller/fixture, 29 Admin, 21 Review) cases pass, no skips. EF has no pending model changes. Fourteen new v2 API/PostgreSQL cases cover five edges, independence/current grants, staleness, replay/competition, audit/receipt rollback, special permission/generation separation, legacy application/ledger fences and actual owned credential denial, observed authority/completion lock waits, withdrawal reload, privilege overgrant, coherent legacy history/cross-format collisions, invalid roots and empty/populated downgrade. Unrelated snapshots stay identical; stores remain Unpublished. Eight pure cutover cases and one default-off wire case add deterministic coverage; one Node case verifies exact fixture purpose roles.

The **eight-phase genuine decision network gate passes** with generated Keycloak 26.4.7 password/TOTP/PKCE/nonce/signatures, Chromium 159.0.8154.6, scoped TLS, Kestrel/.NET 10.0.11, YARP 2.3.0 and PostgreSQL 17.7. All five edges, concurrent exact replay, wrong-purpose/ID denial, lost Decide/original receipt and stale reopened completion pass. A committed Suspend response is deliberately dropped; identical replay returns the original result with exact counts. Full unrelated snapshots and owner-control baselines hold, and owned cleanup succeeds. The independent decision-disabled completion regression also passes **13 BFF/seven network phases** using the unchanged production Next build from ADR 0037. No new decision UI, intent or browser confirmation is claimed.

Initial implementation checks found a removed-snapshot placeholder and an invalid ScopeId property; compilation was corrected before passing runs. Two older persistence checks needed explicit handling for the new Decision column rights and owner reprovisioning of a recreated fence-table OID; their rerun passes. Final review added the locked completion reload and replay-first dependency split; final API/persistence/network regressions pass. CI adds --decisions and raises the MFA job ceiling to 45 minutes; hosted success is not claimed. Standalone read-only BFF, legacy genuine MFA/command-browser, native/device and release gates were not rerun. No shared configuration/data/client/migration, real policy/evidence/human decisions, decision BFF/lifecycle/proof/supplier/outbox/worker or publication. Phase 1 and all full [VRI rows](testing/versioned-review-lifecycle-api.md) remain open.

Final static review: all 262 relative Markdown links resolve, 20 unique VRI rows remain, changed-file credential-pattern and whitespace/syntax checks pass, shared Admin remains disabled with zero clients, and production reasons remain empty. Owned provider/PostgreSQL container and private artifact inventories are empty. No environment blocker remains.

Next recommended request: isolated v2 decision BFF intents bound to deliberate known completion selection and immutable inputs, explicit preview/confirmation and original-operation receipt/conflict/uncertainty recovery, validated against the genuine owned stack. Real activation and full operational cutover remain separate. Earlier sections retain delivery-time boundaries.

## Isolated v2 completion API and encrypted BFF intents — 2026-12-17

Delivered [ADR 0037](architecture/decisions/0037-isolated-v2-completion-intents.md) and the [runbook](deployment/isolated-v2-completion-intents.md) atop fc68776. The generated VerificationTesting host adds only a separately enabled completion POST and typed completion-only wrapper with independently validated narrow writer credentials. Default read mode keeps its SELECT-only reader and three GETs. Closed buffered 8 KiB v2 contracts, signed business MFA, current locked Read|Complete, all seven binding fields, public references and original-actor current-Read replay use the existing atomic adapter. Completion/reservation/audit/receipt effects do not change seller verification/readiness/publication; no schema/migration or shared configuration change.

Review completion mode independently defaults off. A displayed-context digest/session/action CSRF and every unchecked synthetic finding pin preparation; preview and a separate unchecked explicit confirmation precede dispatch. Signed Complete gates preparation; server current authority governs the commit. Independent versioned AES-GCM intents bind hashed session/handle, immutable target/IDs/bindings/findings, phase/expiry/version; transactional capacity, CAS leases, bounded lifetime and session-delete cleanup prevent duplicate dispatch or resurrection. Workspace opaque saved links support process restart. Private preview checks current API access. Missing receipts preserve uncertainty, explicit retry checks the original receipt first, changed contexts never rebase, and conflicts require comparison/discard/new preparation. Current 401/403 clears session/intents.

Executed: Release solution build zero warnings/errors; **350 deterministic .NET**, **47 PostgreSQL** (nine read/completion API, ten v2 persistence, 12 review persistence, eight legacy command API and eight legacy persistence/read) and **91 Node** (21 Review, 41 Seller/fixture, 29 legacy Admin) cases pass, no skips. Review type check/production build and zero-vulnerability production dependency audit pass. EF has no pending model changes. **13 genuine completion BFF phases plus seven network phases pass**, using real generated Keycloak password/TOTP/PKCE/signatures, scoped TLS, production Next, YARP/Kestrel and owned PostgreSQL. The browser validates no-write preparation/reload, explicit confirmation/CSRF, actual Next restart, exact committed effects, current Complete removal/receipt read, actual selection-revision conflict and committed-response loss followed by receipt-first recovery with no second POST. Full unrelated business/review snapshots stay unchanged; explicit owner fault controls are separately baselined. Owned processes/containers/private artifacts are removed.

Initial checks found a TypeScript literal inference and xUnit analyzer issue; both were corrected. A new session-loss test exposed a generic null outcome; it now returns authentication loss before dispatch. An initial browser phase label duplicated the nested completion phase; the final run reports each phase correctly. These attempts are not independent completed pass evidence. CI preserves read-only modes and adds a separate completion invocation; hosted success is not claimed. Legacy genuine MFA/command-browser and platform/native/release gates were not rerun. Production retention/key custody/rotation/backup/restore and OS-hard-kill recovery remain open. No real criteria/evidence/human enrollment/decisions, v2 decisions/lifecycle/proof/supplier/outbox/worker/legacy fence/shared activation or publication. Phase 1 and all full [VRI rows](testing/versioned-review-lifecycle-api.md) remain open.

The independent final read-only mode also passes all nine BFF/seven network phases with no completion writer or POST. All 243 relative Markdown links resolve; 20 unique VRI rows, changed-file credential-pattern checks and whitespace checks pass. Owned container and private artifact inventories are empty; shared Admin remains disabled with zero clients and production reasons stay empty. No environment blocker remains.

Next recommended request: isolated v2 decision integration bound to effective completion, with current independent authority, exact operation replay and reviewed legacy cutover/fence contracts/tests. Actual policy approval, lifecycle/security integration and activation remain separate. Earlier sections retain delivery-time boundaries.

Updated: 2026-12-17, Asia/Singapore. Seller web/mobile setup and native Android/iOS isolated-backend validation are delivered. Verification policy/persistence, disposable MFA, isolated .NET read APIs, the Admin BFF/read-only UI and PostgreSQL-backed full-stack/failure validation are implemented. The isolated API/BFF decision workflow and complete generated real command-browser gate are delivered under ADRs 0025–0027. V2 business-review reads, a separate read-only BFF, and default-off synthetic completion API/encrypted intents have passing genuine generated-stack validation. Isolated generated v2 decisions and reviewed cutover contracts are delivered. Isolated generated decision BFF intents are delivered. Lifecycle, real criteria/evidence/human review, shared client activation and operational release gates remain open. Only reviewed local Seller web/mobile clients are enabled; Admin execution remains restricted to generated isolated fixtures.

## Isolated v2 business-review BFF/read-only UI — 2026-12-17

Delivered [ADR 0036](architecture/decisions/0036-isolated-v2-review-bff.md), the [runbook](deployment/isolated-v2-review-bff.md), separate [Review app](../apps/review-web/README.md), ten Node cases and nine genuine browser phases atop `f07289f`. The app defaults disabled and has its own key/file/cookie namespace, purpose-derived encryption and purpose/issuer/client/freshness-bound records. Only the low-level session store is shared with legacy apps. Deliberate MFA uses exact discovery/S256/state/nonce/access+ID signature/Read-profile validation; tokens remain server-held, no refresh/ID token persists, and local logout precedes provider I/O.

Users supply known case/completion/operation references through bounded Origin/action/session-CSRF forms. Server transport constructs only the three v2 GETs with exact IDs, no queries/caller URLs/tenant overrides/redirects, five-second and streamed response bounds plus closed/duplicate/UTF-8/Int64/target/reference validation. Current context and original recorded facts display separately; no approval/command, queue/latest lookup, private evidence content or intent exists. Authentication admits only a signed session; each reference GET checks current database authority, and API 401/403 removes that session. Dependency/unavailable results do not become noncommit claims or automatic retries.

Executed: Review type check/production build and zero-vulnerability production audit; **10 new Review + 41 Seller/fixture + 29 Admin Node cases (80 total)**, **349 deterministic .NET** and all **46 PostgreSQL regressions** pass, zero skips. Release solution build has **zero warnings/errors**; EF reports no pending model changes. **All nine BFF browser phases plus seven underlying genuine network phases pass**, with Next **16.5.1**, Keycloak **26.4.7**, Chromium **159.0.8154.6**, .NET **10.0.11**, YARP **2.3.0** and PostgreSQL **17.7** on Windows. Evidence includes disabled/CSRF/callback rejection, genuine MFA, all three minimal views, responsive/privacy/no-browser-bearer checks, process restart, wrong-key/cookie-purpose isolation, current authority denial, Read-only completer receipt, stale/original separation and real provider logout/saved-cookie replay denial. Full 22-table snapshots remain unchanged between explicit owner controls; stores stay Unpublished. Owned processes/containers/session/PKI artifacts are removed.

An initial fixture account switch timed out with the earlier provider session; a fresh completer context fixed it without weakening checks. A Node strip-only error-class issue was corrected before passing tests. All **281 relative links across 16 changed Markdown files** resolve; VRI IDs, scope/secret-pattern/diff checks, zero-client disabled shared Admin, empty production reasons and owned artifact/container inventories pass. CI installs/builds/audits the app and runs the combined genuine gate with a 35-minute MFA budget; hosted success is not claimed. No environment blocker remains. API/schema/migrations, legacy apps/shared session primitive and shared provider/client configuration are unchanged; generated callback/logout URIs are confined to owned disposable realms. No actual policy/evidence/human enrollment/decisions, writes/intents/security/broker/supplier/outbox/worker, legacy cutover, physical-device/release or publication. Legacy genuine BFF/command-browser and standalone legacy MFA gates were not rerun. Shared Admin stays disabled with zero clients and production reasons empty. Phase 1 remains open; [VRI evidence](testing/versioned-review-lifecycle-api.md) is partial.

Next recommended request: separately gated isolated v2 completion API and deliberate encrypted BFF intents using generated synthetic criteria, exact current bindings, CSRF/confirmation and original-operation receipt/replay/conflict/uncertainty recovery. Actual evidence/policy approval, decisions/lifecycle and shared activation remain separate. Earlier sections retain delivery-time boundaries.

## Genuine generated v2 review-read network validation — 2026-12-17

Delivered [ADR 0035](architecture/decisions/0035-genuine-v2-review-read-network.md), the [runbook](deployment/genuine-v2-review-read-network.md), separate genuine provider/network runner, two provider-contract tests and an owned stdin/Kestrel fixture extension atop `3e423d4`. All **seven complete network phases pass** on Windows with Keycloak **26.4.7**, Chromium **159.0.8154.6**, PostgreSQL **17.7**, .NET **10.0.11** and YARP **2.3.0**. Actual browser password/TOTP, wrong-OTP/minimum-MFA downgrade denial, S256/state/issuer/ID nonce/subject/signatures and code replay are checked across genuine business/completer/security/candidate/legacy/public identities. Password/service token grants stay disabled; candidate has no API role.

Actual Kestrel retains genuine discovery/JWKS and a scoped owned-CA backchannel, with a separate YARP process and TLS edge. Direct and TLS/YARP reads agree; genuine wrong-purpose/ID/tampered tokens deny both paths. Current minimal scope/reference/completion/receipt projections preserve >2^53 revisions, independent humans and original-actor signed Read. Actual current grant/SQL SELECT loss denies and explicit owner restoration recovers; stale inputs never rebase an original receipt. Full 22-table snapshots stay identical between explicit owner controls, including private settings/authority/audit/operations/lock markers; stores stay Unpublished. Seeded completion/authority roots are trusted synthetic fixture setup, not genuine completion submission or real human policy approval.

The genuine forwarding run exposed YARP normalization of an escaped unreserved path. A focused v2-only gateway guard now rejects raw escape/separator/traversal aliases before forwarding; direct Kestrel and gateway tests pass. An initial owner-serverinfo response bound was separately corrected without enlarging API limits. Partial attempts are not complete pass evidence. Browser storage/callback HTML/API payloads/owned diagnostics contain no credentials, tokens, private marker or actor UUIDs; browsers never send API bearers. No screenshots/HAR/traces are retained. Label/marker/path/process-checked cleanup succeeds and final owned inventories are empty.

Executed regressions: Release solution build **zero warnings/errors**; **349 deterministic .NET**, **46 PostgreSQL integration cases** (eight v2 API, ten v2 persistence, 12 review persistence and 16 legacy), **41 Seller/fixture + 29 Admin Node cases (70 total)**, and preserved **nine genuine legacy MFA scenarios plus ADMIN_READ_API_PASS** all pass with no skips. EF has no pending model changes; runner syntax/diff checks pass. All **255 relative links across 15 changed Markdown files** resolve; VRI IDs, secret-pattern/scope checks, disabled zero-client shared Admin, empty production reasons and owned artifact/container inventories pass. CI includes the new independent gate and a 30-minute MFA job budget; hosted success is not claimed. No environment blocker remains.

Only the focused v2 gateway boundary changes runtime behavior; API/BFF/shared configuration, schemas/migrations and provider/client templates remain unchanged. CA trust stays inside owned processes; no host trust installation or deployment. No real criteria/evidence/source/human enrollment, actual verification decision, v2 BFF/write/security/candidate proof broker, authority/supplier/outbox/worker/legacy cutover or publication. Real v2 rollover, operational/hard-kill/retention/recovery, physical-device/native/release and shared activation remain open. Legacy BFF/command-browser suites were not rerun. Shared Admin stays disabled with zero clients and production reasons empty. Phase 1 remains open; [VRI evidence](testing/versioned-review-lifecycle-api.md) remains partial.

Next recommended request: isolated v2 business-review BFF/read-only UI with server-held tokens, independent encrypted sessions, deliberate MFA/logout and exact three-GET allowlist, validated against the genuine owned stack. Writes/intents/security ceremonies and actual policy/activation remain separate. Earlier sections retain their delivery-time boundaries.

## Isolated v2 business-review authentication and reads — 2026-12-17

Delivered [ADR 0034](architecture/decisions/0034-isolated-v2-business-review-reads.md), the [runbook](deployment/isolated-v2-review-reads.md), separate default-off VerificationTesting host, one exact business-purpose JWT scheme and three closed GET resources atop `dff9224`. The host rejects mixed legacy/write/security profiles and unsafe/fallback connections, validates actual Reader privileges/scope at startup and registers only `IReviewV2Reads`. No Seller/legacy/write/security/candidate endpoint or business/completion writer is registered. The ordinary host stays unchanged with the flag absent.

RS256 signature/issuer/single-audience/lifetime validation precedes bounded unambiguous exact client/Bearer/MFA/session/role parsing. Current reads derive scope/tenant/case/authority/enrollment/generation/conflicts from server rows in read-only repeatable snapshots. Contexts expose minimal current policy/input/seller pins and public reference/outcome codes; known completion state/Approve eligibility respects current completer and distinct humans. Terminal/non-Pending status remains inspectable without invalid action options. Original-actor current-Read receipts preserve committed revision/time independently of policy/input changes. No query/GET body/escaped path aliases; no-store fixed errors, response byte/schema checks, linked deadlines and a shared business-purpose rate partition are enforced.

Executed: Release solution build **zero warnings/errors**; **349 deterministic .NET cases pass, zero skips**, including **28 new v2 API cases**. **Eight new API/TestServer + PostgreSQL cases pass, zero skips**, with fresh generated RSA signatures/current authority, another scope's actual case/input rows, self/same-human alternate accounts, effective/stale/expired/withdrawn completion, original receipts, bigint/terminal revisions, privilege/missing-scope startup denial, current privilege loss/overgrant and actual SQL timeout. Complete snapshots of all 22 business/review tables remain identical after reads, including private settings, audits, operations and lock markers. Owner-generated mutations are baselined separately; stores stay Unpublished. Independent **ten v2 persistence**, **12 review persistence**, **eight command API** and **eight legacy persistence/read PostgreSQL** regressions pass. EF reports no pending model changes; runner syntax passes. CI includes the new gate; no hosted pass is claimed. Owned fixtures are removed.

Tests use static test-only metadata and generated RSA-signed identities, not a real Keycloak/MFA/browser or network Kestrel/YARP/TLS ceremony. No such provider/browser/Node application/native or physical-device/release result is claimed. Initial failures were empty TestServer RawTarget handling and a foreign-target expected status; fixed runs pass. All **240 relative links across 15 changed Markdown files** resolve; VRI IDs, scope/secret-pattern and diff checks pass. No environment blocker remains. No new schema/migration/grant code, shared provider/client/database change, actual policy/evidence/source/human enrollment, broader authority/proof/supplier port implementation, legacy cutover fence, v2 writes/security/candidate proof, outbox/worker, BFF or publication. Shared Admin remains disabled with zero clients and production reasons empty. Phase 1 remains open; the [VRI matrix](testing/versioned-review-lifecycle-api.md) records partial isolated API evidence.

Next recommended request: genuine generated Keycloak business-review/MFA → scoped TLS/Kestrel/YARP → SELECT-only PostgreSQL read validation with default-off/purpose/Seller separation, privacy and owned cleanup. Keep BFF/write/security and real activation separate. Previous sections retain their delivery-time boundaries.

## Disposable v2 reference, receipt and canonical-binding persistence — 2026-12-16

Delivered [ADR 0033](architecture/decisions/0033-disposable-v2-reference-receipt-persistence.md), [runbook](deployment/v2-reference-receipt-persistence.md), two additive immutable tables, unregistered completion-only adapter extension and ten disposable cases atop `f57fa7c`. Owner-generated public references bind exact scope/seller/case/input/criterion/evidence ID/version/digest. V2 commands resolve those handles under existing coordinated locks, compare every wire policy/input/seller pin and reuse current trusted-input eligibility. One transaction writes completion, canonical kind-1 reservation, audit and minimal receipt with command/current-authority/prospective-grant format pins. No seller status/readiness/input/grant/lifecycle mutation occurs.

Exact original-actor current-Read replay precedes retired policy/stale references/new Complete eligibility; old internal-format operations cannot become v2 receipts. Bounded public reference and known-operation receipt reads use read-only repeatable snapshots with current scoped authority and no audit SELECT. FKs and an invoker-only schema-qualified trigger enforce receipt kind/event/target/revision/digest/completion parents. Reader/Completion gain required projection SELECT and Completion receipt INSERT; Input/Lifecycle gain nothing. Runtime cannot mint public references or edit/delete pins. Empty projection Down/up works; populated history downgrade fails atomically.

Executed: Release solution build **zero warnings/errors**; **321 deterministic cases pass, zero skips**; EF reports **no pending model changes**. **Ten new v2 PostgreSQL cases pass, zero skips**, covering exact concurrent replay, changed/foreign bindings, retired-policy/reference/lost-Complete readback, stale/internal/wrong-digest handles, all four privileges/overgrant rejection, real audit/receipt failure rollback, competing completion-ID/cross-format collisions, actual post-wait revocation/expiry/input revision, lock timeout/cancellation/exact retry, >2^53 receipts and empty/populated migration rollback. Independent **12 existing review**, **eight command API** and **eight legacy persistence/read PostgreSQL** regressions pass. Complete unrelated business/private settings/membership/case/legacy authority rows stay identical, excluding the existing non-authorizing seller lock marker; stores stay Unpublished. Owned fixture containers are removed. Runner syntax passes and CI includes a separate v2 gate; no hosted pass is claimed.

Migration regeneration attempted a credential-free design-time default metadata check, which failed authentication with no database change. All actual migrations, role provisioning and rollback ran only in fresh owned generated PostgreSQL resources. All **242 relative links across 16 changed Markdown files** resolve; unique consecutive VRI IDs, scope/secret-pattern and diff checks pass. No provider/browser/Node application/native or physical-device/release check was executed. Caller facts/mapping roots remain trusted inputs, not signature/source/human approval. Ports stay unimplemented; legacy read/write access is not fenced. No shared migration/provider/client/configuration, HTTP/DI/BFF, stored case-decision grants, kind-4 decision audit/writer, lifecycle v2 attestation/receipt, supplier authentication or denial outbox/worker. Shared Admin remains disabled with zero clients and production reasons empty. No environment blocker remains; Phase 1 stays open.

Next recommended request: isolated v2 business-review signature validation and read-only scoped review/completion contexts plus known-operation receipt API using generated identities/definitions and SELECT-only projections. Write registration, security/candidate integration, real criteria/evidence/enrollment, legacy cutover, shared activation and publication remain separate. Earlier sections retain delivery-time boundaries; the [VRI matrix](testing/versioned-review-lifecycle-api.md) records partial persistence proof only.

## Pure v2 wire and authority contracts — 2026-12-16

Delivered [ADR 0032](architecture/decisions/0032-pure-v2-wire-authority-contracts.md), six pure application files, two synthetic test files and the [validation runbook](deployment/pure-v2-wire-authority-contracts.md) atop `c8b96ec`. Eight method/path forms, closed bounded UTF-8 schemas, exact string revisions/references, immutable commands, minimal context/error validation and original-command-bound kind-specific receipts are implemented without HTTP registration. Exact eight-role mapping separates business/security/candidate purposes and adds only a new in-memory case Suspend/Reopen type, preserving existing permission/capability masks and transitions.

Format-1 canonical command/current-authority/prospective-grant digests bind semantic inputs with invariant revisions, sorted findings/sets and UTC normalization; replaceable proof handles do not rebase immutable lifecycle operations. Typed authority, identity/MFA attestation and internal supplier ports have no implementations. Pure metadata checks and supplied snapshots establish no signatures, current server authorization, provenance, transactional freshness or atomic proof consumption. Candidate client/audience are retained in a separate type, never rewritten into management authentication.

Executed: Release solution build **zero warnings/errors**; **321 deterministic .NET cases pass, zero skips**, including **88 new v2 cases**. Coverage includes malformed/ambiguous/oversized payloads, bigint bounds, copied buffers/collections, exact purpose/role separation, canonical golden vector/order/culture/offset and binding changes, receipt target/revision/generation, candidate freshness/recovery and distinct failure outcomes. Existing deterministic CI selection includes these tests; no hosted pass is claimed. The [VRI matrix](testing/versioned-review-lifecycle-api.md) records partial pure evidence only; no whole acceptance row closes.

No infrastructure, persistence codec, schema/migration, runtime DI/routes/BFF, token acquisition/verification, provider/client or business/reviewer change. PostgreSQL/EF/provider/browser/Node/native gates were not rerun for this pure slice. All **217 relative links across 15 changed Markdown files** resolve; 20 unique consecutive VRI IDs, source-boundary, secret-pattern and diff checks pass. Shared Admin remains disabled with zero clients and production reasons empty. No environment blocker remains; Phase 1 stays open. Next recommended request: unregistered disposable v2 public-reference/kind-specific-receipt and canonical-binding persistence, narrow privileges, exact replay and concurrency/rollback tests. Decision grants/audit/fences, attestations, denial outbox/worker, isolated runtime and real policy/operator activation remain separate. Prior sections retain their delivery-time boundaries.

## Versioned review/lifecycle API and authority-integration design — 2026-12-16

Delivered [ADR 0031](architecture/decisions/0031-versioned-review-lifecycle-api-authority-design.md), [closed v2 API contracts](security/versioned-review-lifecycle-api.md), [authority integration](security/review-authority-integration.md), [20 planned VRI cases](testing/versioned-review-lifecycle-api.md) and [delivery gates](deployment/versioned-review-lifecycle-api.md). This documentation-only slice is atop `9c8cc90`; no code, model/migration, provider/client, DI/endpoint/BFF or business/reviewer changes. The previous 233 deterministic, 12 review-persistence and 16 legacy PostgreSQL passes remain historical foundation results, not new v2 evidence.

The design separates business review, security management and restricted candidate MFA purposes, with eight explicit proposed signed-role mappings and no numeric-mask casting or business-Read management fallback. Case suspend/reopen need a new typed granted permission representation; candidate proof cannot be accepted by rewriting its audience/client into the current management authentication type. Server-loaded scope/tenant/enrollment/current coverage and independent humans remain mandatory; actual identity/provenance/policy approval is not supplied by an opaque reference or signed role alone.

Specified versioned bounded paths/forms/JSON, exact decimal revisions and kind-specific receipts, no-store minimal contexts, known-reference completion inspection, server-resolved positive findings, explicit lifecycle proof references and current original-actor replay. Private BFF intents pin the protocol/policy/input/completion/generation/digest without auto-rebase or cross-purpose/session conversion. No GET/login/callback dispatches business commands. Real informed review still needs owner-approved criterion/evidence projections; no actual criteria or evidence content is defined.

Documented missing prerequisites include public reference/context/receipt projections, attestation resolution/atomic consumption, purpose-specific target MFA, updated lifecycle binding, typed case-decision grants/new decision audit/reservation kind 4, legacy write/read cutover fences and transactional denial outbox/worker authority. Existing registry kinds remain 0–3 and the legacy trigger still reserves kind 0. New authority denial currently affects only its own projection; the design does not claim legacy/provider/session revocation. External generation fencing/uncertain work cannot be bypassed by lease expiry or automatic re-enrollment.

Every VRI-01 through VRI-20 is planned/unexecuted; actual business/operator gates stay open. Executed validation passes: **307 relative links across 21 Markdown-only files**, 20 unique consecutive planned VRI IDs, eight proposed routes/eight explicit role mappings/three purpose profiles, current legacy-role/six-capability/five-field-receipt/target-proof/kind-0–3 source-gap consistency, secret-pattern/diff checks, disabled shared Admin with zero clients and default-empty production reasons. No build, Node/.NET/PostgreSQL/browser/provider/worker/native or new hosted test is claimed. No environment blocker prevents design delivery. Phase 1 remains open.

Next recommended request: implement pure closed v2 wire/revision/reference/canonical-binding and exact role-map validators plus typed verified-authority/attestation/supplier ports with deterministic synthetic tests only. Registration/JWT acquisition, new persistence/role/migration upgrades, actual provider/proof/supplier/worker/BFF and real activation follow separately. Shared migrations, physical-device/release and publication remain outside this slice.

## Disposable policy/input/completion and reviewer-lifecycle persistence — 2026-12-16

Delivered [ADR 0030](architecture/decisions/0030-disposable-review-lifecycle-persistence.md), the [runbook](deployment/review-lifecycle-persistence.md), an additive eight-table/SQL-lock-column migration, versioned private snapshot codec, unregistered adapter, explicit four-role provisioner/validator and a separate CI/owned PostgreSQL runner atop `6a2d738`. All provisioning/migrations ran only in fresh labeled `postgres:17.7` test containers under generated schemas. Policy definitions/selection, initial finite grants/bootstrap enrollments and case/input roots are owner-generated fixture facts, not application management workflows.

Completion persists exact policy/input/seller/actor/enrollment-generation/revision/assurance/findings bindings with one reservation/audit transaction. Trusted configured-producer input projection atomically advances a compare-and-swap revision; it is not an authenticated input/ownership/evidence service. Lifecycle transitions atomically update matching enrollment/current-authority projections and immutable audit, pin pending grant content/current operators and deny expired prospective activation. Acting assurance/revisions and identity provenance are retained without raw tokens. Suspension disables only the new authority projection; provider/local sessions and legacy fixture API grants are not changed. Reconciliation is recorded as an audit obligation, not dispatched work.

New writes take operation → shared scope → canonical authority/coverage → seller/case/input or enrollment locks, recheck candidate bindings and sample time after waits. Scope retirement/input edits and committed revocation serialize against completion. Deadlines are ten seconds linked/two seconds lock/five seconds statement. Reader inspection/receipt uses bounded read-only repeatable snapshots and current original-actor access; exact replay preserves the original receipt after command permission/policy retirement while current Read remains. History is runtime append-only. The SQL-only seller lock column is deliberately unmapped in EF, preserving ordinary legacy queries against an unmigrated database.

Migration backfills legacy operation IDs and a narrowly scoped non-public SECURITY DEFINER trigger reserves future legacy events atomically. Runtime cannot call it directly; it uses fixed legacy kind, pg_catalog search path, quoted trigger schema and parameterized values. It is an explicit owner-authority bridge solely for reservations, not an owner connection fallback or authority writer. Cross-kind collisions reject new work and roll back legacy status/events. No actual verification-decision adapter consumes new completions yet.

Executed locally: Release solution build **zero warnings/errors**; **233 deterministic .NET cases pass**; EF reports **no pending model changes**. The new **12 PostgreSQL cases pass, zero skips**, covering completion/receipt/current-read replay, one exact concurrent operation, input CAS/staleness and bigint bounds, persisted lifecycle/current-access denial, grant/independent-review binding, actual post-wait revocation/expiry, scope/input serialization, audit/state-trigger rollback, actual lock timeout/cancellation/exact retry, current_user/four-role privilege denial, audit/event FK binding, down/up/reapply preservation and bidirectional legacy/global operation collision protection. Complete unrelated business/private settings/member/case/legacy-authority rows stay identical, excluding only the non-authorizing seller lock marker; the migration case separately asserts preserved old rows and two deliberate legacy fixture decisions. Stores stay Unpublished.

Preserved **eight command API/PostgreSQL** and **eight standalone persistence/read PostgreSQL** regressions pass with cleanup. These are independent legacy gates; no genuine provider/browser/new lifecycle API result is inferred. All **255 changed-document relative links**, unique RC IDs, scope/secret-pattern, JavaScript syntax and diff checks pass; shared Admin remains disabled with zero clients and production reasons empty. CI includes the new runner; no hosted result is claimed. No Node/web/native build, real reviewer/MFA/provider operation, shared migration or operational/commit-ack/hard-kill recovery was executed. Initial gate iterations exposed EF-wrapped lock-timeout handling, down/up object-OID/grant reprovisioning and a fixture JSONB digest comparison; corrected runs pass. The proposed EF shadow lock mapping was removed before delivery to preserve legacy unmigrated compatibility. Failed attempts do not count as passing evidence.

Reader/Completion/Input/Lifecycle roles are non-owner, NOINHERIT, exact privilege-validated and cannot edit immutable grant payloads, policy or business status/history/schema DDL. Runtime roles do not receive audit SELECT; default PostgreSQL temporary/system privileges are not removed. Real criteria/provenance/human review, initial grant issuance/policy management, signed capability mapping, trusted input-supplier authorization, versioned APIs/BFF, provider/session reconciliation delivery and production privacy/retention/restore remain open. No environment blocker remains; Phase 1 stays open. Next recommended request: reviewed versioned isolated review/completion/decision/lifecycle API and authority/reconciliation integration design before registration; shared activation and publication remain separate.

## Offline review eligibility and reviewer-lifecycle contracts — 2026-12-16

Delivered [ADR 0029](architecture/decisions/0029-offline-review-eligibility-lifecycle.md), the [offline runbook](deployment/offline-review-eligibility-lifecycle.md), three application files and two deterministic test files atop `4e172fc`. Policy criteria/reasons, evidence references, findings and bundles use bounded copied immutable collections and format-1 canonical/UTC digests. Pure completion/approval eligibility checks exact policy selection/input/seller bindings, positive findings, evidence metadata/expiry, fresh trusted administrator authentication, separate signed/current capabilities, finite scope/coverage, conflict/human independence and current enrollment generations/revisions. Completion proposals have explicitly bounded validity and never mutate a SellerProfile or legacy readiness flag.

Lifecycle contracts cover the complete seven-state/six-action matrix, independent proposer/reviewer/target identities and human references, scoped finite authority and exact expected revisions. Independent reviews pin the target/generation/MFA boundary and both operators' authority generations/revisions. Denial-only suspension/revocation can act without target cooperation, clear MFA/review eligibility and merely propose disable/session-reconciliation flags. Recovery requires MFA strictly after suspension followed by new independent review; Revoked is terminal. No grant, session, provider or audit side effect occurs.

Executed: Release solution build passes with **zero warnings/errors**; **233 deterministic .NET cases pass, zero skips**, including **79 new offline cases**. Coverage includes all 42 lifecycle combinations, missing/nonactive policy, evidence/finding/binding denials, constructor/collection bounds, canonical digest ordering and UTC normalization, copied snapshots, >2^53/lossless revisions, exact MFA/expiry boundaries, overflow, conflicts, same-human alternate accounts, authority expiry/revocation/re-enrollment and privacy-safe ToString output. Existing **eight command API/PostgreSQL** and **eight persistence/read PostgreSQL** regression cases pass, with owned fixture cleanup. These use the unchanged legacy paths; they do not validate persistence of the new contracts. All **214 relative links** in changed Markdown resolve; RC IDs, source-only offline boundary, disabled zero-client shared Admin, empty production reasons, secret-pattern and diff checks pass. No Node/web/native build, provider/browser lifecycle, new PostgreSQL model/role/lock test or hosted pass is claimed.

All new snapshots remain trusted inputs, not proof of signatures, human mapping, policy approval or evidence provenance. Positive completion only supports Satisfied findings; actual nonapproval rationale, real criteria/evidence/human separation/validity and named operators remain unapproved. New offline capabilities are not shipped JWT roles or changes to the four-bit verification mask. Existing services/endpoints/BFF/schema/provider/shared configuration, default-empty production reasons and disabled shared Admin are unchanged. No DI, token parser, I/O, global operation uniqueness, receipt/replay storage, transactional audit or concurrency guarantee is introduced. The [RC matrix](testing/review-policy-completion-reviewer-lifecycle.md) records partial offline evidence only; Phase 1 remains open.

Next recommended request: unregistered disposable PostgreSQL policy/input/completion/lifecycle/audit persistence with reserved global operation binding, coordinated input invalidation/multi-actor locks, migration/rollback and least-privilege/concurrency tests. Keep shared migrations, runtime APIs/BFF, real criteria/evidence/enrollment/activation and publication separate. Operational/session/key/backup/retention and physical-device/release gates remain open.

## Review-policy/completion and reviewer-lifecycle design — 2026-12-16

Delivered [ADR 0028](architecture/decisions/0028-review-policy-completion-reviewer-lifecycle.md), the [design contract](security/review-policy-completion-reviewer-lifecycle.md), [20 planned RC cases](testing/review-policy-completion-reviewer-lifecycle.md) and an [open operator decision register](deployment/review-policy-reviewer-lifecycle.md). This is a documentation-only slice atop `631f6a8`; no runtime contracts/services, migrations, endpoint/BFF, provider/shared configuration, business or reviewer changes. ADR 0027's executed fixture evidence remains historical and cannot establish real policy suitability or human lifecycle readiness.

The design replaces boolean-only readiness conceptually with immutable policy versions, independent review-input revisions and provenance-bound completion records. Approval would require a current effective completion with matching policy/input/seller revisions, current completing/deciding authorities/conflicts and recommended distinct accountable humans. The distinct-human requirement, actual criteria/evidence/reasons, validity/retention and named operators remain explicit owner decisions, not approved policy. Existing four permission bits grant no new completion/lifecycle/policy authority. Enrollment, independent scope/grant approval, finite expiry, denial-only emergency suspension, recovery/re-enrollment and provider/session reconciliation are specified separately from verification decisions.

Documented gaps include the absence of policy/completion/audit references, lifecycle/human mappings and input-invalidation paths in current schema; the current five-field decision request and encrypted intent cannot pin the proposed review binding. A later versioned contract and coordinated locking/privilege upgrade across all writers are required. Exact historical current-read/original-actor replay and minimal receipts remain intact; stale completion or later revocation cannot silently reverse a committed decision. Stores remain unpublished, shared Admin disabled and production reasons empty.

All RC-01 through RC-20 are planned/unexecuted. Executed validation passes: **216 relative links across 16 Markdown-only files**, unique consecutive RC IDs, source model/readiness/replay/lock-order consistency, the four existing permission bits/five transitions, default-empty production reasons, disabled shared Admin with zero clients, secret-pattern and diff checks. No build, Node/.NET/PostgreSQL/browser/native tests, real enrollment, evidence collection, operator rehearsal or new hosted pass is claimed. No environment blocker prevents design delivery. Phase 1 remains open.

Next recommended request: implement pure offline policy/input/completion eligibility and reviewer-lifecycle transition contracts with deterministic synthetic tests, without DI/I/O/persistence/routes/provider changes. Disposable persistence/concurrency, isolated APIs/BFF, full real generated lifecycle/browser validation and owner-reviewed actual policy/activation follow separately. Operational/session/key/backup/retention, physical-device/release and publication gates remain open.

## Complete real Admin command-browser validation — 2026-12-16

Delivered [ADR 0027](architecture/decisions/0027-real-admin-command-browser.md), the [runbook](deployment/admin-command-browser.md), ten combined command-browser phases and a separate CI step. `--bff --postgres --commands` uses genuine generated Keycloak password/TOTP MFA and independently verified signed roles through production Next.js, scoped localhost TLS, actual YARP/Kestrel and three non-owner PostgreSQL runtime logins. Only the generated reviewed client/reviewer gains four roles; a second generated reviewer has genuine MFA/read-only roles. Ordinary provider/read modes retain read-only role mappings. No runtime application, migration, dependency or shared configuration changes were needed.

Executed locally on the working tree atop `52cc824`: **all ten combined phases passed, zero skips**, with Keycloak **26.4.7**, Chromium **159.0.8154.6**, PostgreSQL **17.7**, production Next **16.5.1** and .NET **10.0.11** on Windows. Exactly **nine** generated audit events match the expected operation set and ordered state/revision/actor/case/tenant/reason/assurance chain after workflow steps. All five edges, concurrent same-intent confirmation, competing HTTP revisions, stale drafts/review readiness, current-read-only exact replay, new-command denial, committed grant revocation and independent original-actor receipt access pass. Complete unrelated business/settings/member/case rows remain identical, hidden sellers unchanged and stores Unpublished. Actual three-role privilege boundaries are rechecked.

The owned TLS edge drops a genuine successful response after API/PostgreSQL commit, refuses one request before forwarding, or holds a successful response while the owned Next process is actually terminated/restarted with the same encrypted database/key. Explicit original receipt checks and exact-binding retry recover without extra events; missing receipt stays uncertain, and reload/restart do not dispatch. Final real provider logout/fresh MFA and known-reference receipt-only lookup show original revision separately from current state. Genuine read-only/public-realm/forged tokens reject commands; Admin tokens reject Seller routes directly and through YARP. Browser HTML/storage/requests and bounded child diagnostics expose no credentials/private marker text; narrow layout and cleanup pass. No screenshot/HAR/trace/raw exceptions are retained.

The first combined attempt passed eight phases then timed out switching to the second reviewer: local grant-revocation cleanup had left the first actor's provider SSO intact. The driver now completes genuine provider logout before a different actor signs in; fixed nonprivate checkpoints were added. The subsequent complete run passed all ten phases and owned cleanup. Earlier failed phases are not counted as successful runs. Real rate/freshness settings were not relaxed; the gate waits for ordinary limiter windows.

Executed regressions: Release solution build **zero warnings/errors**, **154 deterministic .NET tests**, **eight command API/PostgreSQL cases**, **eight persistence/read PostgreSQL cases**, **29 Admin + 39 Seller/fixture Node cases (68 total)**, the preserved **nine genuine MFA scenarios plus ADMIN_READ_API_PASS** and all **15 real PostgreSQL read-browser phases** pass with no skips. The latter retains database/privilege/identity outage, session-key loss, real signing rollover and bounded-request/429 checks; its two fail-closed rollover exchanges preceded successful explicit renewal. Admin type check and production build pass. The combined gate reused the existing unchanged production Admin build; the subsequent build and read gate also passed. Four new Node cases cover generated role isolation and exact owned edge routes. CI is configured with a 25-minute job limit; hosted success is not claimed. JavaScript syntax/diff checks and all **177** changed Markdown relative links pass. Final owned PostgreSQL/provider container and private artifact inventories are empty. No Seller/native build, controlled eight-phase browser or five-case lifecycle rerun is claimed because their sources were unchanged.

Phase 1 remains open. Edge-level response loss after real commit is not PostgreSQL server power-loss/SQL commit-ack interruption. This is generated synthetic review readiness/reasons/conflict setup, not managed human review/enrollment. Whole-driver hard-kill/orphan recovery, emergency key removal, production logging/rate/abuse/session/key/backup/retention, shared activation, physical-device/release and publication remain open. Next recommended slice: reviewed design of real verification criteria/evidence/current-revision review completion and independent reviewer lifecycle/operator controls; keep those implementations/activation separately requested. Earlier sections retain their delivery-time boundaries.

## Isolated Admin BFF decision intents — 2026-12-16

Delivered [ADR 0026](architecture/decisions/0026-isolated-admin-bff-decisions.md), the [BFF runbook](deployment/admin-command-bff-isolated.md), guarded server-rendered prepare/confirm/result pages and explicit receipt/retry/discard/reference actions. `ADMIN_WEB_COMMANDS=1` requires the exact generated `ADMIN_COMMAND_FIXTURE_ID`; default mode returns 404 for decision surfaces and preserves its read-only API allowlist. A separate typed transport sends server-held tokens only to fixed command/context/receipt paths, with five-second/16 KiB limits, closed schemas/errors and lossless revisions. No backend/provider configuration, shared credential/database or business migration changes.

An Admin-only SQLite intent table encrypts immutable target/case/revision/status/action/reason/operation bindings and minimal receipts with metadata-bound AES-GCM. Session/intent indexes are hashes. Transactional capacity admission and version-checked send claims work across processes; session deletion triggers remove its intents and late completions cannot recreate them. Five-minute/session expiry and 20-per-session/100-total caps do not evict uncertain work. Duplicate matching preparation reuses a reference; unresolved target work cannot silently get a new operation. Session/target loss, key/ciphertext failure and explicit discard clear private payloads. Sending keeps a 15-second lease for concurrent-worker safety; reads after expiry normalize to Uncertain, never Prepared/automatic send.

Explicit confirmation rechecks fresh compatible context/live unchanged identity and requires exact Origin/session/action/target/intent CSRF plus an unchecked confirmation. Invalid forms deny without logging out a valid session. GET/reload/restart never dispatch, a stale context preserves exact facts for comparison, and an ambiguous outcome offers explicit receipt check/same-binding retry only. Missing receipts are not noncommit evidence; a later denial cannot erase earlier uncertainty. Known-reference lookup creates a receipt-only, nondispatchable intent after fresh authorization. Original receipts and current status are displayed separately. Root invalid-session redirects preserve cookie-clearing headers on authorization loss.

Executed on the working tree atop `9bc7234`: Admin type check/production build pass; **29 Admin + 35 Seller/fixture Node tests pass (64 total, zero skips)**, including 20 new encryption/protocol/CAS/workflow cases and actual independent-process claims. **Eight controlled production Next/Chromium browser phases pass** with owned TLS, a synthetic HTTPS API and direct encrypted session setup. They cover default-off, deliberate prepare/confirm, cross-Origin/target/action/session and malformed form denial, one concurrent send, lost response/readback, explicit identical retry, stale comparison/discard, real Next process loss after controlled commit, session/logout/reference/revocation privacy and responsive layout. No combined provider/.NET/PostgreSQL command result is claimed from this gate.

Regression evidence: **154 deterministic .NET tests**, **eight actual API/PostgreSQL command cases**, **eight standalone PostgreSQL persistence/read cases** and **15 real-provider/TLS/Next/YARP/Kestrel/PostgreSQL read-browser phases** pass independently. Backends and Seller source were unchanged, so no new .NET/Seller/native build, standalone nine-case MFA/API or five-case lifecycle rerun is claimed. Existing production backend artifacts were reused. CI includes the controlled command UI gate; no hosted success is claimed. The new browser fixture initially exposed a select-label association, corrected before passing. Only fixed diagnostic categories/statuses are emitted, with no private screenshots/HAR or raw exceptions.

Phase 1 remains open. Real command-role/MFA/network/PostgreSQL browser integration, real policy/evidence/current-revision completion, reviewer lifecycle, distributed session/key/backup/retention, emergency key removal, full infrastructure orphan recovery, operational activation, physical-device/release and publication remain open. The [AD matrix](testing/admin-decision-workflow.md) distinguishes controlled BFF evidence from independent actual API/read-stack proof. Next recommended slice: execute the complete generated Keycloak command-role/MFA → BFF → TLS/YARP/Kestrel → three-role disposable PostgreSQL command-browser gate with exact effects, concurrency, uncertainty/receipt recovery, revocation and cleanup. No shared or real decision activation follows automatically.

## Isolated Admin command/context/receipt APIs — 2026-12-16

Delivered [ADR 0025](architecture/decisions/0025-isolated-admin-command-api.md) and [runbook](deployment/admin-command-api-isolated.md). The separate default-off command gate requires VerificationTesting, one exact generated localhost realm/client/schema/three-role profile and a disposable admin_disposable database. It registers strict decision-context, command and original-actor receipt routes only when explicitly enabled. Startup checks actual role ownership/membership/schema/table/column privileges; no owner connection/fallback or runtime repair is available. Queue/context stays SELECT-only without ledger access; receipts use another read-only role and decisions use the existing narrow non-owner writer privileges.

Closed streamed JSON rejects unknown/duplicate/escaped aliases, nested/non-string values, malformed UTF-8/UUID/command/reason and noncanonical/overflow revision strings. New context/receipt DTOs preserve full Int64 revisions as strings and minimal UTC-microsecond receipts; current read schema is unchanged. Command roles intersect current grants under operation/grant/declaration/seller/case locks, with time sampled after waits, exact expected revisions and atomic state/event changes. Typed reviewer/target/conflict outcomes map to fixed no-store errors. Exact recorded replay/receipt requires current read/conflict-free original actor binding; command permission/reason retirement cannot rewrite a prior receipt. New decisions still require current command permission/reason and exact review readiness. The production read policy remains default-empty; only the gated command service constructs four artificial fixture codes.

Executed on the working tree atop `770aa56`: Release solution build passes with **zero warnings/errors**; **154 deterministic .NET tests pass, zero skips** (32 new); **eight new disposable command API/PostgreSQL scenarios pass, zero skips**, plus **eight existing PostgreSQL persistence/read cases pass**. EF reports no pending model changes. **44 Node tests pass** (35 Seller/fixture + 9 Admin). The preserved real-provider gate passes **nine MFA scenarios plus ADMIN_READ_API_PASS**; all **15 PostgreSQL read-browser phases** through actual Next/TLS/YARP/Kestrel/Keycloak pass separately. No hosted result is claimed. No web source changed; prior production Next builds were reused by the read gate, and no web/native build or five-case lifecycle rerun is claimed for this slice.

The new command scenarios use WebApplicationFactory/TestServer and synthetic RSA-signed JWTs with real PostgreSQL/three roles. They prove all five edges, hidden-target context/commands, stale approval readiness, exact/current-read/original-actor replay and receipt semantics, reason retirement at the adapter, concurrent winners/duplicates and changed bindings, invalid/media/known/unknown-length request bounds, closed output schemas and actual 429, audit/state-trigger rollback, actual lock timeout/retry, committed grant revocation during waits, startup/role denial and >2^53/Int64 boundaries. Complete unrelated business/private settings/case/member rows stay identical and stores unpublished. Tests provision only generated review-ready facts; no reviewer completion endpoint is added. The driver suppresses raw private diagnostics and removes its exact labeled PostgreSQL container.

API execution has a ten-second linked deadline, two-second lock timeout and five-second SQL statement limit; failures/cancellation can still mean uncertain completion. Command contexts disable detailed/sensitive EF logging, use a null logger factory and command-profile hosting request diagnostics are filtered; production sink/abuse/retention policy is not established. The [AD matrix](testing/admin-decision-workflow.md) records only executed portions of AD-01–10/16/17. Real Keycloak command roles, network/gateway command transport, forced commit-ack/socket loss, durable BFF intent CAS/forms/uncertainty and AD-18 operator readiness remain open. No real criteria/reviewer/decision, shared data/configuration/client activation, schema migration, release or publication changes. Phase 1 remains open; no environment blocker prevents this slice.

Next recommended slice: isolated Admin BFF intent persistence and deliberate prepare/confirm, minimal receipt readback and explicit uncertain-result recovery; then real provider/Kestrel/YARP/PostgreSQL/browser command validation with generated identities/synthetic reasons only. Managed real evidence/review-completion policy, reviewers, operations and activation remain separate.

## Isolated Admin decision-command/BFF design — 2026-12-16

Delivered [ADR 0024](architecture/decisions/0024-admin-decision-workflow-design.md), the [proposed command workflow](security/admin-decision-workflow.md) and [18-case AD acceptance matrix](testing/admin-decision-workflow.md). This is the design-only next slice recommended after `a7dafe1`, with no code/runtime/configuration changes. It fixes closed context/command/receipt schemas, decimal-string revisions beyond JavaScript's safe integer range, target/actor-derived facts, command-permission intersections, current locked authorization and minimal receipt/error mappings. Production reasons remain empty; only a future generated fixture may inject the four explicit synthetic mechanics codes.

The BFF design uses deliberate prepare/confirm with session/action/target-bound CSRF, encrypted five-minute intents and durable compare-and-set send claims. Conflict handling never advances an old revision; uncertain completion requires explicit receipt lookup and deliberate same-binding retry. Logout/authorization/session/key loss clears local payloads; a known operation reference permits original-actor readback only after fresh authentication. No silent command replay follows sign-in, GET, restart or timeout. Exact recorded replay uses current read authorization and original actor binding, even after command permission/reason retirement; new operations still need current command permission and supported reasons. The queue reader remains ledger-free/SELECT-only, with separate proposed receipt-reader and writer roles.

Source review found explicit future gaps: no standalone receipt query or command/context route, coarse Denied/InvalidDecision results, no persistent intent CAS and no real current-revision review-completion workflow. Approval cannot be enabled by a checkbox. The operator register leaves review/evidence/reason policy, independent reviewer lifecycle, database/audit operations, domain/session/key/backup recovery, privacy/rate/abuse controls, emergency key removal, forced full-stack cleanup and rollback open. All AD-01 through AD-18 cases are planned/unexecuted; earlier read/policy/database/MFA results are historical foundation evidence only.

Executed validation: documentation links/unique AD IDs, exact five source transitions, four permission flags, existing six-field receipt, unregistered decision writer/routes, default-empty reasons, disabled zero-client shared Admin template and Markdown-only/secret/diff scope. All 146 relative links across 14 changed Markdown files resolve, all 18 AD IDs are unique/consecutive, and all five source edges match the design. No build, Node/.NET/PostgreSQL/browser/native suite or operator sign-off was run or claimed for this documentation-only slice. Shared data/clients/reviewers, stores and publication remain unchanged. Phase 1 stays open; no environment blocker prevents design delivery.

Next recommended request: implement the isolated command/context/receipt API with typed outcomes, separate reader/receipt/writer connections and deterministic/disposable PostgreSQL tests using generated identities/synthetic reasons only. BFF intent/forms/browser commands and real activation remain later requested slices.

## PostgreSQL-backed Admin full stack and operational failures — 2026-12-16

Delivered [ADR 0023](architecture/decisions/0023-postgres-admin-full-stack-operations.md), the [operations runbook](deployment/admin-postgres-operations.md) and CI gates. The new `--bff --postgres` mode creates a fresh labeled PostgreSQL 17.7 container, migrates/seeds a generated schema through a fixture owner and serves actual API requests under a separate SELECT-only login. Production Next.js, scoped TLS, YARP, Kestrel, genuine Keycloak MFA/JWTs and PostgreSQL queries form one browser path. Runtime current_user/privilege denials, direct scheme isolation and exact business-row snapshots protect all ten business tables, private settings, cases/status/revisions, zero ledger events and unpublished stores. No owner connection enters API request DI; fixture controls remain stdin-only.

Executed on the working tree atop `6d93240`: **15 PostgreSQL-backed BFF browser phases passed**, including all original nine phases plus database stop/restart, SELECT revocation/restoration, session-key loss/full MFA, cold identity outage/local logout/recovery, real provider RSA signing rollover and invalid-CSRF/cursor/API request bursts. The API limiter returns 429 during 65 invalid authenticated queries; 24 invalid-CSRF submits deny without adding session/login records. No credentials/reviewer/private markers appear in inspected HTML/storage/responses or bounded process diagnostics. Rollover observed a denied exchange and denied current-access attempt while independent key caches refreshed, followed by successful explicit full MFA under a different independently verified signing kid. No silent application retry was added.

**Five real-container lifecycle scenarios passed**: injected wrong-label/deletion-error refusal with explicit recovery, success, assertion failure, deadline and cooperative interruption. Three cleanup unit cases include marker/sibling/symlink refusal; one provider unit case restricts the exact generated signing component. **35 Seller/fixture + 9 Admin Node tests passed (44 total, zero skips)**. Both web type checks/production builds pass. Release solution build passed with zero warnings/errors, **122 deterministic .NET tests passed**, **8 existing PostgreSQL tests passed**, and EF reports no pending model changes. The preserved provider/API gate passes **9 MFA scenarios plus ADMIN_READ_API_PASS**. The preserved **9-phase SQLite BFF browser gate also passed** against the rebuilt cookie fix. No hosted result is claimed.

Failure tests found and fixed a real Admin cookie edge: server-component redirects could discard invalid-session clearing headers. The request boundary now issues the redirect itself, preserving HttpOnly-cookie deletion; both corrupt ciphertext and actual lost-key restart are tested. Fixture iterations also exposed a JavaScript variable collision, Docker changing an ephemeral host port after restart, an overlong provider realm ID and case-varying Docker missing-resource output. Exact owned leftovers from failed setup/locked-SQLite cleanup were verified and removed; no unrelated resource was removed. Stable loopback database ports, bounded distinct realm IDs, owned Windows process-tree shutdown and new internal web ports make recovery checks address the intended processes.

Phase 1 remains open. Windows interruption evidence uses cooperative IPC into the same handler, not TerminateProcess/SIGKILL; POSIX SIGTERM is configured but unexecuted locally. Wrong-label/removal errors are injected at the command boundary around real owned containers. Hard-kill/full-browser orphan recovery, emergency old-key removal, managed real enrollment, distributed sessions/keys, deployment domains/readiness, production logging/abuse/retention and release remain open. Shared services/databases/clients/reviewers, command registration, production reasons, decisions and publication are unchanged. Next recommended slice: separately requested design of the isolated Admin decision-command/BFF workflow and operator acceptance criteria before implementing writes or activating real reviewers.

## Isolated Admin BFF and review UI — 2026-12-16

Delivered [ADR 0022](architecture/decisions/0022-isolated-admin-bff-review-ui.md), the separate `apps/admin-web` Next.js app and [isolated runbook](deployment/admin-bff-isolated.md). The app requires an explicit isolated flag and generated HTTPS localhost realm/client. Tokens stay in an independently keyed encrypted server database; cookies are Secure/HttpOnly opaque handles. Sign-in and logout require exact Origin and action/handle-bound CSRF. OIDC state/nonce/S256, signed access/ID profile and current API coverage are validated before creating a session. ID/refresh tokens are not persisted, renewal is deliberate full MFA, and local logout precedes provider I/O.

Server-rendered queue/detail views use only the bounded GET API allowlist and minimal projections, with escaped labels, opaque pagination, responsive layout and generic empty/unavailable/expired states. API 401/403 ends the local session; failures render no old cards. The session deadline is the earliest token expiry, five-minute assurance, ten-minute idle and thirty-minute absolute cap. The original store implementation is extracted into `packages/web-session` without changing Seller behavior; Admin has independent keys/database/cookies, and guarded updates cannot resurrect removed session rows. No business command, policy, reviewer/provisioning, publication or shared activation surface is added.

Executed: both Admin and Seller type checks/production builds pass; **9 Admin + 31 Seller/fixture Node tests pass (40 total, zero skips)**; Admin production dependency audit reports zero vulnerabilities. Backend Release build passes with zero warnings/errors, **122 deterministic .NET tests pass**, **8 real PostgreSQL tests pass**, and EF reports no model changes. The preserved `--api` runner passes all **9 real MFA scenarios plus ADMIN_READ_API_PASS**. The new **`--bff` runner passes 9 browser phases** through production Next.js, scoped TLS, actual Kestrel API and YARP: anonymous/CSRF/callback denial, full browser MFA, private queue/detail/paging/conflicts, escaping/responsiveness/outage, process restart/restoration, revocation, injected record expiry/full renewal and protected local/provider logout. Assertions cover no credentials in HTML/storage/browser requests and unchanged business graph/policies/status/revisions/audit/publication. Business fixtures use isolated SQLite; PostgreSQL/SELECT-only evidence is a separate executed gate. CI includes both browser modes; no hosted result is claimed here.

Early checks caught an external-module bundler root, Playwright's separate request-client CA trust and Referrer-Policy `no-referrer` causing Origin:null on normal form POSTs. Corrected roots, CA-scoped probes and strict-origin policy while keeping exact-Origin/CSRF validation. Final length review rejects newline-suffixed CSRF handles/UUIDs. Only fixed diagnostic categories are emitted, with no screenshots/HAR/private exception bodies. Normal failed/successful runs stop owned processes and remove their labeled provider/private directory; shared services, main realm/business data, secrets and unrelated clients remain unchanged.

Phase 1 remains open. Next recommended slice: disposable full-stack PostgreSQL-backed Admin read validation and remaining operational failure/privacy gates. Managed real enrollment/recovery, distributed session/key storage, metadata/IdP outages and rotation, forced interruption/tamper cleanup, business review criteria, command workflows, activation and release/publication remain separate. Localhost ports do not isolate cookie domains; this trusted fixture uses separate cookie names/keys and clears only its own cookies, with origin-scoped cache/storage clearing. Real deployment requires separately reviewed domain/session isolation.

## Isolated .NET Admin authentication and verification reads — 2026-12-16

Delivered [ADR 0021](architecture/decisions/0021-isolated-admin-verification-reads.md) and the [read API runbook](deployment/admin-verification-reads.md). A named VerificationAdmin scheme validates exact HTTPS issuer/client/API audience, RS256 signature, duplicate/raw claim types, MFA/freshness/session profile and API-scoped client read roles. Identity document fetches are limited to exact realm metadata/JWKS URLs without redirects. Public/Admin schemes stay separate, and rate-limit identity partitions use issuer plus subject. The feature defaults off and rejects enabling outside the VerificationTesting environment; no shared provider/app configuration is changed.

Two GETs provide minimal eligible-case pages/detail. Current database read grants and independently reviewed conflict coverage are required on every request. Founding-owner, submitter, related-business and ineligible cases are filtered before pagination; direct hidden/unknown targets return the same 404. Bodies/unknown/duplicate query fields reject. Responses contain only case/seller IDs, display label, status, revision and creation time, with no-store headers. Encrypted ephemeral cursors bind reviewer, grant/declaration revisions, position and expiry. PostgreSQL reads use a consistent read-only snapshot; a separate SELECT-only role cannot write or read private profiles/policies/ledger. No commands or decision writer are registered, and no migration is added.

Executed final checks: Release solution build passed with **zero warnings/errors**; **122 deterministic .NET tests passed, zero skips** (18 new); **8 real PostgreSQL tests passed, zero skips**; **31 Node tests passed, zero skips**; EF reports no pending model changes. The digest-pinned Keycloak/HTTPS/Chromium runner passes all **9 MFA scenarios** plus **ADMIN_READ_API_PASS**, using genuine provider access/ID/public tokens with actual .NET HTTPS discovery/JWKS, authorization, queue/detail/privacy/pagination, scheme isolation, revocation and no-business-write assertions. Its SQLite business fixtures and the separate real PostgreSQL query/privilege tests are layered evidence; no combined gateway/Kestrel/PostgreSQL browser run is claimed. CI is configured for the same API gate; no hosted result is claimed here.

Initial tests caught a non-translatable record projection, a standalone console host content-root assumption and a public negative-control audience mismatch. Corrected each before final validation. One intermediate Windows build retried files held by an owned running test host; the final sequential build was clean. Tokens/CA evidence enter the test console through bounded stdin, private exceptions are suppressed, and only fixed stages/outcomes are returned. Provider containers and private certificate directories were removed after failed/successful runs. Main realms/clients, shared business data, credentials, existing publication state and signing/release operations are unchanged.

Phase 1 remains open. Next recommended slice: isolated Admin web BFF and read-only review UI with server-held tokens, deliberate login/logout, protected session actions and gateway integration. Production review criteria, decision routes, managed real enrollment, activation, cursor/session key sharing, metadata/key rotation/outage recovery, forced cleanup/tamper and operational privacy/abuse controls remain separate. In-flight read snapshots may serialize before concurrent revocation; subsequent requests observe committed changes.

## Disposable administrator browser MFA — 2026-12-16

Delivered [ADR 0020](architecture/decisions/0020-disposable-administrator-browser-mfa.md), a [runbook](deployment/administrator-mfa-gate.md), test-only realm/token contracts and an owned Keycloak/HTTPS/Chromium runner. Keycloak 26.4.7 is pinned by image digest; the observed Chromium version is 159.0.8154.6. Generated confidential clients require S256 and disable password/service-account/implicit/offline/refresh grants. Minimum ACR maps to LoA 2, with zero-age password/OTP stages and no cookie shortcut. Real signed claims are verified using the exact HTTPS issuer/JWKS, client/audience/type, assurance, bounded timestamps, callback state/issuer and separate ID-token nonce/subject checks. No tokens, OTPs, seeds, private provider bodies, browser traces or screenshots are emitted.

Executed locally: **9 live provider/browser scenarios passed** on a fresh owned container: unenrolled user blocked before setup completion; wrong OTP denied and correct MFA completed; old OTP/lower-ACR/SSO could not bypass both factors; silent SSO denied; full renewal with fresh authentication; ID/access/nonce/forgery/issuer/client boundaries; valid alternate-client password-only SSO still required full privileged MFA; real public token and disabled password/service-account grants denied; genuine ten-second access token rejected after actual expiry plus thirty-second tolerance. Negative controls have independently verified signatures and nonce bindings. Provider version and generated reviewer subject are checked explicitly.

All **31 deterministic Node tests passed, zero skips**, including seven new synthetic-signature/claim/TOTP cases. Seller web type checks and production build passed; production dependency audit reports zero vulnerabilities. The direct JOSE dev dependency is the same 6.3.0 already present through openid-client; no production dependency version changed. A separate hosted MFA job is configured; no hosted result is claimed in this local record. No .NET/backend/native check was rerun for this test-only slice; their earlier executed evidence below remains historical.

Intermediate runs failed during private proxy readiness, the server-info response bound and a disabled-grant HTTP status assertion. Corrected trusted proxy headers, a specific bounded metadata allowance and 400/401 rejection handling; successful rejection still requires a provider error and no token. Both failed and successful runs removed their owned container/private certificate directory. Shared services, main realms/clients, business schemas, real reviewers, .NET routes/DI and unpublished stores are unchanged; the real admin template remains disabled with zero application clients.

Final review: 85 relative documentation links resolve, production dependency versions are unchanged, and no runtime host imports the fixture verifier. Exact generated-realm path scoping, including raw/encoded traversal rejection, has deterministic coverage. Bootstrap renewal is exercised without retrying a business command. After the final live run, no MFA-labeled containers or private fixture directories remain.

This closes disposable provider/browser proof, not Phase 1 or activation. Five-minute stale/future authentication boundaries use deterministic synthetic signatures; the live expiry proof uses a shorter valid lifetime. Forced interruption, ownership tamper and cleanup-failure injection, managed enrollment/recovery, key rotation and production operations remain unexecuted. Next recommended slice: isolated .NET administrator authentication and a read-only verification API with current grants/conflicts. Decision endpoints/BFF, real reviewers/client activation, production review criteria and publication remain separate.

## Disposable verification persistence — 2026-12-15

Delivered [ADR 0019](architecture/decisions/0019-disposable-verification-persistence.md) and the [database runbook](deployment/seller-verification-database.md). Migration 20261215102004 adds revision zero without resetting existing statuses, one current case per seller, exact-identity grant/conflict snapshots and a constrained ledger with globally unique operation IDs and unique seller revisions. No cases/grants/reviewers are automatically seeded. Onboarding explicitly writes revision zero for PostgreSQL and SQLite regressions.

The unregistered adapter locks operation → current grant → current declaration → seller → case, derives owner/tenant/submitter from persisted relationships, samples time after waits and re-evaluates policy inside the transaction. It commits the status/revision update with exactly one ledger event. Exact authorized replay returns the same minimal receipt with no new event; changed actor/target/case/revision/command/reason conflicts or denies an inaccessible target. Current read permission is sufficient for readback, but fresh authentication and current conflict coverage remain required. Approval requires review completion bound to the current revision; reopening cannot reuse an earlier review. PostgreSQL microsecond precision is applied before initial receipt return.

Executed locally: Release solution build passed with zero warnings/errors; **104 deterministic tests passed, zero skips**; **7 real PostgreSQL 17.7 tests passed, zero skips** through `node scripts/test-verification-database.mjs --no-build`; EF reports no pending model changes. Tests exercise additive migration of an existing Verified seller without reset, repeat migration and disposable down/up, all five edges, fresh review after reopening, exact state/event counts, concurrent different commands and simultaneous duplicates, changed operation bindings, read-only replay and revocation, founder/submitter/related-business denial, actual lock-wait revocation and assurance expiry, audit/state failure rollback, non-owner audit/grant/schema denial and foreign-business isolation. The fresh owned container was removed on successful and failed test runs. CI runs the same gate; no hosted result is claimed here.

Intermediate checks found and fixed onboarding's omitted revision column and a .NET/PostgreSQL receipt timestamp precision mismatch. Shared development services/databases, main realm/business data, clients and credentials were never used by this gate. There are no admin routes, DI registration, trusted token/MFA adapter or real reviewers/approvals. Production reason configuration remains empty. Runtime credentials can insert audit/state through trusted application code; they cannot rewrite/delete the ledger or provision meaningful authorization facts. This is not cryptographic audit integrity or protection against compromised database operators.

Phase 1 remains open. Next recommended slice: disposable real-provider administrator browser MFA/assurance/freshness validation, including password-only/SSO downgrade denial, using generated realms and identities only. Reviewer provisioning/lifecycle, API/BFF, real activation, audit retention/recovery and production operations remain separate. Abrupt host termination, forced runner kill and cleanup-failure injection have not been exercised; VA-19 remains partial.

## Pure verification decision policy — 2026-12-15

Delivered [ADR 0018](architecture/decisions/0018-pure-verification-decision-policy.md), the five-edge Domain transition table, Application command/case/authentication/grant/conflict/proposal contracts and a synchronous offline evaluator. It enforces exact administrator identity/audience/client facts, bounded assurance/freshness, current read and command-specific permissions on both grant/claim sides, independent conflict review, self-decision denial, eligible target/case/revision, supported command-bound reasons and approval review completion. Empty reason configuration denies every proposal; test reason codes are synthetic only. Conflict collections are frozen copies, and string representations suppress private data.

Success produces a proposal only. `SellerProfile`, persisted enum values, database model, endpoints, DI, provider templates, main business data, clients and unpublished stores are unchanged. Snapshots are trusted-input contracts, not proof of real signature/MFA validation or a persisted grant. Database locks, atomic audit, operation replay and real authorization adapters remain unimplemented; callers must not use an old proposal as write authorization.

Executed checks: final Release solution build passed with zero warnings/errors; all **104 deterministic .NET tests passed, zero skips**, including 35 new parameterized/fact policy cases; EF `has-pending-model-changes` reported no changes. The stricter issuer test initially exposed .NET percent-path normalization; the validator now rejects encoded realm paths and the complete suite passed after correction. No live MFA/PostgreSQL/admin/browser test was run or claimed for this offline slice. Public API regression tests in the deterministic suite passed. Documentation references, schema/config diff, privacy and staged changes are reviewed before delivery.

Phase 1 remains open. Next recommended slice: disposable PostgreSQL verification persistence with expected revisions, operation-bound replay/readback, current grant/conflict locks and atomic append-only audit under separate migration/runtime privileges. Production reason criteria, real provider MFA proof, API/BFF and admin activation remain separate authorizations.

## Verification administration design slice — 2026-12-14

Delivered [ADR 0017](architecture/decisions/0017-isolated-seller-verification-administration.md), the [reviewable design contract](security/seller-verification-administration.md) and a [19-case acceptance matrix](testing/seller-verification-administration.md). The design preserves public/admin issuer separation and issuer+subject identity, requires actual MFA/freshness plus current reviewer grants, specifies explicit conflict declarations to prevent known self-decisions, preserves the four existing enum values and defines five named transition edges. Future decisions require expected revisions, operation-bound replay/readback and an atomic append-only ledger under separate migration/runtime database privileges.

This slice changes documentation only. No provider template, client, secret, application code, migration, business record or store publication state is changed. The shipped disabled admin realm still has no app clients; its enrollment-only OTP configuration is not an executed login/MFA gate. The matrix is planned acceptance criteria, not tests that ran. Undeclared aliases, review/evidence criteria, MFA claim mappings/recovery, audit retention and production operations remain explicit limitations.

Executed validation for this slice: all 60 relative links across 12 changed Markdown files resolve; all 19 acceptance IDs are unique and consecutive; the documented enum order matches `Seller.cs`; the admin template remains disabled with zero clients; no non-documentation file changed; Git whitespace checks passed. Reviewed authorization, issuer separation, conflict coverage, private data and audit failure handling. No build, unit suite or live MFA/database/browser test was run or claimed for this documentation-only change. Phase 1 stays open. Next recommended implementation: pure verification command/state/revision/reason contracts and deterministic policy tests only; provider/persistence/API/BFF and real admin activation remain later separately requested gates.

## Native iOS complete setup validation implementation — 2026-12-14

Added a separate macOS CI setup gate against fresh real PostgreSQL 17/Keycloak/API/YARP resources, with generated identities, simulator-scoped HTTPS trust and independent SQL postconditions. The shared production Flutter test covers explicit setup commands, foreign slug/ownership denial, real concurrent revision recovery, secure-vault controller reconstruction and provider/local logout. XCTest owns native launch/browser prompts and observes Flutter's completion result; the original synthetic read-only gate stays separate. Main realm/business records and unrelated client settings are unchanged.

Observed **2026-12-14, 18:37 Asia/Singapore**: source `081005e` passed the [complete native iOS setup job](https://github.com/nexaconnect12-lab/merchora-platform/actions/runs/49263972717/job/151564800955). All 13 ordered phases completed; Flutter reported exactly one successful test after teardown, with no invalid reports or failure code. Independent SQL postchecks and exact single credential/code exchange/provider logout checks passed. The job completed its owned-resource cleanup successfully. This closes the simulator real-backend setup gate, not Phase 1 or release readiness.

Validated: actual system-browser PKCE; separate account/business/unpublished-store submissions; foreign slug/read/write denial; settings revisions one, two and explicit conflict recovery to three with optional clearing; native Keychain-backed controller restoration; provider/local logout, vault deletion and signed-out reconstruction. SQL requires exactly one added profile/seller/tenant/tenant member/store/store member/configuration, correct issuer/subject ownership, PendingVerification/Unpublished state, exact saved fixture settings and unchanged foreign grants/configuration. Main business data and client settings are unchanged.

Local checks passed: Flutter analysis and 49 unit/widget tests (one independent opt-in TLS smoke test skipped), 24 Node tests, backend build with zero warnings/errors and 69 deterministic .NET tests with zero skips, plus syntax/whitespace checks. Scoped HTTPS and pinned-Dart wire checks passed separately from native evidence. Source `081005e` also passed hosted backend/web/live security, Android builds and both native Android cases, unsigned iOS compilation and real iOS Keychain storage. The separate read-only iOS job initially failed before any authorization/credential/API request (provider/browser startup). Its isolated retry passed, including PKCE, private pagination, OS process restoration and provider/local logout. All seven jobs in [run 49263972717](https://github.com/nexaconnect12-lab/merchora-platform/actions/runs/49263972717) are successful after that targeted retry. The connector lacked Actions write permission; the retry used existing local repository authentication. Main business table counts were rechecked and remain zero for profiles, legacy grants, sellers, stores and tenants. Next recommended slice: review the isolated verification-administration workflow and privileged MFA gates for owner authorization. Physical iPhone/device, claimed-link, signing and production release work remain separate; no verification approval or publication is enabled.

### Earlier attempts and fixes

The paragraphs below record superseded attempts; their pending/failure statements are historical and do not replace the observed pass above.

Additional local evidence: a disposable PostgreSQL 17.7 container plus generated realm, HTTPS proxy and actual API/YARP passed S256 sign-in, read-only missing-profile checks, explicit account/business/store creation, foreign slug conflict/read/write denial, real stale-revision rejection and exact SQL postconditions. Owned resources were removed. This protocol-only preflight does not constitute native iOS execution. It exposed and corrected the fixture's Keycloak frontend URL: use the HTTPS origin because Keycloak appends the realm path. Its first attempt also used stale pre-activation standard-bin output; rebuilding current sources resolved that local prerequisite. Fresh backend build passed with zero warnings/errors; all 69 deterministic .NET tests passed with zero skips.

Hosted source `de34b18` has passed backend/web, live security, Android builds/unit checks, both actual Android native cases (one each, zero skips), unsigned iOS compilation, real iOS Keychain storage and the separate iOS read-only browser/process-relaunch/logout gate in run `49210089121`. Complete native iOS setup remains pending. Review also removed a helper-only race with Flutter's briefly displayed final signed-out widget: Flutter remains responsible for its explicit signed-out/vault assertions, while XCTest assists callbacks until the application stops. The setup runner now requires exactly one credential/code exchange and provider logout submission/callback. Revalidate this helper change on hosted macOS; no setup pass is implied.

That superseded setup attempt was cancelled after its XCTest browser helper timed out waiting for login fields: the app was foregrounded but had no sign-in controls, and no shared Flutter setup phase was recorded. This is a runner startup failure, not a setup pass. Replace the concurrent XCTest/Flutter-CLI arrangement with one XCTest-owned app launch of a dedicated native integration entrypoint. It runs the unchanged shared test, observes Flutter's post-teardown `allTestsPassed` plus exactly one successful result, and renders only a fixed pass/fail marker for XCTest. Production code and real API/SQL assertions are unchanged. The newer runner still needs observed hosted native evidence.

The completion wrapper switches to live engine frames only after the framework result is final, so XCTest can read its result UI after teardown. Setup assertions retain their original frame policy. This rendering detail was identified in pinned Flutter source review; runtime confirmation remains required.

Observed follow-up: both `83a7524` and `848b2af` reached real provider logout with one authorization, credential submission, code/token exchange and logout submission/callback, 22 API reads and no proxy/provider errors. Their XCTest completion-marker wait failed; independent SQL postconditions were consequently not executed. These are partial flow observations, not complete setup passes. The separate read-only iOS gate passed on `848b2af`; Android native cases and backend/web/live checks also passed. Replace screen-marker observation with a separate simulator-trusted loopback HTTPS control channel that reports only ordered phases and the actual framework result. It is schema/byte/time bounded, rejects private fields and never serves API/business responses. XCTest can handle callbacks and activate an already-running background app after provider logout while polling that result. Local Flutter analysis and 23 Node tests pass; a new hosted native run is still required.

Source `242d265`, run `49243182143`, passed backend/web/live security, Android builds and both native Android cases. The iOS setup check failed after control requests were rejected (zero recorded phases, nine invalid requests); it reached one real sign-in and 22 API reads but did not record provider logout submission or framework completion. Independent SQL checks were not executed. The queued read-only iOS job and the separate storage job were cancelled, so neither is a pass on this source. Local HTTPS and pinned-Dart wire preflights passed with process-scoped trust, separately from native iOS. Follow-up accepts standard JSON UTF-8 content types, records fixed rejection categories without payloads, validates the helper's control TLS chain/hostname using only the owned public CA for localhost:5544, and checks terminal status before querying transient UI. The native gate remains open pending re-execution.

Source `010e64e`, run `49250150682`, reached provider-confirmed logout but still failed completion collection. Control transport/content-type checks no longer rejected requests; twelve events failed the ordered-event contract with no recorded first phase, followed by a failed result report. This does not establish a native pass or executed SQL postchecks. The next correction makes every phase await its control acknowledgement through `tester.runAsync`, uses explicit UTF-8 JSON and permits a bounded cold-start TLS deadline before advancing; no setup/API assertion is removed. Flutter analysis and all 49 Flutter tests pass after this change (one independent opt-in TLS smoke test skipped).

Source `06dfb59`, run `49256813301`, recorded all 13 native phases through signed-out reconstruction and completion, with zero invalid control reports and exact single sign-in/code exchange/provider logout. Flutter's final framework result was nevertheless false, so XCTest correctly failed and SQL postchecks did not run. Preserve this distinction: the flow body completed, but the full native gate did not pass. The follow-up establishes XCTest-requested platform accessibility before `testWidgets` captures its semantics-handle baseline, without suppressing framework leak/invariant checks. A fixed failure-code classifier (bootstrap/missing-test/semantics/ticker/invariant/assertion/other) reports no raw framework details. Local Node checks now pass 24 tests; hosted native confirmation remains required.

## Repository inspection

Working directory: `D:\DevOps\merchora-platform`. Branch: `feature/product-studio-foundation` (already selected; no switch needed). Origin: `https://github.com/nexaconnect12-lab/merchora-platform.git`. Existing branches: main, develop, feature/product-studio-foundation and matching remote-tracking branches. Initial working tree was clean and contained only a one-line README. No earlier application code, role files or conflicting architecture documents existed.

The initial implementation session left the foundation uncommitted and performed no pushes, merges, resets or branch mutations. The owner subsequently authorized committing and pushing after each completed implementation slice. This first delivery packages the foundation together with the standing workflow amendment; Git history and the remote branch record its delivery state. Local build/test output remains ignored. No merges, resets or force-pushes are authorized.

## Delivered foundation

| Area | Implemented | Remaining |
| --- | --- | --- |
| Architecture | .NET 10 solution; domain/application/infrastructure/API layers; YARP host; ADR | Extract contexts only when justified |
| Studio | Tenant/store-scoped domain drafts, provenance, confirmed-fact protection, edit invalidation and explicit review approval | Persistence, capture, gallery and draft APIs in Phase 2 |
| AI/media | Provider-independent contracts, deterministic recognition, usage/cost metadata, versioned asset metadata | OCR/processing adapters, private storage, uploads, configurable provider selection and limits |
| Identity | Backend identity plus seller web confidential Code/PKCE/state/nonce/signature validation, server sessions and local/provider logout; exact local client enabled after Chromium validation | Other app sessions, refresh/back-channel logout, lifecycle/deletion, SMTP/social and admin MFA |
| Authorization | Owner-authorized private store creation; profile-linked store permissions plus current founding tenant ownership; legacy string-key grants inactive; revoked/corrupt grants denied | Invitations, staff, transfer and publication workflows |
| Database | Six additive migrations including verification revision/case/grant/conflict/ledger, applied/repeated in isolated fixtures; separate runtime audit privileges | Shared verification migration/activation, lifecycle workflows, policy history, retention/restore and legacy-table retirement |
| Infrastructure | Loopback PostgreSQL/Keycloak/API/YARP and seller web configuration; isolated Next/Chromium/Keycloak/business fixtures with cleanup | Production TLS, shared session architecture and administrator MFA validation |
| Web/mobile | Protected web/mobile setup/settings; complete native Android/iOS account/business/store/settings conflict flow, secure restoration and logout verified with real backend | Physical-device/release validation and production session architecture |
| Quality | 154 .NET, 8 command API/PostgreSQL + 8 existing PostgreSQL, 64 Node, 8 controlled BFF command phases and 15 real read-browser phases; earlier provider/native/lifecycle evidence | Combined real command-browser validation, real activation, production/forced-interruption operations, physical-device/signing/release gates |
| Documentation | Agreement, single roadmap, 13 roles, architecture/requirements, 14 modules, five platform guides, three channel integration plans | Update continuously as each later feature is delivered |

Backend account/store APIs, seller web foundation and explicit web onboarding/store setup/configuration editing are complete. Web setup is validated locally and on hosted Linux CI. Phase 1 remains incomplete: verification administration and separately reviewed physical-device/operational release gates remain. This is development evidence, not business verification, commercial activation or production release readiness.

## Build results

Executed `dotnet restore Merchora.slnx -m:1 -p:MSBuildEnableWorkloadResolver=false` successfully with approved network access. Executed `dotnet build Merchora.slnx -c Release --no-restore -m:1 -p:MSBuildEnableWorkloadResolver=false`: **succeeded, 0 warnings, 0 errors**, six projects.

The SDK is 10.0.400. `dotnet --info` could not inspect Windows workload services under the sandbox; compilation is independently verified. Multi-node sandbox restore initially exited without useful diagnostics; single-node restore revealed blocked NuGet DNS, resolved using approved network access.

## Test results

Executed `dotnet test Merchora.slnx -c Release --no-build -m:1 --logger trx --blame-hang-timeout 45s` outside the sandbox after the sandboxed test host stalled: **6 passed, 0 failed, 0 skipped**. The stalled run was stopped. Tests cover confirmed facts, approval prerequisites/invalidation, deterministic mock behavior/cancellation, identity/tenant/store/permission denial, API 401/403/200 behavior, health/OpenAPI, and JWT signature/issuer/audience/lifetime validation with an offline signing key.

These initial six automated tests use SQLite and offline/test authentication. Later live protocol and startup checks are recorded below; no graphical/system-browser, mobile, emulator, physical-device or hosted CI success is claimed. Test results and runtime logs are local and ignored by Git.

## Configuration and migration checks

Executed `docker compose --env-file infrastructure/.env.example -f infrastructure/compose.yml config --quiet`: passed. Generated the initial migration and idempotent `infrastructure/platform-schema.sql` without a database. Executed `dotnet ef migrations has-pending-model-changes --project services/platform/Merchora.Infrastructure --configuration Release --no-build`: no pending model changes.

Compose syntax validation does not prove container startup or Keycloak import behavior. The SQL file is generated for review from EF migrations; regenerate it after schema changes, and apply migrations through EF rather than maintaining a second schema manually.

At initial foundation delivery, registry manifest inspection confirmed that `postgres:17.7` and `quay.io/keycloak/keycloak:26.4.7` existed, but the images had not yet been pulled or started. All local Markdown links resolved and source JSON parsed successfully. `git diff --check` passed. That delivery contained 88 new files and one modified README, including 43 documentation files and 13 role instructions. Subsequent live startup is recorded below.

## Local service startup — 2026-12-07

The owner started Docker Desktop's Linux engine and requested service startup. Created `infrastructure/.env` with cryptographically random local development passwords, verified Git ignores it, and did not print or commit credentials. Pulled the pinned images and started the Compose stack. Both PostgreSQL containers reported healthy; Keycloak's public discovery and signing-key endpoints responded, advertising `http://localhost:8080/realms/merchora` and two signing keys.

Read-only inspection of Keycloak's database confirmed the public realm enabled, admin realm disabled, all seven expected public clients imported, and all six app clients disabled while the API bearer client remains enabled.

Applied `20261207102256_InitialStoreAuthorization` to PostgreSQL. Repeated EF database update: database already up to date. Inspected the live `StoreMemberships` schema and its unique issuer/subject/tenant/store index. The initial empty database logged a missing migration-history lookup before EF created and applied its schema successfully; the repeat completed without applying changes.

Started the already-built Release API and gateway as hidden host background processes with ignored `development.stdout.log` / `development.stderr.log` files in each project directory. API and gateway listeners were verified on `127.0.0.1` ports 5100 and 5000 respectively. API liveness, database readiness and OpenAPI returned 200; gateway liveness returned 200. The protected Studio access endpoint returned 401 for anonymous requests both directly and through YARP.

Current development endpoints: Keycloak `http://localhost:8080`, API `http://127.0.0.1:5100`, gateway `http://127.0.0.1:5000`, PostgreSQL `127.0.0.1:5432`. Identity PostgreSQL has no published host port. During this initial startup, no clients were enabled, test users created, memberships granted or external integrations activated. The later live suite creates disposable isolated resources as described below. Host API/gateway processes will need restarting after a reboot; containers retain their database volumes.

## Live identity and authorization slice — 2026-12-07

Implemented `scripts/test-live.ps1` and five opt-in xUnit integration tests. The runner reuses local Compose infrastructure and builds into ignored `.artifacts/live`. The fixture clones the checked-in public realm and Seller mobile client settings into generated test realms, applies EF migrations in a generated schema, and launches real API/YARP binaries on dynamic loopback ports. No test authentication handler or signing-key override is installed. Existing public realms/clients, business memberships and host processes are untouched by the fixture.

The tests cover real login-form Authorization Code + S256 PKCE, missing/plain challenge rejection, incorrect verifier and code replay; real token subject/audience and signing-key discovery; rejection of missing, tampered, wrong-audience, wrong-issuer and expired tokens; PostgreSQL subject/issuer/tenant/store/permission binding, uniqueness and revocation/deletion; and matching direct API/YARP results. Expiry uses a real one-second Keycloak token and the API's explicit 30-second clock tolerance.

The first live runs exposed missing `sub` claims: a realm import defining custom scopes did not receive built-in basic/profile/email mappers. Fixed the import with explicit standard scope definitions and default scope links. Tests inherit the actual Seller mobile scopes to prevent silently masking a regression. Existing imported public realms are deliberately unchanged; apply a reviewed additive scope migration before enabling their first app client. Do not delete/reimport a realm to update its configuration.

Keycloak also issued Secure cookies on localhost that HttpClient did not return. The fixture simulates the documented localhost cookie exception only on validated same-origin generated-realm login actions, retaining the shipped SSL policy. Graphical browser behavior, particularly platform-specific localhost exceptions, is not claimed. Initial failed runs were corrected before successful delivery.

### Build results

Executed restore and Release build with `--artifacts-path .artifacts/live`: six projects, **0 warnings, 0 errors**. Builds avoid overwriting running Windows host binaries. Existing development hosts still use their previously built binaries and pick up the new 30-second clock tolerance on their next rebuild/restart.

### Test results

Executed the full final five-test live suite: **5 passed, 0 failed, 0 skipped** (52 seconds reported test duration). Executed the six-test deterministic category: **6 passed, 0 failed**. Verified default opt-out execution separately: **6 passed, 5 intentionally skipped**, with no live credentials supplied. The live CI job is configured to run the same script on Linux with job-only generated credentials; hosted CI success is not inferred from local tests.

The first hosted [CI run for implementation commit 1d630f5](https://github.com/nexaconnect12-lab/merchora-platform/actions/runs/47812848086) passed build/deterministic/migration/Compose checks, but the live job stopped before tests because its short startup probe expired during cold Keycloak augmentation/import. Replaced that short attempt count with a bounded two-minute readiness deadline and progress messages. A running Keycloak container alone is not evidence of realm readiness; the live suite still requires successful discovery before executing tests.

The subsequent [hosted Linux CI run for corrective commit 75896ee](https://github.com/nexaconnect12-lab/merchora-platform/actions/runs/47813449175) completed successfully. Inspected both jobs and their logs: `build-test` passed with **0 warnings, 0 errors, 6 deterministic tests passed**, no pending migration changes and valid Compose configuration. `live-security` passed with **0 warnings, 0 errors, 5 live tests passed** (34-second reported test duration), including job-owned stack cleanup. This is directly observed hosted CI evidence, not an inference from local tests. The final documentation-only delivery records these results without changing tested code.

Normal completion/failure cleanup stops owned test hosts, drops the generated schema, removes generated realms and logs out the bootstrap session; cleanup failures fail the suite. Read-only post-run checks confirmed **0 remaining integration realms and 0 remaining test schemas**, public realm enabled/admin realm disabled, and existing development API readiness/gateway liveness still returning 200. A focused no-build runner smoke test also passed after final connection-string escaping changes. Forced termination can leave isolated resources. Credentials, cookies, tokens and response bodies are not printed. Runtime/test output and local environment files remain ignored. Refer to [live suite details](testing/live-security-suite.md) for reproducible commands and limits.

## Additive scope upgrade and readiness slice — 2026-12-07

Added the `Merchora.IdentitySetup` CLI and `scripts/upgrade-keycloak-scopes.ps1`. The local-only tool defaults to preview, authenticates with ignored bootstrap settings, preflights required scopes/mappers and all six disabled app clients, creates only missing configuration, and checks convergence. It refuses conflicting mappers/attributes/protocols, enabled clients and required optional scopes, without overwriting settings or deleting resources. A fresh generated legacy realm test verifies preview, apply, no-op repetition, restored token claims, missing-mapper repair, custom/client preservation and conflict refusal.

Applied the explicit preview to the existing `merchora` development realm: **3 missing scopes, 0 standalone mapper repairs, 18 default links**. Repeated apply: **0 changes**. Read-only verification found basic/profile/email/API-audience linked as defaults to every app client, all six app clients disabled, API bearer client unchanged and no test realm/schema leftovers. No users, passwords, memberships, callback allowlists, realm SSL/MFA settings or existing custom scopes were replaced.

API readiness now requires the exact known EF migration set, all mapped membership columns and the valid unique issuer/subject/tenant/store index. It also requires fresh issuer-matching discovery and usable same-origin realm signing keys, rejects redirects/cross-origin key URLs and limits responses to 64 KiB. Identity requests have three-second timeouts, and dependency health checks have five-second cancellation budgets. Responses are only ready/not-ready JSON with 200/503. Liveness excludes dependency checks. This verifies selected required schema invariants, not a complete schema fingerprint, and does not migrate or modify dependencies.

### Build results

Built all **7 projects** in Release under `.artifacts/live`: **0 warnings, 0 errors**. The setup project uses framework libraries only; no extra NuGet dependency or independently deployed service was introduced.

### Test results

Executed **17 deterministic tests: all passed**, including absent migration metadata/columns, identity HTTP/transport failures, timeout, redirect, wrong issuer, unsafe key URL and empty/null/malformed key metadata with recovery and generic responses. Executed the complete **8-test live suite: all passed** (59-second reported test duration). New live checks use a relay to disrupt only the isolated API's PostgreSQL transport, mutate/restore only its schema/index/migration record, and use an owned HTTP metadata service to return discovery/JWKS failures. They verify 503 readiness, 200 liveness and recovery without stopping shared containers.

The longer suite exposed the bootstrap token's short expiry, including a failed cleanup. Added refresh before admin operations/cleanup, verified a successful full rerun, and removed only the three explicitly identified failed-run realms after checking exact names and fixture-only identities. Post-run checks confirmed **0 generated test realms and 0 test schemas**. Shared Keycloak/PostgreSQL containers stayed running.

### Runtime activation

Verified the process owning port 5100 was the known Merchora API before stopping it. Copied the tested API output into ignored `.artifacts/runtime/api` and restarted it hidden on `127.0.0.1:5100`, using credentials only in process environment. This separate runtime copy avoids locking future test builds. API liveness, enhanced readiness and OpenAPI returned 200, as did the existing gateway's liveness. Gateway and database processes were preserved. API runtime logs now reside under `.artifacts/runtime/api`; the gateway still uses its prior project-local logs. Runtime files, logs, local credentials and test output remain ignored.

### Hosted CI results

Inspected both completed jobs and logs for [implementation commit 03a5896](https://github.com/nexaconnect12-lab/merchora-platform/actions/runs/47819376784): **build-test succeeded, live-security succeeded**. Release builds reported **0 warnings and 0 errors**. The hosted deterministic category passed **17/17**; the hosted live suite passed **8/8** (41-second reported test duration). Migration model consistency, Compose validation and job-owned stack cleanup also passed. This is observed hosted Linux evidence. The final documentation-only close-out records this verified source state.

See [scope upgrade procedure](security/realm-scope-upgrade.md), [ADR 0002](architecture/decisions/0002-readiness-and-additive-identity-upgrade.md) and [live suite](testing/live-security-suite.md) for commands, limits and operational rationale.

## Phase 1 shared user-profile slice — 2026-12-07

Added `UserProfile` domain identity, `IUserProfiles`/minimal DTO contracts, EF persistence/service and authenticated self-only GET/bodyless POST `/api/account/profile`. Profiles contain GUID ID, exact issuer and subject, and UTC creation timestamp. Neither email nor app client ID is stored or used for matching. A single validated issuer/subject pair with explicit 500/200-character bounds is required; ambiguous/missing references are denied. Profile endpoints accept no identity/permission request body and expose only ID/creation time. GET never provisions; POST uses a parameterized insert-on-conflict plus persisted-row read, backed by exact C-collated identity uniqueness. No seller/customer domain profile, tenant, membership, entitlement, notification or commercial integration is created by provisioning.

Added migration `20261207123448_SharedUserProfiles` and regenerated derived idempotent SQL. Readiness now checks both required tables/columns and both identity uniqueness indexes using parameterized catalog lookups. Applied the additive migration to the existing development database; repeated application reported already up to date. It did not change existing memberships or create user rows.

### Build results

Release build of all 7 projects passed with **0 warnings, 0 errors**. EF migration model consistency reported no pending changes; the regenerated SQL includes the additive profile table/index. No new package or deployment service was needed.

### Test results

Executed **26 deterministic tests: all passed**, including identity bounds/control characters/UTC, sequential idempotence/cancellation, different issuer/casing, anonymous/missing/duplicate identity denial, read-without-create, self-only reads and body rejection. Executed **10 live tests: all passed** (1 minute 7 seconds reported test duration), including 12 concurrent real-token requests through direct API/YARP, one profile reused across Seller/Customer clones, changed email preserving ID/time, another subject getting a different profile, exact PostgreSQL keys/native uniqueness, unchanged memberships, and profile table/index readiness failure/recovery. All prior security, scope-upgrade and outage checks remain green locally. Current-slice hosted CI is verified separately after delivery.

### Runtime and privacy checks

Restarted only the verified owned API process after migration, using the tested build in ignored `.artifacts/runtime/api`. API liveness/readiness and gateway liveness returned 200; OpenAPI includes the account route; anonymous account GET returned 401 directly and through YARP. Main development `UserProfiles` row count is **0**: only disposable fixture users were provisioned during testing. All six real app clients remain disabled. Read-only cleanup checks found **0 generated realms and 0 test schemas**. Credentials/logs/build/test artifacts remain ignored, and no real identity or signing material was committed.

See [ADR 0003](architecture/decisions/0003-shared-profile-provisioning.md), [account module](modules/account-management.md), [database design](DATABASE_DESIGN.md) and [API design](API_DESIGN.md). Profile editing, contact fields, account deletion/unlinking/reprovisioning policy and retention remain explicit future work before customer onboarding; do not infer those capabilities from minimal profile creation.

### Hosted CI results

Observed [implementation commit 663eb0a on hosted Linux CI](https://github.com/nexaconnect12-lab/merchora-platform/actions/runs/47824201892): **build-test succeeded and live-security succeeded**. Both Release builds reported **0 warnings and 0 errors**; deterministic tests passed **26/26**, live tests passed **10/10** (40-second reported test duration), migration model consistency reported no pending changes, and Compose validation/job-owned stack cleanup passed. The final documentation-only commit records this directly verified source state.

## Phase 1 seller onboarding and initial tenant slice — 2026-12-07

Added SellerProfile, Tenant and TenantMember domain entities, `ISellerOnboarding`, a transactional persistence service, strict request mapping and protected seller/tenant endpoints. Existing shared profile is required. Only businessName is accepted; IDs, Owner role and PendingVerification status are server-assigned. Login, account provisioning and GET do not onboard. A single transaction uses unique seller identity to serialize concurrent creation, then creates the initial tenant and owner only for the insert winner. Same normalized name repeats return the persisted graph; different names conflict. Existing missing/revoked membership is never repaired by retry, and status is never reset/approved.

GET seller profile is self/owner-scoped; tenant reads require both the founding SellerProfile.UserProfile relationship and Owner TenantMember. Two onboarded sellers cannot read each other's metadata; a valid FK but corrupt foreign-owner member row cannot satisfy founder ownership. StoreMemberships/product permissions remain untouched. The new private label is not verified legal business information. Staff, transfers, extra businesses, verification approval and stores are not implemented by this slice.

Migration `20261207153020_SellerOnboarding` adds the three tables with restrict-delete parent FKs, unique seller/user and initial tenant/seller, composite membership key, filtered one-owner index and status/role checks. Readiness includes five table projections and selected uniqueness/owner predicates. The schema is still not fully fingerprinted, and legacy StoreMemberships parent FKs require a deliberate store slice.

### Build results

Release builds for all 7 projects passed with **0 warnings, 0 errors**. EF migration model consistency reported no pending changes, and derived idempotent SQL was regenerated. No extra packages, services or paid integrations were added.

### Test results

Executed **32 deterministic tests: all passed**, covering domain/name/default-state rules, explicit shared-profile prerequisite, strict role/owner/status input denial, private reads and a forced owner-insert failure that rolls back seller/tenant/member together before a successful retry. A binding test exposed Development-mode JSON failures being converted to 500; a generic handler now preserves 400/413/415 without body/exception disclosure.

Executed the complete **11-test live suite: all passed** (1 minute 14 seconds reported test duration). After extending the scenario to two independently onboarded sellers, the focused final onboarding test also passed. Six concurrent real-token calls through API/YARP produce one stable initial graph; another seller is isolated, name changes conflict, revoked ownership cannot be retried into existence, foreign-owner corruption is denied, native seller/owner uniqueness and orphan FK checks fail correctly, and tenant/owner-index readiness failures recover. Prior profile/scope/JWT/controlled-outage checks remained green. Current-slice hosted CI is observed separately after delivery.

### Runtime and privacy checks

Applied the additive migration to the existing local database and repeated it: already up to date. Restarted only the verified owned API from the ignored runtime copy. API liveness/readiness/OpenAPI and gateway liveness returned 200; seller/tenant paths are in OpenAPI and anonymous onboarding returns 401 through API and YARP. Main SellerProfiles/Tenants/TenantMembers counts are **0/0/0**: no real business or membership was seeded. All six public app clients remain disabled, and read-only cleanup checks found **0 test realms and 0 test schemas**. No secrets or real identity data were committed.

See [ADR 0004](architecture/decisions/0004-explicit-seller-onboarding.md), [seller module](modules/seller-management.md), [database design](DATABASE_DESIGN.md) and [API design](API_DESIGN.md). Pending verification remains a real limitation; this onboarding is not permission to publish/sell or administer the platform.

### Hosted CI results

Observed [implementation commit a3fbd12 on hosted Linux CI](https://github.com/nexaconnect12-lab/merchora-platform/actions/runs/47859455626): **build-test and live-security both succeeded**. Both Release builds reported **0 warnings, 0 errors**; deterministic tests passed **32/32**, and live tests passed **11/11** (42-second reported test duration). Migration model consistency, Compose validation and job-owned stack cleanup passed. The seller onboarding/initial tenant slice is complete; Phase 1 remains in progress. This documentation-only follow-up records the directly verified implementation commit.

## Phase 1 unpublished store creation and authorization — 2026-12-08

Added Store/StoreMember, IStores/persistence and strict authenticated store POST/GET routes. Current founding tenant ownership is required; PostgreSQL locks the owner row during creation. Parameterized conflict-safe slug insertion and the initial profile-linked member commit atomically. Names trim/control-check at 1–160 characters; canonical ASCII slugs use 3–63 lower-case letters/digits and single interior hyphens. Same tenant/name/slug retries return the stable store, while changed names or another tenant's slug return generic conflicts. Missing store grants stay denied and changed permission flags are preserved. Multiple stores per tenant are supported.

StoreMembers has a composite tenant/store/profile PK, composite store/tenant FK and profile FK with restrict deletion. Both reads and Studio access join exact identity, existing parents, founding seller and current Owner membership; Studio checks the explicit requested edit/approve flag. Removing tenant ownership denies descendant stores. Foreign-profile rows cannot bypass this boundary. Legacy StoreMemberships is retained unchanged as inactive evidence and never consulted for authorization; no automatic backfill invents parents or grants. The real development legacy/profile/tenant tables were verified empty before activation. Existing legacy deployments need explicit migration review; blind application rollback can reactivate old grants.

All new stores remain Unpublished, enforced by a DB check; Studio edit/approve flags do not grant verification, publication or platform permissions. No public storefront, listing, config/edit/delete, member administration, billing or client enablement was added. See [ADR 0005](architecture/decisions/0005-store-creation-and-profile-memberships.md).

### Build results

Final Release build of all seven projects succeeded with **0 warnings, 0 errors**. Generated additive migration `20261207201018_StoreCreation`, verified no pending model changes and regenerated idempotent SQL. Migration preserves all previous tables/rows; PostgreSQL checks canonical slug syntax/global uniqueness and Unpublished state.

### Test results

Final deterministic suite: **42 passed, 0 failed, 0 skipped**. Coverage adds invalid slug/input cases, owner-only creation, forced StoreMember insert failure rolling back both writes, normalized idempotence, changed-name conflicts, permission preservation, revoked grant denial and inert legacy grants. Existing API/JWT/profile/onboarding/readiness tests remain green; authorization fixtures now seed actual profile/tenant/store parents.

Final full live suite: **12 passed, 0 failed, 0 skipped** (1 minute 21 seconds reported duration). Six concurrent real-token API/YARP creates return one stable private store; different tenants racing for a global slug yield one success/one conflict and one member. Tests cover multiple stores, private/cross-tenant reads, changed-name conflict, tenant/store revocation, unchanged permissions on retries, no legacy-grant bypass, foreign-member denial, native slug uniqueness/syntax, composite/profile/store FKs, duplicate memberships and store table/slug-index readiness recovery. Seven disposable identities keep profile/onboarding/store tests independent. All previous PKCE/JWT/scope/profile/onboarding/outage checks passed. Current-slice hosted CI is verified separately after push.

### Runtime and privacy checks

Applied the migration to the existing loopback development database; repetition applied no changes. Activated only the verified owned API from the tested ignored runtime copy. API readiness/liveness and gateway liveness returned 200; OpenAPI includes store POST/GET; anonymous store POST returned 401 directly and through YARP. Real Stores/StoreMembers/legacy StoreMemberships counts are **0/0/0**. All six public app clients remain disabled. Post-run checks found **0 generated schemas and 0 test realms**. No real business, membership, secret or identity was seeded or committed.

### Hosted CI results

Observed [implementation commit 8ed62f7 on hosted Linux CI](https://github.com/nexaconnect12-lab/merchora-platform/actions/runs/47909584927): **build-test and live-security both succeeded**. Both Release builds reported **0 warnings and 0 errors**; deterministic tests passed **42/42**, and live tests passed **12/12** (41-second reported duration). Migration consistency, Compose validation and job-owned stack cleanup passed. This documentation-only follow-up records the directly verified implementation commit. The store creation/authorization slice is complete; Phase 1 remains in progress.

## Phase 1 versioned owner store configuration — 2026-12-08

Added StoreConfigurationInput/entity, IStoreConfigurations, persistence and strict GET/PUT configuration routes. Configuration is a separate optional tenant/store record; GET returns an empty revision-0 view without writes when unconfigured. Full replacement requires explicit expectedRevision and supported country/currency/language. Optional description/policy text clears when omitted/null; raw bounds are 2000/4000 characters, line endings normalize and controls other than newline/tab are denied. Code lists are explicit initial application support rather than exhaustive standards/legal assertions. Policy content remains private seller-authored plain text, not verified legal terms. See [ADR 0006](architecture/decisions/0006-versioned-store-configuration.md).

Writes lock current owner then store-member rows, recheck founding ownership/store membership and use conditional insert/update by revision. First save requires 0 and stores revision 1; later saves require the exact last-read revision. One competing write succeeds while stale writes return 409 without modifying fields/timestamp. Denied/missing stores return 404 before revision lookup. Product flags are independent of owner configuration rights and are preserved; name/slug/publication, seller verification and legacy grants remain untouched. No public read, options API, policy history, branding/contact fields or client enablement was added.

### Build results

Release build of all seven projects passed with **0 warnings, 0 errors**. Added migration `20261208073035_StoreConfiguration` with composite parent FK, positive revision and supported country/currency/language checks. Verified no pending model changes and regenerated derived idempotent SQL. Readiness now checks eight table projections and selected indexes, including configuration PK; it is not a complete schema fingerprint.

### Test results

**50 deterministic tests passed**, with no failures/skips: supported-code/required-field validation, text normalization/bounds, empty revision-0 read without insertion, strict unknown-field/revision rejection, conditional full replacement/stale-write preservation, independent product flags, unchanged Unpublished state and denied/revoked access. All prior domain/profile/onboarding/store/JWT/readiness tests remain green.

**13 live tests passed**, with no failures/skips (1 minute 28 seconds reported duration). Two real-token writers through direct API/YARP race at revisions 0 and 1: each produces one success and one 409, one persisted row and matching reads. Tests verify unaffected other stores/tenants, wrong-tenant and revoked tenant/store denial, optional-text clearing, unchanged product flags/publication and native code/revision/composite-parent constraints. Configuration table failure/recovery and all previous PKCE/JWT/profile/onboarding/store/scope/outage checks passed. Nine disposable identities keep scenarios independent. Hosted CI is observed separately after push.

### Runtime and privacy checks

Applied the additive migration to the existing loopback development database; repetition made no changes. Activated only the verified owned API from the tested ignored runtime copy. API readiness/liveness and gateway liveness returned 200, OpenAPI includes configuration GET/PUT and anonymous requests were denied with 401 on both direct and gateway paths. Real configuration/store/member counts remain **0/0/0**. Six public app clients remain disabled; post-run checks found **0 generated schemas and 0 test realms**. No real configuration or private identity was seeded or committed.

### Hosted CI results

Observed [implementation commit d35797f on hosted Linux CI](https://github.com/nexaconnect12-lab/merchora-platform/actions/runs/48011946135): **build-test and live-security both succeeded**. Both Release builds reported **0 warnings and 0 errors**; deterministic tests passed **50/50** and live tests **13/13** (44-second reported duration). Migration model consistency, Compose validation and job-owned stack cleanup passed. This documentation-only follow-up records the directly verified implementation commit. The configuration slice is complete; Phase 1 remains in progress.

## Phase 1 private owner store discovery/dashboard APIs — 2026-12-08

Added IStoreDiscovery, read service, minimal page/summary DTOs and GET /api/seller/stores plus GET /api/seller/dashboard. Both use the shared OwnedMembers query binding authenticated exact issuer/subject, founding seller, current tenant Owner and StoreMember; existing resource authorization scopes that same query by tenant/store. Page size defaults to 20, range 1–100. Canonical immutable slug cursors filter/order in SQL, fetch at most pageSize+1 and return nextAfterSlug only when another row exists. Cursor contents or tenant/profile query selectors cannot grant rights. Deleted/revoked cursor grants need not be restored for continuation.

List summaries contain store metadata plus configuration presence/revision, without description, policies, locale, profile identity or member flags. Configuration presence means a row exists, not legal completeness, verification or publishability. Dashboard counts accessible total/configured/unconfigured stores in one SQL aggregate. Empty/unonboarded accounts receive empty/zero results without writes/provisioning. Product edit/approve flags do not control owner discovery, while removal of tenant/store membership denies subsequent results. Pages/counts are independent current snapshots, not a stable traversal under concurrent insert/revocation. See [ADR 0007](architecture/decisions/0007-private-owner-store-discovery.md). No client dashboard UI, public discovery, writes, schema or new dependency was added.

### Build results

Release build of all seven projects passed with **0 warnings, 0 errors**. EF reported no pending model changes; existing five migrations/derived schema are unchanged. Compose validation and local documentation links passed. An initial SQL projection/ordering translation failure was caught by deterministic API tests and corrected before final successful validation; filtering/order/limit remain database-side.

### Test results

**59 deterministic tests passed, 0 failed/skipped**: invalid page sizes/noncanonical cursors, bounded multi-page traversal without duplicates, empty/end cursors, summary counts/setup state, exact DTO field shape and omission of private policy/description, no implicit profile provisioning, wrong issuer and revoked store/tenant access. All previous domain, JWT, configuration/concurrency and readiness tests remain green.

**14 live tests passed, 0 failed/skipped** (1 minute 34 seconds reported duration). Real Seller/Customer tokens through API/YARP traverse five owned stores in slug order while excluding a second business, with matching configuration revision/dashboard counts and no policy text. Invalid inputs deny, empty discovery creates no profile, product flag changes preserve owner discovery, a revoked cursor grant does not block safe continuation, and revoked tenant membership yields empty pages/zero counts. All prior live protocol/identity/onboarding/store/configuration/outage tests passed. Eleven generated users isolate scenarios; hosted CI is observed separately after push.

### Runtime and privacy checks

Activated only the verified owned API from the tested ignored runtime copy. API readiness/liveness and gateway liveness returned 200; OpenAPI contains both discovery GETs and anonymous requests returned 401 on API/YARP. Main profiles/stores/configurations remain **0/0/0**. All six public clients remain disabled; post-run checks found **0 generated schemas and 0 test realms**. No real identity/store data was provisioned, and credentials/build/runtime/test outputs remain ignored.

### Hosted CI results

Observed [implementation commit 68be2ff on hosted Linux CI](https://github.com/nexaconnect12-lab/merchora-platform/actions/runs/48013801153): **build-test and live-security both succeeded**. Both Release builds reported **0 warnings and 0 errors**; deterministic tests passed **59/59** and live tests **14/14** (47-second reported duration). Migration model consistency, Compose validation and job-owned stack cleanup passed. This documentation-only follow-up records the directly verified implementation commit. The discovery/dashboard API slice is complete; Phase 1 remains in progress.

## Phase 1 seller web secure session/dashboard foundation — 2026-12-08

Added apps/seller-web with pinned Next.js 16.5.1/React 19.3.1/openid-client 6.9.1 and a reproducible lockfile on Node 24.19.0. Server-rendered sign-in, responsive dashboard/cards, cursor pagination, authorized read-only store selection/details and empty/error states consume only existing read APIs. Credentials, tokens, subject and policy text remain server-side; browser requests never carry API bearer tokens. Sign-in creates no business profile/tenant/store/member and does not publish. Added [ADR 0008](architecture/decisions/0008-seller-web-server-sessions.md) and [local runbook](deployment/seller-web-local.md).

Confidential Code flow uses S256, one-time state/nonce transactions and issuer/audience/nonce/signature validation. SQLite holds hashed handles and AES-GCM-encrypted server payloads under ignored artifacts; key/client secret are in ignored local settings. Cookies are opaque HttpOnly/Lax, Secure/__Host for HTTPS and explicitly local names on HTTP loopback. Origin-checked POST login/logout, nonce CSP, strict-origin referrers, no-store bounded allowlisted API calls and generic error handling protect the web boundary. Sessions end before access-token expiry (maximum thirty minutes); refresh/ID tokens are discarded. Local logout revokes the handle before provider confirmation; production TLS/shared storage/refresh/back-channel/logout/retention/abuse controls remain limitations.

### Build and unit results

Seven .NET Release projects built with **0 warnings, 0 errors**; **59 deterministic .NET tests passed**. Seller web route generation/TypeScript checks, production Next build and **5 Node security tests passed**. Production dependency audit reported **0 vulnerabilities**. Unit tests cover URL/HTTPS settings, exact Origin, one-time/expired transactions, encrypted/hash-only disk contents across restart/logout and changed-key denial. Initial type/transaction failures were fixed before final validation. Existing EF schema is unchanged; no business migration was added. CI/verify/live runner now include Node/web checks and Chromium installation.

### Browser/live results

Final complete suite: **15 live tests passed, 0 failures/skips** (1 minute 49 seconds reported duration). The new real Chromium/production Next scenario uses a disposable confidential realm client, thirteen fixture identities and generated PostgreSQL schema. It rejects altered state/nonce/PKCE and callback replay, verifies opaque HttpOnly/Lax cookies/no JWT or policy leakage/browser bearer calls, traverses 21 stores with matching counts and foreign denial, checks nonce CSP and desktop/mobile viewport screenshots, handles API outage/recovery, reflects revoked store access, denies expired server sessions and confirms re-sign-in/local/provider logout. Screenshots were inspected. A referrer-policy/form-Origin interaction and the test driver's redirect interception assumption were corrected before successful runs. No raw credentials/provider responses/codes are printed; final browser drivers remove session databases after stopping owned Next hosts. Chromium loopback is not production TLS/Safari/mobile evidence.

### Local activation and privacy checks

Previewed/configured the existing disabled merchora-seller-web client only, replacing its verified default '+' logout marker with exact loopback callback/logout URIs and a generated ignored confidential secret. Started the tested app at **http://127.0.0.1:3000** (health 200), then enabled that client after fixture validation. Repeated setup converged with existing key/secret. A real local browser reached Keycloak's login page without submitting credentials or creating a user. Other five public apps and admin remain disabled; the checked-in realm template remains entirely disabled for new app clients.

Main profiles/stores remain **0/0**; generated schema/realm cleanup checks are **0/0**. Existing API/gateway remain healthy; no backend code/schema restart was needed. No real business, identity or permission was seeded; .env.local, node_modules, Next output, session databases/logs/screenshots are ignored. Exact-local environment preflight, script syntax and ignored-file checks passed. The scope-upgrade CLI intentionally refuses active app clients; future maintenance must respect that guard. Current-slice hosted CI is observed separately after push.

### Hosted CI results

Observed [implementation commit b1af038 on hosted Linux CI](https://github.com/nexaconnect12-lab/merchora-platform/actions/runs/48019758118): **build-test and live-security both succeeded**. .NET builds reported **0 warnings, 0 errors**; **59 deterministic .NET tests**, **5 web security tests** and **15 live tests** passed (57-second reported live duration). Node 24.19.0 route type generation/TypeScript checks, production Next build, production audit (**0 vulnerabilities**), migration consistency, Compose validation and job-owned stack cleanup passed. Live evidence includes production Next.js and real Chromium/Keycloak login/session/security/dashboard tests on Linux, not just the Windows local run. This documentation-only follow-up records the directly verified implementation commit. The seller web foundation slice is complete; Phase 1 remains in progress.

## Phase 1 explicit seller web onboarding/store setup — 2026-12-08

Added account/seller onboarding, private store creation and owner configuration forms. GET/sign-in remain read-only; dedicated POSTs invoke only existing authenticated backend commands. Account provisioning is bodyless and explicit, seller status stays PendingVerification, store tenant is derived from the current seller rather than a client field, and stores stay Unpublished. Existing dashboard/detail pages link to setup and settings. Authorized settings display escaped private description/policy values for editing; summaries still omit them. No backend service/schema/dependency or identity-client activation change was added. See [ADR 0009](architecture/decisions/0009-explicit-seller-web-setup.md).

Web command handlers require exact Origin, current session and HMAC CSRF bound to that session and exact action/resource. Closed action/API method/path allowlists, streamed 160000-byte form limits and duplicate/unknown field rejection precede writes. Fields mirror backend bounds/initial code lists; revisions must be safe exact JS integers. Five-minute encrypted local feedback drafts preserve only allowed submitted values, bound to the original session/action and capped at 100. Opaque draft IDs never carry field text or grant access. Stale settings retain the old revision/edits, offer comparison/explicit reload and never silently merge or overwrite. Expired/new-session drafts are explicitly unavailable. Dependency uncertainty asks users to refresh current state before retrying, rather than falsely claiming a timed-out write did not commit.

### Build and unit results

Seven .NET Release projects built with **0 warnings, 0 errors**; **59 deterministic .NET tests passed**. Web route types/TypeScript checks, final production Next build and **12 Node security tests passed**; production dependency audit reported **0 vulnerabilities**. Added tests cover session/action/resource CSRF binding, API/action method/path allowlists, unknown/duplicate fields, streamed byte bounds, validation, integer precision and capped encrypted draft storage. Existing business schema remains unchanged. Desktop/mobile screenshots were inspected; explicit field labels corrected a populated-textarea selector/accessibility issue caught by the browser test.

### Browser/live results

Complete suite: **15 live tests passed, 0 failures/skips** (1 minute 56 seconds reported duration). Expanded real Chromium scenario signs in a fresh generated identity and proves no profile exists before explicit setup. It rejects missing/foreign/action-mismatched CSRF and identity/publication spoofing, provisions/onboards once, checks pending status, creates one private store with collision/idempotence handling, edits settings in two tabs and verifies the newer saved revision survives a stale save. Original entries/revision remain in the conflict form; a new session for the same subject cannot recover that draft. Explicit reload/re-entry succeeds; empty optional text clears; textarea-breaking markup remains plain text. Revoked membership denies writes without restoring access or changing revision. Database assertions verify counts, unchanged permission flags and Unpublished/Pending states. All previous token/session/discovery/API/outage cases passed. Fourteen fixture users and generated schemas isolate all creation from real data. Hosted CI is observed separately after push.

### Runtime and privacy checks

Stopped only the verified owned web preview to rebuild, then activated the tested app at http://127.0.0.1:3000. Health returned 200; anonymous onboarding/new-store GETs redirect to sign-in. Browser build assets contained neither the configured client secret nor session encryption key. Main profile/seller/store/configuration counts remain **0/0/0/0**, with **0 generated schemas and 0 test realms**. Only the previously reviewed local seller-web client remains enabled; other five app clients/admin stay disabled. No real identity/business/grant was seeded or changed. Secrets, local sessions/drafts, build outputs and fixture screenshots remain ignored.

### Hosted CI results

Observed [implementation commit 612af5e on hosted Linux CI](https://github.com/nexaconnect12-lab/merchora-platform/actions/runs/48030476235): **build-test and live-security both succeeded**. .NET Release builds reported **0 warnings, 0 errors**; **59 deterministic .NET**, **12 web security** and **15 live tests** passed (1 minute 5 seconds reported live duration). Route types/TypeScript, production Next build, production dependency audit (**0 vulnerabilities**), migration consistency, Compose validation and job-owned stack cleanup passed. Linux Chromium evidence includes explicit account/seller/store setup, CSRF/input denial, collisions/idempotence, retained stale edits/original revision, new-session draft isolation, text-safe policies and revoked writes. This documentation-only follow-up records the directly verified implementation commit. The web setup slice is complete; Phase 1 remains in progress.

## Phase 1 seller mobile session/discovery foundation — 2026-12-08

Added `apps/seller-mobile`, a separate pinned Flutter 3.50.2/Dart 3.14.2 Android/iOS app, with AppAuth 13.2.0 system-browser Authorization Code/S256, state/nonce handling and secure-storage 11.2.0 platform sessions. Public-only deployment configuration fails closed; access tokens have environment binding and short absolute expiry, while refresh/ID tokens are discarded. Local logout clears credentials/labels before token-free provider confirmation; serialized storage writes and operation generations prevent late results from restoring them. Read-only private summaries, slug pagination and freshly authorized details reuse current backend APIs. Sign-in provisions nothing, fetches no policy text and never grants business access or publishes. See [ADR 0010](architecture/decisions/0010-seller-mobile-native-sessions.md) and [runbook](deployment/seller-mobile-local.md).

### Build and unit results

Flutter static analysis passed with **no issues** and **17 security/widget tests passed**. Tests cover configuration/HTTPS, session binding/expiry/corruption, storage failure, cancellation, queued-write/logout and late-result races, redirect credential containment using real HTTP servers, bounded responses, API path/cursor/order validation, private UI/detail navigation and empty/error states at narrow width. Android **debug and unsigned release APK builds passed**; release manifest inspection confirmed backup/cleartext disabled and the native AppAuth redirect receiver. Android backup/device-transfer exclusions and debug-only loopback policy are checked in. iOS has an app-specific Keychain entitlement and device-only unlocked accessibility; **no local iOS build/runtime was executed on Windows**. Separate hosted Android and unsigned macOS iOS jobs were added; current-slice hosted results are recorded only after observation.

Seven .NET Release projects built with **0 warnings/errors** and **59 deterministic tests passed**. Web types, **12 security tests**, production build and production dependency audit (**0 vulnerabilities**) passed. Final established live suite: **15 passed, 0 failed/skipped** (2 minutes 10 seconds), including real Chromium session/onboarding/store setup. Earlier attempts failed fixture readiness and web startup under concurrent work; both were rerun successfully after reducing contention/rebuilding web. Model consistency and Compose validation passed. No backend schema/API or seller-web dependency change was introduced.

### Native validation gate — unresolved

Installed pinned tools/caches under ignored project artifacts without changing global PATH. Added an opt-in Windows named-AVD/Chrome/CDP integration harness with disposable public client, sixteen fixture identities and generated schema/realm. It is designed to validate the actual callback, 21-store private pagination/details, real secure-storage restoration and local/provider logout with unchanged business counts. The executed native attempt **failed** in the Flutter native scenario (8 minutes 58 seconds); it is **not passing native evidence**. WHPX emulator system/Chrome ANRs, unavailable CDP and shared-storage failures persisted across software/hardware graphics attempts. A reboot also required restoring test-only port reverses. No actual native callback/secure-storage/logout success is claimed. Added fixed phase diagnostics and ready-Chrome/mounted-storage preflights so future runs fail early without raw provider/credential output. Standard live runs explicitly skip this opt-in case; hosted compile/unit jobs do not resolve this gate.

The foundation implementation is delivered with this environment-blocked gate; **real `merchora-seller-mobile` remains disabled and was not configured/enabled**. Only the previously reviewed local seller-web client is enabled; other apps/admin and all checked-in app templates remain disabled. Main profile/seller/store/configuration counts remain **0/0/0/0**; generated schemas and test realms are **0/0**. Stopped only owned web preview for rebuild and restored it; stopped the disposable emulator and removed its test forwards. Local credentials, sessions, SDKs, caches, screenshots and APKs stay ignored. Physical-device tests, iOS native/browser/Keychain validation, production TLS/claimed links/signing/assets/distribution and session lifecycle remain separate release work.

Next recommended slice: repair/replace the Android native test environment, obtain passing callback/logout/secure-storage evidence, and validate the iOS flow on macOS before real mobile activation or mobile onboarding forms. Keep verification, staff, publication and commercial activation separate. Routine commit/push follows the standing project authorization; hosted CI evidence is pending until observed after push.

### Hosted CI and fixture follow-up

Observed [implementation commit 159d737 on hosted CI](https://github.com/nexaconnect12-lab/merchora-platform/actions/runs/48095714778): **build-test, seller-mobile-android and live-security succeeded**. Evidence includes zero-warning/error .NET Release builds, 59 deterministic tests, 12 web security tests, web production build/audit (zero vulnerabilities), migration/Compose checks, Flutter lockfile/format/analyze/test and Android debug/unsigned-release APKs. Linux live tests passed **15**, with **1 explicit native skip** and zero failures; job-owned stack cleanup passed. The **seller-mobile-ios job was still queued at close-out**, so no hosted iOS compilation success is claimed. Native device/browser/storage validation remains unresolved independently of these green jobs.

A small follow-up moves the opt-in native case into the existing live class/fixture rather than owning a second class fixture when skipped. It updates the documented method filter and repository overview without changing Flutter application code. Follow-up Release build passed with **0 warnings/errors**; the complete default local live suite passed **15**, skipped the **1 native case explicitly**, failed **0** (2 minutes 8 seconds). The follow-up's hosted run is separate from the directly observed implementation commit above. The foundation is implemented with native/iOS validation gates remaining; Phase 1 is not complete.

## Mobile native validation follow-up — 2026-12-09

Verified [aa65112 hosted CI](https://github.com/nexaconnect12-lab/merchora-platform/actions/runs/48097751587): all four jobs completed successfully, including the previously queued **unsigned iOS build**. This resolves the compilation-result gap, not iOS runtime/browser validation.

Added a real platform secure-storage integration check covering persisted controller restoration, logout deletion and expired/environment-mismatched/corrupt session rejection. Identity/API are explicit fakes in that check; it cannot count as system-browser evidence. Hosted iOS CI now creates/removes a job-owned simulator to execute it. Added a pinned emulator-runner job for the existing **real Android AppAuth/Chrome/Keycloak** fixture on Linux/KVM, and made the credential-safe internal driver support that disposable CI environment. It accepts only the new named Android 35 Google APIs AVD, prepares Chrome without an account, preserves live CDP connections across navigation failures and streams only fixed phase labels. The prior Android 36 AVD is rejected. Local Flutter analysis and all 17 existing tests passed before native CI submission; script/JavaScript syntax and diff checks passed. New hosted runtime results remain pending until directly observed.

The Windows host also stalled during a fresh Android 35 cold boot with emulator 37.3.10; emulator 37.1.11 and process-only CPU affinity were tried against the same disposable AVD. No system hypervisor/security configuration, global PATH, production client or real business data was changed. Local native callback evidence is still unresolved at this submission point. Real mobile remains disabled, and iOS system-browser/device validation remains a separate gate.

### Runtime-runner follow-up

The initial iOS runtime job compiled the application but failed simulator creation with CoreSimulator **403 / incompatible device** before executing storage checks. The runner now clones an available compatible stock iPhone simulator into a job-owned UUID rather than pairing independently selected runtime/device versions. No runtime pass is inferred from that failed setup.

The runner/startup follow-up built with **0 warnings/errors** and the complete default local live suite passed **15**, explicitly skipped **1 native case**, and failed **0** (2 minutes 8 seconds). Kotlin-generated local metadata is now ignored. These checks do not replace the pending hosted runtime scenarios.

The first dedicated Linux Android job booted its emulator successfully (reported 31 seconds) and reached the Flutter sign-in step, but the native scenario failed there. This is a concrete authentication/harness failure, not a passing check or merely a Windows blocker. Added allowlisted provider-result and browser-stage diagnostics (no raw errors, URLs, tokens or passwords), retained the last safe stages in the test failure and stopped waiting unnecessarily after a completed failed sign-in. The real client remains disabled while this is investigated.

Follow-up CI for **d60b0f5** passed unsigned iOS compilation and the **real iOS secure-storage simulator check**, including restoration, logout deletion and expired/environment-mismatched/corrupt record rejection. This is Keychain/plugin evidence with fake identity/API, not iOS browser authentication. The later Android diagnostics showed the fixture page/PKCE checks passed but form submission was never reached. Updated only the browser test companion to fill/submit the validated fixture form through DOM operations instead of desktop input commands in Android Custom Tabs. Added an explicit missing-credential guard and an independent Android platform-vault run before browser authentication. Driver cleanup is now conditional on confirmed AVD ownership, including failed preflight paths; missing-emulator denial was checked locally. These latest Android changes still require hosted runtime evidence.

Added and executed an isolated Chromium/CDP companion check: valid fixture login/logout DOM submissions succeed, submitted credentials match only in server memory, and a missing nonce denies any further credential POST. It uses its own ephemeral browser/server/port and generated credential; raw failures are suppressed. This preflight now runs before the native browser companion, with an explicit loopback CDP port for the real emulator. It validates test-driver behavior, not native OAuth or backend isolation.

Local Android 35 reached boot completion, mounted storage and Chrome 124 CDP with emulator 37.1.11, but System UI became unresponsive again. The owned emulator was stopped; that run did not reach successful native assertions. A separate fixture-startup race returned 503 immediately after the test API began listening. Added a bounded thirty-second retry for startup 503 only, preserving strict outage/status assertions and failing other responses immediately. The subsequent local fixture initialized successfully. Android native CI remains the independent KVM validation path; hosted results are recorded after observation.

### Verified Android native and platform-storage evidence

Observed [35df653 hosted CI](https://github.com/nexaconnect12-lab/merchora-platform/actions/runs/48248717242): **all five jobs succeeded**. The dedicated Android/KVM job passed the real platform-vault scenario and the real **AppAuth/Chrome/Keycloak native flow: 1 passed, 0 failed/skipped** (3 minutes 28 seconds reported .NET scenario duration). The native flow verifies S256/state/nonce/exact redirect before fixture credential submission, 21 owned stores across pages with foreign exclusion by expected counts, freshly authorized detail, controller recreation using real secure storage, token-free provider confirmation/local deletion and unchanged business table counts. The iOS job passed unsigned compilation and the real Keychain/plugin simulator scenario. The standard suite separately passed 15 live cases with 1 explicit native skip; backend/web and Android build/unit jobs also passed. Job-owned emulator/simulator/Compose cleanup succeeded.

The successful browser companion uses only DOM submission on the validated fixture form, avoiding the desktop input-command stall observed in Android Custom Tabs. An additional isolated Chromium companion preflight now verifies that submission path and nonce denial locally before native execution; it does not replace native authentication. No production authentication logic, schema, real client, real user, permission or business record was changed. Native restoration evidence covers a recreated controller, not an OS process restart or physical hardware.

The Android native validation gate and iOS platform-storage/build gates now have positive hosted evidence. **Real iOS system-browser login/callback/provider logout remains unexecuted**, as do physical-device and release checks. The main mobile client therefore remains disabled in this delivery; full Phase 1/application activation is not claimed. The later companion-preflight follow-up has its own hosted run and must not be conflated with the directly observed implementation above.

Verified [final code follow-up 3395276 on hosted CI](https://github.com/nexaconnect12-lab/merchora-platform/actions/runs/48250000294): **all five jobs succeeded again**, including the added isolated companion preflight, real Android platform vault and native authentication/private discovery/restoration/logout scenario, actual iOS simulator Keychain check, unsigned iOS build, Android builds/unit checks, backend/web checks and standard live suite. This is the final code validation reference for the slice; this documentation-only close-out introduces no further behavior change.

Final local privacy/operations review: main profile/seller/store/configuration counts **0/0/0/0**, generated schemas/test realms **0/0**, only seller-web active among six public apps, and API/gateway/web health **200/200/200**. The Windows test emulator and owned test processes/forwards were stopped; SDKs, AVDS, generated Kotlin metadata, screenshots, build output and credentials remain ignored. The next recommended implementation slice is the real iOS system-browser/provider flow against trusted HTTPS, before reviewed mobile activation and mobile onboarding.

## iOS system-browser validation infrastructure — 2026-12-09

Added a dedicated simulator-only XCTest target/scheme and sixth hosted CI job. It builds the production Flutter app, drives actual provider login/callback/logout, private list/detail/pagination and OS process restoration. The job uses checksum-verified Keycloak 26.4.7/Java 21, a generated realm/user, short-lived localhost HTTPS and a CA trusted only by its cloned simulator. Its API is explicitly synthetic/read-only and validates real signed Keycloak tokens; backend isolation is still covered separately by the real Android/backend suite. See ADR 0011 and the mobile runbook.

Executed locally: **14 Node tests passed** (including two new fixture security cases), route generation/TypeScript passed, and the disposable Docker protocol preflight passed strict trust denial/acceptance, real S256 authorization/code exchange, signed private reads, invalid-token/write denial and confirmed provider logout. A relative logout-form URL found in the first preflight was corrected and the check rerun successfully. The generated realm/container/certificates were removed; main clients and business records were not touched. Native Xcode execution requires hosted macOS and is **pending at submission**; no iOS browser pass or real mobile activation is claimed yet.

The intended next step is to observe and repair any hosted native failures, record concrete evidence, then review exact development activation. Physical devices, production TLS/claimed links, signing/distribution and mobile onboarding remain later work. The real mobile client and all app templates stay disabled.

The initial hosted iOS attempt for `2c41d43` passed fixture/TLS setup and simulator creation but failed during public Flutter build configuration before native UI execution. Added bounded diagnostics only to credential-free dependency/build steps to identify the concrete setup failure. This attempt is not passing iOS browser evidence; backend/web and standard live-security jobs passed independently.

The diagnostic retry `b94ea93` failed earlier during first-time dependency restoration without a matched compiler/package diagnostic, and reported a cleanup failure. Extended fresh-toolchain restore/configuration deadlines, added fixed timeout/exit reporting and safe public download progress, and terminate an owned command's process group before cleanup on timeout. Native execution remains unproven until a successful observed run.

The initial commit's separate pull-request run reached the production app and provider-login stage before failing, so Xcode target compilation and app launch have also executed successfully. Added the system authentication-consent host, a localhost-bound consent fallback and numeric-only UI/fixture diagnostics to distinguish a blocked consent surface, missing web fields and provider/network failure without exporting accessibility text or secrets. The same commit's pull-request iOS build/Keychain job passed; the browser flow has not yet passed.

For `400e498`, all five established jobs passed (backend/web, standard live, Android builds/unit checks, real Android native flow, and unsigned iOS/real Keychain). The pull-request browser run made **one valid S256/state/nonce/exact-callback authorization request** and reached provider fields, then failed before credential submission; no API read/logout pass is claimed. Its duplicate push run was cancelled for diagnostics while the pull-request run completed. Prior superseded runs were cancelled to release macOS capacity. Updated the driver to address SafariViewService before the app's remote accessibility mirror, added safe focus stages/source-line classifications, and wait for completed restoration on signed-out relaunch. No production authentication or certificate policy was changed.

### iOS secure-field driver correction — 2026-12-10

Continued the unresolved browser gate. The `36bad4b` pull-request run reached real provider fields, entered the username and tapped the password field, then failed during `secureTextField.typeText` before credential submission. The duplicate push run failed earlier waiting for accessible fields. Neither is passing authentication evidence. Changed only the UI driver to type through SafariViewService's focused descendant after requiring the browser keyboard, avoiding a new secure-field accessibility lookup during Password AutoFill focus handoff. Password visibility, clipboard, application authentication and TLS policy are unchanged.

Added bounded provider status/form-presence counters and allowlisted native interaction classifications without raw HTML, accessibility labels, provider exceptions or credentials. The local real-Keycloak preflight also passed with the app's exact `openid profile` scopes, `select_account` prompt and an iPhone user agent, including a 200 login form, actual PKCE exchange, signed reads, invalid-token/write denial and provider-confirmed logout. Resources were removed. The new secure-field correction still requires hosted native execution; the real mobile client remains disabled.

Both `e43872b` browser jobs failed before credential submission: three discovery requests succeeded with HTTP 200, but the authorization request received no upstream response and recorded a transport error; the identity process remained running. All five established push jobs passed, including the patched backend/web build, real Android flow and iOS Keychain. The observed boundary is the fixture's upstream authorization transport, not successful native authentication.

Added an anonymous real-Keycloak login-form warmup before simulator boot, excluded from native authorization counters. The warmup must return a 200 username/password form and submits no credentials. Each proxied request now uses a fresh upstream connection, response hop-by-hop framing headers are removed, the upstream deadline is bounded at sixty seconds, and timeout/reset/header-error classifications remain allowlisted. Restored the job JVM's 768 MiB maximum while preserving compilation/runtime separation; only a fixed memory-failure category may be emitted from JVM output. **15 Node tests and JavaScript syntax/diff checks passed**. Warmup/transport behavior still requires hosted execution; no native browser pass or mobile activation is claimed.

The `ef16e90` push browser run **typed the password and submitted the real provider form**, confirming the secure-field interaction progressed. It then failed waiting for the private-store screen; no successful callback/token/API/logout result is inferred. The pull-request browser run failed earlier with zero authorization requests, demonstrating intermittent setup/discovery behavior. Reordered the runner to compile before starting the identity JVM and booting its cloned simulator, reduced the job-only JVM heap/CPU allocation, and added a pre-login HTTPS discovery/liveness check. This reduces resource overlap without claiming memory pressure as a proven root cause.

Added bounded in-memory fixture-credential comparisons, exact code/state redirect counts, public S256 token-request/response counters, transport/discovery diagnostics and fixed app-state flags. Raw values/HTML/callbacks/tokens are never emitted. Planned realm names are constrained to the generated fixture namespace before I/O; **15 Node tests passed**, including real-realm/path rejection, and JavaScript syntax/diff checks passed. The new sequence and counters require hosted runtime validation. Local Docker remains stopped, so no new real-provider preflight pass is claimed for this follow-up.

### Real protocol recheck — 2026-12-10

Both `150630c` browser runs verified the username before password entry, then observed a changed username and empty secure input after parent-application typing; no form POST was made. Switched secret typing and Return fallback to the secure element itself, so XCTest requires that field's keyboard focus, and prefer the keyboard toolbar's Next control before coordinate fallback. Native success is still pending. The push run had zero transport errors after warming five provider resources; the pull-request run recorded resource timeouts, which remain diagnosed separately from input routing.

Closed a command-runner timeout gap: normal process exit now permits only a one-second output drain if inherited pipes remain open, and deadline termination settles after a bounded five-second process-group cleanup even without a close event. Raw command/provider output stays filtered. JavaScript syntax/diff checks passed; the actual native rerun is required before recording a pass.

The `a69e576` Android native push job failed during the first Gradle download with `ConnectException` before executing storage tests. The next `150630c` Android job passed platform storage but failed before native application phases. Found that the job's first Flutter build used the default Gradle home while the driver switched to a separate cold project cache. Aligned the job with that existing project-scoped cache and added fixed network/build classifications to the privacy-filtered driver/test error summary. This removes a redundant cold download; the second failure's exact cause is not claimed without the new diagnostics. Native Android is retried by the next normal CI run.

Cache/diagnostic follow-up validation: PowerShell parsing passed; .NET Release build completed with **0 warnings/errors** and **59 deterministic tests passed**. Native runtime evidence remains a separate hosted check.

The `a69e576` pull-request run failed its explicit username-value check before submission; no credential POST/callback/token request was made. It also recorded an upstream timeout, while the duplicate push run timed out on upstream requests before fields became accessible. These failures remain open native evidence, not passes. The driver now scrolls fields above the keyboard/accessory area, taps the text area's left quarter, types through the browser, verifies the username before entering the secret, and requires the password input to remain secure. Submission uses the visible Go key with Return fallback; diagnostic field names avoid password-key redaction and contain only flags.

Extended anonymous warmup to require and fetch the provider's same-origin CSS/JS/link resources, bounded to 32 files and 8 MiB per static response. This prepares rendering dependencies before simulator boot; remaining upstream timeouts are classified by request kind without raw paths/queries. The real Docker protocol preflight passed with this resource warmup, and **15 Node tests plus JavaScript syntax checks passed**. The stock provider theme/form and all native OAuth/session checks are preserved. Hosted validation of the updated focus/asset handling is pending.

The `1b9fb81` pull-request browser run passed anonymous warmup, real discovery and native form loading in approximately ten seconds, with **zero transport errors**. It entered fields and tapped Sign In, but **zero credential POSTs** reached Keycloak and the form remained present. This is a browser input/submission failure before callback or token exchange. Replaced the potentially keyboard-covered web-button tap with the focused field's Return action, checking the public fixture username and reporting only masked-field presence/unknown flags. The provider still validates the actual generated password; no form prefill, authentication mock or credential bypass was introduced. The corrected native submission remains pending hosted execution.

Started the already-installed Docker Desktop for the updated protocol check. The `1b9fb81` preflight passed against its separate real Keycloak container: anonymous warmup with **zero native authorization requests**, strict untrusted/trusted TLS checks, accepted fixture credentials, exact code/state callback, public S256 token exchange, signed private reads, invalid-token/write denial and provider-confirmed logout. Its generated realm, container and certificates were removed; no containers remained running after cleanup. This is protocol/fixture evidence, not a native iOS browser pass. The hosted native run remains pending at this recording point.

### Native callback and private-screen handoff — 2026-12-10

The `9b5bd8c` push run accepted the actual fixture credentials (302), returned the exact code/state callback, completed one valid public S256 token exchange (200), and made two authenticated HTTPS fixture API reads with zero denials or transport errors. The secure-element typing correction is therefore exercised successfully. The UI test then failed finding the private-store heading through a static-text-only selector. Its duplicate pull-request run failed earlier waiting for provider fields; intermittent browser accessibility readiness remains separately recorded. All five established jobs passed in both runs, including real Android authentication/restoration/logout and iOS Keychain.

Updated private-screen selectors to tolerate Flutter accessibility roles and reactivate the still-running main app only after the system browser leaves the foreground. The driver requires process survival at callback handoff. Strengthened final assertions to require exactly one authorization/token exchange across process restoration, a real provider logout confirmation POST with 302 custom callback, cleared-storage error absence and signed-out process relaunch. No application authentication, TLS or business authorization behavior changed.

Validation: **15 Node tests**, JavaScript syntax/diff checks and the real disposable Docker/Keycloak protocol preflight passed, including the new logout confirmation/callback counters. The fixture's synthetic read-only API is not backend tenant-isolation evidence. Hosted execution of the handoff correction and full native restoration/logout gate remains pending; real mobile stays disabled.

The `cbcfbd6` pull-request run repeated the complete credential/code/token/two-read success with zero transport errors, then failed the browser-process background wait. SafariViewService can retain a foreground process state after its remote web view closes. The handoff now also accepts a closed browser web view with the main app foregrounded, still requires a surviving main process, and diagnoses a failed wait. Actual private-screen/restoration/logout assertions remain mandatory; this correction requires hosted execution.

The `b60124c` push run reached accepted credentials and an exact code callback, but a native alert remained over the live browser and no token request followed. Added only narrowly matched password-save dismissal (`Not Now`) and Merchora-named `Open` confirmation during callback handoff, with fixed numeric prompt classifications. The alert's actual kind is not inferred from its presence; hosted flags must establish it. The duplicate iOS run timed out on upstream authorization before fields. Both runs passed backend/web, standard live, Android builds and iOS Keychain; their Android native jobs failed before application phases (the PR run explicitly received Maven HTTP 429). These are failed attempts, not a full native pass.

The `09b48e1` pull-request run identified and dismissed a **password-save prompt** using fixed flags, then completed real code/token exchange and two authenticated reads with zero transport errors. The sixty-second handoff deadline expired before the closing browser finished transitioning; diagnostics subsequently observed its background state. Check for an already-closed browser before scanning prompts, allow a bounded three-minute handoff, and increase the whole native case/outer command ceilings to fifteen/twenty minutes for slow hosted UI calls. All behavior assertions remain intact; a full pass is still pending. Standard iOS build/Keychain and established build/live checks passed. Both Android jobs built/installed successfully but failed starting DDS before tests; this is recorded independently rather than bypassing the runner's required service.

### iOS continuation — 2026-12-11

Reviewed the completed `06a9069` runs. All five established jobs passed in both, including actual Android browser/secure-session checks and iOS Keychain. The push iOS browser job failed before form loading on an upstream authorization timeout; it did not exercise the latest callback wait. The duplicate browser job was cancelled. Retried only the failed push browser job on the unchanged commit; the full iOS gate remains pending until observed. No DDS bypass, native assertion relaxation or real client activation was introduced.

The targeted retry loaded real fields and submitted matching fixture credentials, then the upstream credential request exceeded sixty seconds without response headers; no code/token/API result followed. Password-save handling executed, but this is not passing native authentication. Increased only the fixture's upstream inactivity limit to three minutes, with bounded four-minute form readiness and five-minute callback handoff. Added fixed timeout flags for connection, completed upstream writes and response-header receipt to distinguish transport delivery from provider stalls; no body/header/URL values are logged. The existing fifteen/twenty-minute case/command ceilings remain. Hosted validation of this correction is pending.

Local validation on this date: **15 Node tests**, JavaScript syntax/diff checks and real disposable Docker/Keycloak protocol preflight passed, including strict TLS, signed API denial and confirmed logout. Generated fixture resources were removed. This remains protocol evidence; no native restoration/logout pass is claimed.

The `5d2c0c6` push run reached the actual **private-stores UI** after real credentials/code/S256 exchange and two authenticated reads, with zero transport errors or denials. Its first-store element existed and was tapped, but no detail request followed and the detail assertion failed. Replaced the arbitrary descendant match with the actual Material ListTile button, requiring it to be enabled and hittable; the pinned Material implementation marks tappable ListTiles as buttons. Added fixed detail/pagination phases. The duplicate run ended with no native authorization request and an enabled sign-in button. Initial sign-in now verifies the busy/browser transition and retries only an unchanged idle button once, stopping on known failure/cancellation/storage messages; exact single-authorization assertions remain required. No application/authentication code changed. Hosted validation of these driver corrections is pending; all five established PR jobs passed for `5d2c0c6`.

Reviewed the remaining driver against pinned provider source: Keycloak 26.4.7's base confirmation uses `doLogout=Logout`, which the previous two-spelling selector omitted. Added the actual label and a real-provider preflight assertion for its confirmation input; logout readiness uses the same bounded provider allowance. Pagination must now show the actual 21st fixture row, in addition to removing the load-more control, before process termination. These are stricter native UI checks, not a passing hosted result.

The real disposable Keycloak/TLS protocol preflight passed with the exact logout-input assertion; syntax/diff checks also passed. Native button/detail/pagination/restoration/logout validation remains the next hosted check. Superseded UI runs may be cancelled to release runner capacity; queued or cancelled runs provide no passing evidence.

The `ea53e88` push run **verified private detail, displayed store 21 and restored the session after real process termination**, with one authorization/token exchange total and six authenticated API reads. It also sent a valid token-free provider logout, submitted confirmation and received the 302 custom callback. Zero provider/transport/denial errors occurred. The test then failed with a transient accessibility-snapshot error during logout; signed-out relaunch is not yet proven. Its duplicate run failed earlier with a delivered login form but no accessible fields. All five established jobs passed in both runs.

Reworked callback waiting around the surviving app's completed UI, including an enabled signed-out button for logout, rather than querying Safari's disappearing remote accessibility process. Password/callback prompts are inspected only through the main app's observed alert mirror. Anchor the actual enabled/hittable logout button's measured screen point to that surviving app and keep explicit provider POST/callback plus local-error/deletion/relaunch assertions. Added fixed logout-confirmation/submission/local-signout/relaunch phases. These are driver-only changes and still require hosted execution.

### iOS system-browser gate verified — 2026-12-11

The production iOS simulator browser gate **passed end to end on `64dfdd2`**: [observed native job](https://github.com/nexaconnect12-lab/merchora-platform/actions/runs/48692905933/job/149672610946). Fixed phases reached private detail, the visible 21st paginated store, OS process termination/relaunch, provider confirmation, local sign-out and signed-out relaunch, followed by the runner's final success line and successful cleanup. Strict assertions require one authorization/token exchange across restoration, matching real fixture credentials, a valid code/state callback, at least six authenticated HTTPS reads without denial, actual provider logout POST/302 callback and no logout/storage error.

This proves real iOS AppAuth/Keychain/HTTPS interoperability with the synthetic read-only API. It does not replace backend tenant/store-isolation tests or physical-device/signing/production-TLS validation. The real mobile client remains disabled; all stores remain unpublished. Local protocol preflight and 15 Node tests passed separately. Android initially failed DDS startup with zero tests executed; its targeted retry then passed. **All six workflow jobs are green for `64dfdd2`** in the linked PR run. Failed and cancelled attempts above remain explicit; this is not full Phase 1 or release completion.

The duplicate `64dfdd2` push browser attempt received a 200 login form but never exposed accessible fields and submitted no credentials; transport/provider errors were zero. Added at most three native viewport swipes during initial readiness, only on a hittable system-browser web view, without reloading authorization, submitting credentials or altering provider HTML. Require a hittable username before entry and avoid scanning rendered provider text for the web-view-free system-consent fallback. Fixed label-count/known-error flags help distinguish offscreen/lazy accessibility from a browser error page without exporting text. Its hosted execution is recorded below; the completed `64dfdd2` result remains the baseline. JavaScript syntax and diff checks passed locally.

Viewport direction uses the existing username's measured vertical position when available; otherwise an exposed password indicates that the username is above it, with bounded alternating gestures when neither field is exposed. This avoids scrolling a below-viewport username farther out of view. No credentials are entered until readiness succeeds.

The accessibility follow-up **also passed the full native gate on `a0e41f1`**: [observed native job](https://github.com/nexaconnect12-lab/merchora-platform/actions/runs/48696130943/job/149683631553). The run exercised two viewport swipes, then actual secure credential entry and every private-detail/pagination/process-restoration/logout/signed-out-relaunch assertion, followed by final runner success and cleanup. Thus the new readiness path executed without adding authorization/token exchanges or weakening the established contract. The same commit's PR Android native job passed its actual test with zero skips; other build/live/storage results are tracked by their workflow runs.

The independent [PR native iOS job](https://github.com/nexaconnect12-lab/merchora-platform/actions/runs/48696138191/job/149683656548) also passed end to end on `a0e41f1`, exercising all three bounded viewport gestures before successful secure entry. **All six jobs passed in that PR workflow**: backend/web build/tests/audit, standard live security, Android build/unit checks, actual Android native flow, unsigned iOS/Keychain, and the full iOS browser scenario. Both fresh iOS jobs completed cleanup. The parallel push workflow's Android job was still running at this recording point; no result is inferred for that duplicate. This closes the simulator browser-validation slice, while real activation, physical devices, mobile setup and release gates remain open.

### Seller mobile development activation — 2026-12-11

Implemented the owner's next activation slice under ADR 0012. The persistent real `merchora-seller-mobile` client is **enabled locally**, alongside the reviewed Seller web client. Readback verifies public Code/S256, exact native callback/logout, no password/implicit/service-account grants, no origins/full scope/optional scopes and the reviewed default scopes. Four customer/Studio apps and the admin realm remain disabled; shipped mobile templates remain disabled. No real users, memberships or business records were seeded.

The shared issuer is `https://localhost:8443/realms/merchora` with API `https://localhost:5443`; all frontend/upstream bindings remain loopback. The transition's aggregate inventory was **profiles 0, legacy memberships 0, sellers 0, stores 0, tenants 0**, unchanged after activation and login-form checks. Populated identity/business bindings cause refusal before issuer transition. Keycloak users/subjects, Seller web client secret, session key and database are preserved; old HTTP-issuer sessions require reauthentication.

Added project certificates, opt-in Compose HTTPS hostname/backchannel, strict canonical JWT issuer validation and a Development-only exact internal metadata override. Proxy tests cover TLS trust denial, private/API routing, spoofed Host/forwarding headers, traversal and redirect rejection. Debug Flutter accepts only public CA bytes for the exact local HTTPS profile; release rejects this define. Trust remains connection/process/owned-device scoped. The optional isolated Chromium profile has a development-only leaf SPKI exception after strict CA/name/expiry preflight; no host-wide certificate installation or application TLS bypass occurred.

Executed local validation: **69 deterministic .NET tests** and Release build with **0 warnings/errors**; **17 Node tests**; Flutter formatting, analysis with **0 issues**, **19 unit/widget tests** with the opt-in smoke skipped in that ordinary run, followed by **1 explicitly enabled host Flutter TLS smoke pass**. Production Seller web build passed. The standard live suite passed **15 tests, 1 optional Android native case skipped**, both before and after actual activation. This includes real browser/session, issuer/audience/signature denials, PostgreSQL authorization/isolation/revocation, CSRF and store conflicts. The final isolated browser reached the real shared HTTPS provider form without submitting credentials; API anonymous/invalid-token denial and readiness passed. Apply convergence preserved activation, certificate and web secrets. PowerShell/JavaScript syntax and diff checks passed.

Failed intermediate attempts remain explicit: Windows web dependency restoration initially encountered an owned process's locked native module; stopping only that verified web process allowed restore/build/live checks to pass, and the script now fails early for that condition. Flutter PEM text in Windows compiler arguments failed before tests; a public base64 certificate define fixed the argument boundary. Startup ownership compares UTC creation ticks rather than locale-formatted dates. None of these failed attempts are counted as passing tests.

Native browser evidence remains the completed hosted `a0e41f1` Android/iOS jobs linked above, using disposable realms. The activation commit's hosted regressions run separately after push; no new hosted result is inferred here. No owned-device certificate import, actual shared-realm seller credential submission, physical hardware, signed release or production-TLS validation was executed. Mobile remains read-only; onboarding, staff, verification approval and publication are separate work. Phase 1 remains open.

### Explicit Seller mobile account/seller onboarding — 2026-12-11

Implemented the owner's next mobile onboarding slice using existing backend contracts; no API, migration, client-enablement or identity configuration change was needed. A separate signed-in screen reads the current self-only account/business status and offers distinct **Create account profile** and **Create seller business** submissions. Account provisioning sends no body; business submission sends only a validated name. Identity and initial owner membership remain server-derived. Existing businesses are read-only, new businesses remain PendingVerification, and no store or publication is created.

Native transport now supports byte-bounded JSON POST with the existing TLS, timeout, response-size and redirect-denial controls. Busy guards block concurrent duplicate submissions. Session epochs prevent late reads/writes from restoring setup after sign-out; 401 clears the secure session and 403 withdraws cached setup/store information. Conflicts and uncertain completion require explicit status refresh before further commands; neither backend facts nor unsaved names are silently overwritten. The form keeps drafts only in memory and destroys them on leaving setup/sign-out. A widget test detected draft loss when progress/error rows moved the panel; a stable widget key fixed it and the regression passed.

Executed: Flutter formatting, analysis with **0 issues** and **28 passing unit/widget/transport tests**, with **1 opt-in local TLS smoke skipped** in that ordinary run. Nine new tests cover explicit/no-auto writes, absent/existing profiles, duplicate taps, exact identity-free bodies/paths, name validation, conflicts, uncertain results, 400/429 handling, logout races, bodyless native POST, redirect refusal and narrow-screen form retention. Reused the current unchanged backend/live build for **2 targeted real Keycloak/PostgreSQL tests, both passed with zero skips**: shared-account concurrency and seller-onboarding isolation/revoked-owner denial. Those fixtures clean up their generated realms/schema and do not seed the persistent shared realm.

Android **debug APK build passed** with the reviewed local HTTPS/public-CA defines. An explicitly enabled host Flutter HTTPS smoke **passed separately**, checking canonical discovery and invalid-token rejection for both GET and the new account/seller POST paths. Persistent profile/legacy-membership/seller/store/tenant counts remain **0/0/0/0/0**; unrelated apps/admin remain disabled. No real credentials, business records or certificate keys were introduced. Local build outputs remain ignored.

Native onboarding UI against an actual device/browser session, iOS compilation on this Windows host, physical devices and signed releases were not executed here; mocked widget and existing live-backend tests do not substitute for those gates. Hosted source regressions run after push and are reported separately. Phase 1 remains open. See ADR 0013 and the mobile runbook.

### Explicit Seller mobile store creation — 2026-12-13

Implemented the owner's next slice without backend, migration or client configuration changes. After account/seller onboarding, the existing setup screen offers a private store name/slug form. The controller uses only the tenant from the current self-only seller profile; the existing backend still checks current founding ownership, global slug uniqueness and atomic membership grants. Opening setup/sign-in/GETs create no records. The POST body contains only normalized name/slug, and creation responses must match the tenant, facts and Unpublished state.

Drafts stay in the mounted form through loading/conflicts/readback and disappear on leaving setup/sign-out/expiry. Busy guards prevent duplicate taps. Conflicts and uncertain outcomes require **Review stores and ownership** before resubmission; ordinary setup refresh cannot bypass that gate. Confirmed creation refreshes private summary/list. A subsequent read failure retains its success receipt and cannot silently issue another POST; explicit receipt review also rechecks store-detail authorization. Session epochs ignore late responses and prevent subsequent private reads after logout. 401 clears the session; 403/404 withdraw private cached ownership/store data. No verification approval, settings, publication or revoked-grant repair was added.

Executed local validation: Flutter formatting and analysis with **0 issues**; **37 unit/widget/API/transport tests passed**, with **1 opt-in TLS smoke skipped** in that ordinary run. Nine new tests cover explicit/no-auto writes, missing seller, duplicate submissions, exact route/body and tenant restrictions, name/slug validation, response mismatches, conflicts, uncertain committed requests, post-success read failure, logout/401/403 behavior, 360-pixel interaction and draft disposal. Initial widget attempts missed offscreen controls; the driver now scrolls until controls are genuinely hittable, and both scenarios pass without suppressing hit-test warnings.

The **Android debug APK build passed** with the reviewed HTTPS public-CA defines. A separate explicitly enabled host Flutter HTTPS smoke **passed**, including invalid-token POST rejection for the store route. Reused the unchanged backend build for **2 real Keycloak/PostgreSQL tests, both passed with zero skips**: store creation/concurrency/private ownership isolation, and paginated discovery/revocation. Generated fixture realms/schema were cleaned. Restarted the installed Docker engine and verified owned loopback HTTPS/API/web services. Main profile/legacy-membership/seller/store/tenant counts remain **0/0/0/0/0**; unrelated apps/admin stay disabled. No actual shared-realm seller credentials were submitted or business records seeded.

Reviewed the previous onboarding commit's [PR workflow](https://github.com/nexaconnect12-lab/merchora-platform/actions/runs/48775081512): five jobs passed, including native iOS, iOS build/storage, Android build/unit, backend/web and standard live security. Its native Android job failed starting **Dart Development Service**, reporting **zero tests passed, one failed** before runtime assertions; it is not passing Android evidence. The new source's hosted regressions run after push and are reported separately. Native store-creation UI over an actual browser/device session, physical hardware, signed release and iOS compilation on this Windows host were not executed. Phase 1 remains open. See ADR 0014 and the mobile runbook.

### Mobile private store settings — 2026-12-14

Implemented the owner's recommended settings slice using the existing authorized configuration GET/PUT endpoints, without backend, migration or client-enablement changes. The store overview opens a tenant/store-bound private editor; policy text is not fetched or displayed in discovery/overview. Full replacement supports the backend's initial country/currency/language lists, 2,000-character description and 4,000-character policies. Blank optional text clears it. Initial revision zero requires deliberate supported-code selection. Requests carry only the seven fields and an exact integer expected revision; responses must match identity, normalized facts and next revision.

Conflicts and uncertain responses preserve both draft and original revision and block saving until explicit current-value comparison. Loading current values never updates the draft/base automatically. Keeping edits selects the current revision but still requires a separate Save; discarding explicitly loads current values. No automatic retry or silent overwrite occurs. Busy/session guards reject duplicate/repeated editor opening and late completions; 401 signs out and 403/404 removes the editor and private snapshots. Store-target keys and disposal clear drafts/comparisons on exit, expiry and logout. Policies are plain text only in the authorized editor and never logged or persisted in the vault. Stores remain unpublished.

Executed: Flutter formatting and analysis with **0 issues**, **48 unit/widget/API/transport tests passed**, with **1 opt-in TLS smoke skipped** in that ordinary run. Eleven added tests cover bounded fields/codes/revisions, revision-zero setup, full-replacement clearing, exact body/path/response identity, stale/uncertain results, explicit keep/discard choices, narrow layout, authorization loss, logout races, private text visibility, native UTF-8 PUT and redirect/body limits. The final **Android debug APK build passed** with the reviewed HTTPS public-CA profile. One explicitly enabled host Flutter TLS smoke **passed separately**, including real invalid-token configuration GET/PUT rejection.

Reused the unchanged backend/live build for **1 real Keycloak/PostgreSQL configuration concurrency/privacy/isolation test, passed with zero skips**. Main profile/legacy-membership/seller/store/tenant counts remain **0/0/0/0/0**, and unrelated apps/admin remain disabled. No shared-realm seller credentials were submitted, business records seeded or keys committed. The reviewed loopback services remain running. See ADR 0015 and the mobile runbook.

Reviewed the previous store-creation source's [PR workflow](https://github.com/nexaconnect12-lab/merchora-platform/actions/runs/49127422421): five jobs passed, including actual native Android, Android builds/unit, iOS build/storage, backend/web and standard live security. Its native iOS job failed at **provider-form-scroll**, exposing no accessible username/password fields and reaching no recorded private-screen assertions; it is not a passing run. Earlier successful iOS evidence remains recorded above. This settings commit's hosted regressions run after push and are not inferred here. Native settings/write-flow UI, physical devices, signed releases and local iOS compilation were not executed on this Windows host. Phase 1 remains open.

### Complete native Android Seller setup validated — 2026-12-14

Added a separate opt-in `SellerMobileCompletesNativeSetupAndRevisionConflict` case using the production Flutter widgets, real AppAuth/Chrome/Keycloak, Android secure vault and isolated PostgreSQL/API/YARP. The new generated `mobile-setup` identity begins without a business profile. Native UI submissions create its account, pending business and unpublished store. A foreign global slug conflict preserves the draft without exposing that store; native HTTP requests independently verify foreign configuration-read and store-create denial.

The device saves initial private settings, while a second real HTTP client uses only the generated identity's token read from its secure vault in test memory to make a concurrent revision. The UI must reject its stale save, retain its policy draft, load current values, explicitly keep edits using that revision and separately save. Optional return-policy clearing is checked. Production controller/widget reconstruction restores the actual vault session and reads revision-three settings without another browser credential submission. Provider-confirmed logout, local deletion and fresh signed-out reconstruction are required.

The complete case **passed locally on the owned Windows/WHPX Android API 35 emulator: 1 passed, 0 failed, 0 skipped**, in the 2026-12-14 11:34 Asia/Singapore run. Independent database assertions then passed: exactly **+1 profile, seller, tenant, tenant member, store, store member and configuration**, correct issuer/subject ownership, PendingVerification, Unpublished, revision **3**, exact fixture settings and cleared optional policies. The foreign store retained its slug and received neither a foreign membership nor configuration. Fixture realms/schema/hosts were removed. The separately rerun read-only native browser/discovery/secure-storage case **also passed: 1 passed, 0 failed, 0 skipped**, with its original unchanged-business-count assertion.

Failed attempts remain explicit: the first two stopped at the store-stage assertion. Single-submit browser handling fixed repeated credential POSTs observed while navigation was pending; a delayed-provider-response preflight now requires exactly one submission. Settled input focus, post-entry verification and scrolling relative to the actual native viewport fixed the device interaction. A visible-loading-frame widget regression passed without production state changes. A third attempt completed all native UI phases but was correctly rejected by the outer single-event check because the reporter echoed its final logout label twice. The emitter now reports each event once, with preflight assertions; event checks were not weakened. The final full run passed both native and database checks. Source-line numbers and fixed boolean classifications diagnose failures without raw provider/plugin/private data.

Executed additional checks: **Release build, 0 warnings/errors; 69 deterministic .NET tests; Flutter analysis, 0 issues; 49 Flutter unit/widget tests** with the opt-in local TLS smoke skipped in that ordinary run; **17 Node security/fixture tests**; browser-companion desktop CDP preflight for both fixture identities, delayed responses and invalid nonce/scenario denial; JavaScript/PowerShell syntax and diff checks. These build/unit/preflight checks remain separate from native runtime evidence.

CI now runs discovery and setup as separate filtered opt-in invocations on its job-owned emulator, retaining the original gate and a bounded 45-minute job ceiling. New-source hosted results occur after push and are not inferred from local passes. The setup fixture uses existing debug loopback HTTP; production TLS, Android OS process-kill restoration, physical hardware and iOS setup against a real backend are **not** claimed. The existing iOS browser fixture remains synthetic/read-only. Main profile/legacy-membership/seller/store/tenant counts remain **0/0/0/0/0**, unrelated app/admin flags and realm templates are unchanged, and no real seller credentials or business records were seeded. Only the verified emulator started for this task was stopped; main development services remain running. See ADR 0016 and the mobile runbook. Phase 1 remains open.

## Security review and limitations

### CI dependency advisory follow-up — 2026-12-10

The `ef16e90` push run failed .NET restore with NU1903 for the existing transitive `Microsoft.Bcl.Cryptography 10.0.2`, following the updated [GHSA-jhxf-6qff-p2jg advisory](https://github.com/advisories/GHSA-jhxf-6qff-p2jg). Pinned the advisory's patched **10.0.16** directly in the API, covering its test-project consumers. Local restore and Release build passed with **0 warnings/errors**, and **59 deterministic tests passed**. No audit suppression, SDK/runtime installation or application behavior change was used. Existing local .NET runtime 10.0.11 still requires a separate patched-runtime update before deployment; the package override is not a host-runtime upgrade.

The optional local Docker preflight rerun on this date stopped before fixture creation because Docker Engine is not running. The prior successful protocol preflight remains recorded above; no new local protocol pass is claimed. Hosted iOS browser execution continues independently of local Docker.

Reviewed JWT audience/issuer validation, exact membership scope, default denial, separation of approval/publication, disabled unconfigured clients, loopback bindings and credential handling. No real credentials, production signing material or provider keys were added. Environment templates contain explicit placeholders; local `.env`, local settings and outputs are ignored. Delivery requires a staged-content review before every commit.

Private business/store labels are returned only by authenticated owner-scoped endpoints; store reads additionally require store membership. The offline signing key is deterministic test-only material, confined to the test assembly. Public app and admin clients are not production-ready. No paid AI, live commerce, public exposure, billing, marketplace calls, 3D or AR was enabled.

## Blockers and next recommended task

Docker/scope blockers are resolved. Sandboxed runtime/network/test operations used approved execution outside the sandbox. Real Chromium seller-web callback/session/logout, backend live checks and prior hosted Android/iOS simulator browser/session gates pass. Only reviewed local Seller web/mobile development clients are enabled; customer/Studio/admin and mobile templates remain disabled. Owned-device/shared-realm seller sign-in, physical devices, production TLS/shared sessions/refresh/back-channel logout, key rotation, administrator MFA and release operations remain later gates. No public exposure or live commercial integration was activated.

Next recommended implementation slice: native iOS complete Seller setup validation against a real isolated backend, preserving the independent read-only browser gate and explicit conflict/isolation assertions. The current iOS synthetic API cannot prove setup writes. Verification administration, physical-device, claimed-link/signing and production release work remain later gates. Stores remain unpublished; limitations remain in [risk register](RISK_REGISTER.md).
