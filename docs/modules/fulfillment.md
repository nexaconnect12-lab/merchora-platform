# Private fulfillment and returns

Generated stores and local simulated shipping and payments only. Paid AI, managed scopes, publication and live transfers remain disabled.

## Stage 7 · Persist shipment milestones and reconcile delivered returns

An authenticated buyer can POST a confirmed child and revision to /api/customer/split/{id}/return after delivery, before settlement. One full child return is supported. Seller approval and receipt are separate steps. Open returns block settlement. Received returns require refund of exactly the remaining capture. Returned stock stays outside verified inventory pending a physical recount. 74 checks passed with two opt-in skips.

## Stage 7 · Connect Flutter tracking and return requests to Seller review and refunds

The Flutter timeline exposes seller shipment references and dated milestones. A confirmed buyer request opens one return on an eligible seller order. Seller web supports in-transit updates, approval, decline and receipt. The payment dashboard blocks intervening adjustments and displays the exact remaining return refund. 15 Flutter tests and 128 Seller tests passed with analysis and type checks.

## Reproducing acceptance

Run ./scripts/test-android-split.ps1 -Device emulator-5554 on a dedicated booted emulator with no Customer installation, using the local .NET, Android, Flutter, Next.js and Playwright prerequisites. Reserve loopback ports 15884 and 15885. The default command builds both clients. Use -NoBuild only with freshly prepared matching artifacts.

The Android and Chromium run shares a generated SQLite fixture. A generated Seller session connects Next.js server actions to a test-only Seller adapter. The Android fixture uses a generated signed Customer identity. The bridge offers fixed routes and a temporary Seller token, without shared user data or live provider credentials. Sign-in and deployed HTTPS are separate checks.

The first checkout tests partial cancellation. The second takes one payment for two sellers. In Chromium the first seller refunds THB 25, packs the shipment, records TEST-ANDROID, marks transit and delivery, then receives the Flutter return and refunds the remaining THB 75. The second seller settles separately through the API. The final Android launch checks tracking, refund recovery and the unchanged sibling balance. The fixture verifies operation counts and stock availability.

Run ./scripts/test-customer-shopping.ps1 separately for migrated PostgreSQL retry, rollback and restart coverage. After an uncertain result, refresh the order and statement before taking the next step. Financial reconciliation does not authorize a physical stock increase. Item-level returns, exchanges, post-settlement reversals and carrier callbacks remain outside this private flow.

## Stage 7 · Validate Seller browser fulfillment and Android return recovery together

The isolated three-launch acceptance passed through Flutter, Next.js, .NET and SQLite. Separately, five PostgreSQL checks, 16 Flutter compatibility tests and six platform checks passed. Private Stage 7 acceptance complete. Phase 9 commercial launch remains on HOLD pending owner approvals.
