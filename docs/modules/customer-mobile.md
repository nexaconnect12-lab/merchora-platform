# Merchora Customer mobile

The development app uses its own platform identifiers. No public storefront, paid AI, payment, order dispatch or release signing. See [roadmap](../DEVELOPMENT_ROADMAP.md).

## Phase 7 · Slice 1 — Flutter foundation

Separate Android and iOS targets with Discover, Cart, Orders, Inbox and Account navigation. Flutter analysis and the signed-out navigation test passed.

## Phase 7 · Slice 2 — Shared identity protocol and private session

Customer uses its own AppAuth system-browser PKCE client, callbacks and secure vault. Only debug builds can target generated customer realms. The local test API checks issuer, audience, client, subject and expiry. Restore revalidates before exposing account state. The shared mobile client remains disabled. Three tests, Flutter analysis and the .NET fixture build passed.

## Phase 7 · Slice 3 — Private store discovery

Debug builds support guest discovery of two synthetic stores by city, name or description with a following filter. Release builds have no public directory. Flutter analysis and five tests passed.

## Phase 7 · Slice 4 — Product search and variant details

Shop all products or browse one store. Filter by category and favorites, sort by title, and select variants. The catalog uses four existing synthetic Phase 2 images and integer USD cents. Flutter analysis and six tests passed.

## Phase 7 · Slice 5 — Single-store cart

Combine variants and edit quantities within one sample store and mode. Ready stock uses fixture limits and pre-orders allow up to ten units per variant. Totals use integer cents. Flutter analysis and seven tests passed.

## Phase 7 · Slice 6 — Private checkout and order tracking

Signed-in customers can review a test order with a synthetic address. A loopback-only in-memory fixture validates catalog prices, mode, stock and owner on every operation. Unchanged cart retries retain the same request ID. Explicit demo actions simulate a seller quote at the estimated price, shipment and delivery. No Seller data or payment provider is connected. Seven Flutter tests, analysis and dotnet fixture checks passed.

## Phase 7 · Slice 7 — Customer notifications

Every order change adds an in-app event. Refresh the inbox and acknowledge updates for the current order revision. Read status is subject-bound in the temporary API. No external push service. Eight Flutter tests and fixture checks passed.

## Phase 7 · Slice 8 — Private account preferences

Save a sample display alias and default demo address with revision checks and account isolation. Signing out or losing a session clears order data, preferences, cart and local favorites. The configured login uses the shared identity protocol. No actual customer address is collected. Nine Flutter tests and server checks passed.

## Phase 7 · Slice 9 — Acceptance

[Private Flutter acceptance and reproduction](../PHASE_7_ACCEPTANCE.md) passed. For guest discovery, run `flutter run` in `apps/customer-mobile`. The authenticated flow requires the generated service and dedicated test client. The test runner is `scripts/test-customer-mobile.ps1`.
