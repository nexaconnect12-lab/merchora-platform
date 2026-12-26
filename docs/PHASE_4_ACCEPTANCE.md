# Phase 4 · Slice 12 — Private sourcing, pricing and catalog acceptance

Application candidate `ab6f7b3c0a692e9156a7c7a6a6281487f04ec767` on `feature/product-studio-foundation`. The owner approved private Seller web closeout conditional on regression, live stack and Android emulator acceptance.

**Closed on 2026-12-26.** Regression, live desktop and Android emulator Chrome checks passed, including private approval readback after the Seller web restart. No further owner decision is pending for this development boundary.

## Coverage

| Slice | Revision | Checks |
| --- | --- | --- |
| 1 | ac0d5b7 | Create and link a source shop in the current store |
| 2 | 39fab3f | Save retail and discounted costs with explicit currency |
| 3 | dd7ad4b | Upload and retrieve private evidence |
| 4 | 6746ad4 | Check fulfilment, purchase and physical verification |
| 5 | 30ff166 | Maintain size, color and SKU with store uniqueness |
| 6 | 3956fb2 | Invalidate counts on changed inputs or expired verification |
| 7 | 8349193 | Calculate variant prices with expenses, fees and profit targets |
| 8 | bdfae63 | Convert channel prices using seller-entered exchange rates |
| 9 | 0419759 | Convert confirmed facts and approved photo reference to a private store snapshot |
| 10 | d51d2c2 | Search, filter, archive and restore, including stale second-page rejection across 13 products |
| 11 | ab6f7b3 | Review and approve a private listing, check authority and reject stale inputs |

## Regression and upgrade evidence

On 2026-12-26 the EF model check, Release builds and 682 enabled .NET tests passed. The standard run skipped 513 opt-in tests. Seller TypeScript, 116 Seller tests and the cutout, photo Gallery and availability browser checks passed.

Applied the seven migrations from SourcingAvailability through PrivateListings in the isolated development fixture. Before and after fingerprints matched for 17 drafts, 199 facts, 239 evidence records, 13 original bindings, seven angles, eight photo versions and one approval. No digest mismatches or automatically created variants or catalog products. This check is separate from the fresh generated browser fixture.

## Reproduce the live check

Use the local test prerequisites in `scripts/test-studio-originals.ps1`, a current production Seller web build and an unlocked emulator-5554 with Chrome open on a blank tab. Leave device port 8080 free. From the repository root in PowerShell run the following.

```powershell
$port = adb -s emulator-5554 forward tcp:0 localabstract:chrome_devtools_remote
if ($LASTEXITCODE -or $port -notmatch '^\d+$') { throw 'Chrome forward failed' }
try {
    $env:WEB_TEST_ANDROID_PORT = $port
    $env:WEB_TEST_PHASE4 = '1'
    ./scripts/test-studio-originals.ps1
} finally {
    Remove-Item Env:WEB_TEST_PHASE4, Env:WEB_TEST_ANDROID_PORT
    adb -s emulator-5554 forward --remove "tcp:$port"
}
```

The generated Keycloak, PostgreSQL and private object storage workflow uses a synthetic pouch and waits across request windows. Desktop seeds the confirmed draft and original. Android Chrome edits, approves and restores photos, then exercises sourcing through listing approval. After restarting the temporary Seller web process, require four verified units, approved listing revision 3, USD 3.00 and approved photo v2. Check mobile width and exclude supplier, cost and profit from the listing preview. The test must emit both Android completion markers.

## Scope

A private approval never publishes. Each store has its own snapshot. Exchange rates are manual. Physical devices, release, real marketplace integration, Phase 5 export and Phase 6 reservations and order acceptance remain separate. Paid AI, publication and managed scopes stay disabled.
