# Production Integration · Stage 15 — Return inspection

## Private storefront approval

Recounting an unchanged variant or approving a restock preserves private store approval and listing revision. The Customer catalog checks verified inventory separately and deducts reservations. A zero physical count blocks the ready-stock offer until verified stock returns. A damaged unit cannot replenish it. Changes to product, variant, photo, price or source details still require review. Marketplace approval rules are unchanged.

Existing approvals that match their original stock and product details remain usable. The first recount upgrades the matching store binding in the inventory transaction. If a previous recount already left the listing in **Needs review**, check its preview, save the current draft, submit it and approve privately. The upgrade never assumes why a previously stale listing lost approval.

## Inspect a return

In Seller web, open a received or refunded split order and select **Inspect return** beside the item. The link opens that variant in the product workspace.

1. Inspect one or more units of the same grade. Record like new, good or damaged with a reason. Split a mixed return into separate entries.
2. A seller with product approval permission can approve inspected sellable units separately. The same authorized person may perform both steps. Current source verification and the same physical count and variant are required.
3. Quarantined units appear separately in analytics. Confirm a write-off only after removing the damaged goods. A write-off reduces quarantine without changing sellable stock.
4. A newer count or missing dispatch history blocks automatic addition. Check actual sellable units, correct the count if necessary, then confirm already counted. This records the resolution with zero stock change. Never add a previously counted return twice.

The server checks store, draft, order line, revisions and remaining balances under the stock update lock. A conflict or uncertain response requires reloading before retrying. No inspection action changes refund, settlement, reservation or Customer history.

Inventory movement history starts when this version is installed. Counts, dispatches and return actions append to the variant stock JSON in the same transaction. Each entry retains server time, actor profile, SKU, revision, units, before and after quantities, damage delta and applicable order, grade and notes. This application history grows with the variant and has no independent tamper-proof archive. Avoid personal data in notes.

Use `./scripts/start-manual.ps1 -Rebuild` at the next stopped-stack startup. No migration or backfill is required. Keep older writers offline once upgraded because they cannot preserve new JSON fields.

Run `./scripts/test-customer-shopping.ps1` for disposable PostgreSQL recovery and Flutter checks. From apps/seller-web run `node tests/return-inspection-browser.mjs` for the isolated Chromium form test. Paid AI, publication and managed scopes remain disabled.
