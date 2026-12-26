# Phase 7 · Slice 9 — Private Flutter customer acceptance

**Closed on 2026-12-26 for private Flutter development.** The owner made closeout conditional on Flutter regression, isolated API checks and an Android emulator customer journey. All passed. No further decision is pending for this boundary.

## Delivery ledger

| Slice | Commit | Evidence |
| --- | --- | --- |
| 1 | a7ab0ec | Android and iOS project targets and signed-out navigation |
| 2 | 6ff607b | System-browser PKCE, secure session restore and server-side token validation |
| 3 | 70fd0a5 | Guest discovery by store, description and city, with following |
| 4 | 8c2513a | Product search, category, sorting, favorites, photos and variants |
| 5 | 0eb337a | One store and one fulfilment mode per cart, exact totals and limits |
| 6 | bbc7d6a | Demo checkout, scoped order history, retry, cancellation and fulfilment rehearsal |
| 7 | 98a7b08 | In-app order events and revision-checked acknowledgements |
| 8 | 6db507c | Alias, default demo address, account isolation and session cleanup |

## Results

- Flutter 3.50.3 and Dart 3.14.3 on Windows. Formatting, analysis, nine tests and Android debug APK build passed. The iOS target was scaffolded and configured only.
- The separate .NET fixture verified concurrent reservation, actor isolation, price changes, cross-store denial, replay, stale updates, simulated quote acceptance, delivery and profile revision handling. Anonymous order reads returned 401. The standard .NET run passed 688 tests with 513 opt-in skips. Seller TypeScript and 124 Seller tests passed.
- The Pixel 10a Android emulator ran the installed Flutter integration test with a generated Keycloak realm and private loopback API. The browser driver checked the customer client, callback and S256 PKCE. Android returned the login callback to the original AppAuth activity after removing the empty task affinity from the Flutter template. The test saved profile preferences, restored a session in a new controller using secure storage, opened Orchard Home, filtered Drinkware, selected the large mug and verified USD 16.50. It placed a test request, verified reservation, cancelled it, acknowledged two inbox events and signed out through the browser. Local session clearance was verified.
- The passing run used 720 × 1616 at 280 dpi with software graphics. The emulator returned to 1080 × 2424 at 420 dpi. Test package, service, container, debugging forwards and fixture reverse mappings were removed. The existing development reverse connections on 58080, 8443 and 3000 remained.

## Reproduce

Run from the repository root with PowerShell 7, Flutter, the Android SDK, .NET 10, Docker, Node and the Seller web Playwright dependencies. Use a dedicated unlocked emulator-5554 with Chrome ready, no installed dev.merchora.customer package, free loopback ports 18880 and 15880 and no competing device automation. Use the same tools to inspect any remaining debugger mappings after an interrupted test. Preserve unrelated mappings.

```powershell
dotnet run --project tests/CustomerPreview -- --check
./scripts/test-customer-mobile.ps1
```

The second command creates a temporary Keycloak 26.4.7 container, a randomized test realm, generated customer, independent public client and audience, and starts the local test API. It runs an instrumented application, then cleans up. No reusable credentials are needed. The Android test harness uses the existing Seller web Playwright installation to drive only the generated customer login and logout forms.

To explore the guest catalog without sign-in, run `flutter run -d emulator-5554` in `apps/customer-mobile`. The ordinary debug app does not connect to a customer service without a generated test realm.

## Limits

Two synthetic stores and four sample photos are independent of the actual Seller catalog. Guest preferences and cart are held in app memory. Customer preferences, stock reservations, history and inbox are scoped to the temporary service process, with up to 40 orders per account and 200 per fixture. Pre-order quotes and deliveries use explicit simulated actions. Notifications are in-app on refresh. Only synthetic names and addresses are selectable.

Shared identity activation, real Seller integration, durable commercial orders, iOS validation, physical devices, push delivery, payments, signing and distribution remain separate. Paid AI, publication and managed scopes remain disabled. Phase 8 has not started.
