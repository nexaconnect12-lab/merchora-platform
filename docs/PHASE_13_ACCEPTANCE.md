# Phase 13 · Advanced analytics

Closed under owner approval for isolated in-memory development only. No further owner decision is pending within that scope.

Run `./scripts/test-phase13.ps1` with cached .NET dependencies, Seller web Playwright Chromium and port 4180 free. This reuses the checkout regression runner. For manual exploration after the build run `dotnet tools/commerce-simulator/bin/Release/net10.0/CommerceSimulator.dll` and open http://127.0.0.1:4180/analytics.html. Stop with Ctrl+C.

| Generated Sage period ending 2026-01-30 UTC | Payments | Gross SGD | Refunds SGD | Net SGD |
| --- | ---: | ---: | ---: | ---: |
| 7 days | 4 | 78 | 12 | 66 |
| 30 days | 19 | 372 | 42 | 330 |

Chromium verified both rows, daily breakdown, out-of-stock display, 375 px layout and changing checkout inventory through shipment. Harbor and Orchard use the separate checkout clock and reset with that demo. The local store switcher simulates seller identities. No real authorization or connected app acceptance is claimed.

24 focused commerce tests passed, including seller isolation, refund timing, quote allocation, partial cancellation and hold expiry. The separate serialized platform regression passed 729 with 514 skipped and zero failures. Skips provide no evidence. All 34 release policy tests passed. Phase 9 launch remains on HOLD. Live security, persistent reporting and production deployment remain separate. Paid AI, publication and managed scopes remain disabled.
