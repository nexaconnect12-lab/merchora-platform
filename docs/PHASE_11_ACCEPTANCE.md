# Phase 11 · Advanced Commerce acceptance

**Closed for isolated development** under the owner's interactive simulator and passing-test boundary. Phase 9 commercial launch stays on HOLD. No production enrollment or live payment, catalog publication, shipping provider, external notification, settlement, paid AI or managed scope is enabled.

## Try it locally

Use .NET 10 from the repository root. With the SDK and local cache available, build and run:

```powershell
dotnet restore tools/commerce-simulator --source "$env:USERPROFILE/.nuget/packages"
dotnet build tools/commerce-simulator -c Release --no-restore
dotnet tools/commerce-simulator/bin/Release/net10.0/CommerceSimulator.dll
```

Open [the simulator](http://127.0.0.1:4180/) on the same computer. No Seller account, Docker or credentials are required. Keep the terminal open. Press Ctrl+C to stop and discard the fixture. The operator simulates both roles. Local processes and tabs share the fixture. Refresh after another tab acts. Only generated products, integer quantities and synthetic actions are supported.

1. Reserve two Harbor mugs. Five physical units become two held and three available. Advance 15 minutes before mock payment. The hold expires and all five units become available again.
2. Place another order. Confirm as Seller, mock pay as Buyer and pack. Set the physical count to zero. A shortage blocks shipment while preserving the commitment. Correct the count, ship and deliver. Check the TEST tracking and the reconciliation history.
3. Request an Orchard jug. Quote the final order total in SGD cents. Accept as Buyer, mock pay and refund. Verify mug counts remain unchanged. Reset the fixture to start over.

## Evidence

Run `pwsh -NoProfile -File scripts/test-phase11.ps1` with restored platform test dependencies, built simulator dependencies, Seller web dependencies and Chromium. Stop the interactive simulator first so the test has exclusive use of port 4180.

- Thirteen isolated cases passed. They cover contention for the final unit, batch atomicity, scope and ownership, replay, expiry, cancellation versus payment, pre-order price consent, mock refunds, shipment, variance handling and net stock on two simulated channels.
- The browser scenario passed through real loopback requests, including stale-state rejection, shortage protection, delivery, quote acceptance, refund, reset and a narrow viewport.
- The broader platform run passed 718 tests including the new cases, with 514 skipped. Live fixtures including the existing commercial persistence test were outside this run. All 34 release policy tests passed and the launch check returned HOLD.

## Limits

The single-store simulation keeps mutable state in one process and deliberately loses it on restart. The generated clock advances manually and expiry is observed on the next interaction. The 15-minute hold and simulator limits are test choices. Seller confirmation does not extend the original deadline. The order engine supports multi-line checkout while the browser uses one line per demonstration order. Payments and refunds are status changes only. The channel projection is covered in the domain suite.

Shared Seller and Customer APIs remain unchanged. Real deployment would require fresh actor authorization, durable transactional reservations and expiry, recovery, operational limits and renewed release qualification. The Phase 9 snapshot predates this implementation. Do not substitute its evidence for a new build.

The next proposed roadmap scope is isolated multi-store checkout, subject to owner direction.
