# Private product catalog

Open **Variants and catalog** on a saved draft. The workspace requires current store product editing rights. All changes require explicit saves and exact revisions. Save one form at a time. Each successful action reloads the workspace. No marketplace calls or publication.

## Phase 4 · Slice 5 — Product variants and seller SKUs

Each draft supports up to 100 size and color combinations including one standard option with both fields blank. Archived options reserve the combination and SKU. Store-wide seller SKU checks include draft and variant writes under a shared store lock. Manufacturer SKUs remain separate. API, TypeScript and 115 Seller tests passed. Inventory is next.

## Phase 4 · Slice 9 — Explicit private product conversion

A Ready draft with an active variant can be converted after review. Each source draft has one private master ID. Confirmed attributes, active variant details and the highest approved photo reference are copied on explicit creation or refresh. The photo may be absent. Costs, seller notes and stock are separate. Six scoped tests, TypeScript and 115 Seller tests passed. Catalog browsing is next.

## Phase 4 · Slice 10 — Catalog browsing and batch management

Browse 12 products per page. Search by product name or variant SKU, sort by name and filter archived status or approved photos. Select up to 50 of one status across pages. Review then confirm an atomic archive or restore. The server rejects unauthorized, stale, duplicate and mixed-status operations. Seven scoped tests, TypeScript and 115 Seller tests passed. Private listing controls are next.

## Phase 4 · Slice 11 — Private listing previews and approval

Each store product keeps separate store, Shopee, Lazada and TikTok Shop listing drafts. Edit title and description, review the selected approved photo reference, active variants and destination prices, then explicitly submit. Approval and rejection require product approval rights in addition to editing rights. Stale inputs require a fresh draft. Archive remains private. No published transition, public endpoint, external call or paid AI. Eight scoped tests, TypeScript and 115 Seller tests passed. Consolidated acceptance remains.
