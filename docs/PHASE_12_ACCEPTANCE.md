# Phase 12 · Isolated checkout acceptance

Closed for generated in-memory development under the owner's conditional approval. Implementation tested through 24ce452 on Windows.

Run `./scripts/test-phase12.ps1` from PowerShell with cached .NET dependencies, Seller web Playwright Chromium and loopback port 4180 available. Run separately from other builds. The script initially failed at the focused test step during concurrent regression and passed in full on a standalone rerun.

- 20 focused tests passed across the order book and checkout. Review takes no hold. Confirmation checks all stores before publishing the in-memory changes. Seller-specific children keep separate reservations and revisions.
- Chromium exercised the inventory and checkout simulators with generated data. The 375 px checkout scenario reduced a two-unit hold, cancelled the remainder, shipped a sibling and separately expired unpaid orders. It also covered an oversized cart, stale confirmation and a pre-order quote.
- 34 release-policy tests passed and assessment returned the expected HOLD.
- Separate Release platform regression with xUnit collection parallelism disabled passed 725, skipped 514 and failed zero. Skipped cases provide no acceptance evidence. A separate live-security run reported failure and remains unresolved outside this isolated scope.

The [simulator](modules/multi-store-checkout.md) shares one temporary checkout across local tabs. Reset starts another checkout. Stopping the process discards state. Buyer and seller buttons simulate roles. Connected apps, durable transactions, live authentication, payments, integrations and release are outside this acceptance. Paid AI, publication and managed scopes stay disabled.
