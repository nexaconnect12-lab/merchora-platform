# Phase 5 · Slice 8 — Private manual marketplace export

**Closed for private Seller web on 2026-12-26.** The owner approved closure conditional on the checks below. No further approval is pending for this boundary.

## Evidence

The Slice 8 revision contains the tested client with a browser-safe channel list separated from the server validation module. Production build, EF alignment, 682 enabled .NET tests, TypeScript and 122 Seller tests passed. The default run skipped 513 opt-in tests. Chromium cutout, photo Gallery, availability, image formatting and ZIP tests passed. The separate live Keycloak, PostgreSQL, private storage, desktop and Android Chrome emulator workflow passed including Store export after Seller web restart. The 17 existing development drafts and photo fingerprints remained unchanged.

The live run took 8 minutes 38 seconds using headless Android Chrome, software graphics and a temporary 720 × 1616 display at 280 dpi. The original 1080 × 2424 display at 420 dpi and the three development mappings were verified afterward. Only the disposable loopback catalog client uses a 900-second access token for the combined test. The application session policy is unchanged.

## Scope and use

In **Studio → Browse private catalog**, select one to five products. Choose a destination and **Check export readiness**. Resolve issues in the product workspace. Approve the listing for that specific destination after reviewing current prices, stock, confirmed facts and the approved photo. Return to the catalog and select the updated revision.

Check category and brand, name the model attribute and supply shipping instructions and packed weight in grams. These inputs apply to this download only. Choose **Download private ZIP**. Keep the resulting file private. Once downloaded it is outside Merchora access control. Check free text and image contents before sharing.

Every package contains products.json and one approved image per product. Each marketplace package also contains a JSON worksheet named for the destination. These are Merchora working formats for manual entry. Check regional requirements separately. No official template certification, account connection, dispatch, public links, publication or paid AI. Managed scopes remain disabled.

## Delivery ledger

| Slice | Revision | Coverage |
| --- | --- | --- |
| 1 | eb89162 | Bounded selection, scoped listing reads and explicit download |
| 2 | d5a62e5 | Destination mapping, verified quantities and shipping |
| 3 | 566f62a | TikTok Shop grouped SKUs and options |
| 4 | 9e52f43 | Shopee tiers, model indexes and logistics |
| 5 | 0ac59e3 | Lazada attributes and SKU offers |
| 6 | 5cec687 | Full-frame image formatting and size reporting |
| 7 | 3484874 | Private validation report, request references and retries |

## Reproduce

From apps/seller-web run `npm run check`, `npm test`, `node tests/export-image-browser.mjs` and `node tests/export-browser.mjs`. The browser test uses synthetic responses to inspect four actual Chromium downloads, repeated-package references, changed approval and denied image reads. The image test decodes the generated files and checks dimensions, padding, edge preservation and invalid inputs.

Build Seller web in production mode, then follow the [owned stack procedure](PHASE_4_ACCEPTANCE.md#reproduce-the-live-check). The Phase 4 catalog test now also requires a private Store export after approval and the web restart. Android intercepts the generated download in the test tab and inspects its ZIP before filesystem delivery. It verifies the approved version, selling price, count, shipping and absence of supplier, cost and receipt data. This uses the existing generated catalog fixture and its scoped session.

History is a maximum of 20 request references per store, session and tab. No archive is stored on the server. A repeated byte-identical archive has the same reference. Clearing session storage removes local history. A failed or interrupted attempt requires another explicit review and download. Existing exports are never revoked remotely. Physical-device testing, native clients, direct integrations, production release and Phase 6 storefront and order handling remain separate.
