# customer-shopping

Planned delivery: Phase 6 web; Phase 7 mobile. See the authoritative [roadmap](../DEVELOPMENT_ROADMAP.md).

Phase 6 uses authenticated private previews only. Public discovery and guest access remain disabled.

Requirements and next work: Provide guest store/product discovery and shareable URLs, search, variants, favorites and store following. Protected cart/orders/profile operations need authentication. Initially single-store checkout.

Owner [agreement](../PROJECT_AGREEMENT.md) governs scope. Validate authorization, tenant/store isolation and affected documentation whenever this module changes.

## Phase 6 · Slice 1 — Private storefront preview

From the private catalog, open Preview storefront for grid and list views. A scoped read checks current editor access, active product, approval, photo, availability and prices. Only customer-facing fields and internal preview references cross this boundary. Unavailable entries are omitted from each twelve-candidate page. Nine API tests, TypeScript and 122 Seller tests passed.

## Phase 6 · Slice 2 — Private discovery and product links

Search approved titles, brand, category or model across catalog pages. Filter by exact category and mode and sort by catalog name. Product URLs recheck the same store authorization and current listing. Nine scoped tests, TypeScript and 122 Seller tests passed.

## Phase 6 · Slice 3 — Product details and preferences

Switch variants to see their current price and verified quantity or an estimate requiring confirmation. Follow the preview store or mark favorites. Only identifiers persist within this tab and session. TypeScript, 122 Seller tests and mobile-width Chromium preference isolation passed.

## Phase 6 · Slice 4 — Single-store preview cart

Add up to ten variants of one mode and currency. The tab keeps cart snapshots for browsing between pages. Edit quantities, remove lines or clear the cart. Totals use integer minor units. No reservations occur in the cart. TypeScript, 123 tests and Chromium reload and isolation checks passed.
