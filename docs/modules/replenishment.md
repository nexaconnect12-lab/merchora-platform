# Production Integration · Stage 16

## Seller web

1. Manage suppliers under **Manage sourcing**. Create or edit a source shop and link it to the product. Use **Review and renew availability** for a saved check. Confirm purchases explicitly and recount after renewal. Expiry still blocks selling.
2. Record a physical count for each SKU, including zero if appropriate. Set **Low stock alert** to the minimum available balance after reservations. The default is two. Alerts appear in the workspace and analytics only.
3. Under **Supplier purchase orders**, record a private order against the linked, verified shop. Use a unique PO reference per SKU. References allow 1–40 ASCII letters, digits, underscores and hyphens. Open balances prevent variant changes. Closing a balance preserves previous receipts.
4. A product approver can receive inspected units in parts. Use one unique delivery reference per PO and delivery. Do not count the same units in a recount. Receiving requires current verification and a matching shop and stock count. Changed sources may require closing the old balance. Review history before retrying an uncertain response.
5. Use **Adjust sellable inventory** for verified corrections with a reason. Reductions cannot consume reservations. Use the separate return inspection workflow for returns. Check inventory movement history for operator, time, quantities and references.
6. Analytics estimates days of cover from gross dispatches during the selected period. No dispatches means unknown cover. Suggested units cover reservations and restore one unit above threshold after incoming orders. Incoming goods are never sellable until received.

## Flutter Customer

Choose **Refresh availability** in the multi-store cart or review. Unavailable selections and changed prices require reselection. The server checks each checkout again. There is no background push.

## Development acceptance

Run `node tests/replenish.mjs` in apps/seller-web and `./scripts/test-customer-shopping.ps1` from the repository root. Use `./scripts/start-manual.ps1 -Rebuild` after stopping the old manual environment. New records extend stock JSON. Keep old writers offline. Movement and PO history grow with the SKU. This is private record keeping with no external purchasing, paid AI or publication.

The separate Android rehearsal uses `./scripts/test-android-split.ps1 -Device emulator-XXXX` with a dedicated emulator without Customer installed. It needs ports 15884 and 15921 and builds Seller in .artifacts/split-seller to preserve the running manual site. Use a full build after source changes.
