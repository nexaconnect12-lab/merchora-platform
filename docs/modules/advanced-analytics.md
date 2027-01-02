# Advanced analytics

Private simulator only. Generated data and simulated commerce. No publication, paid AI, external reporting or production registration.

## Phase 13 · Slice 1 — Seller dashboard and sales trends

Store and seller scoped 7 or 30 UTC days including today, zero-filled by currency. Gross uses actual mock payment totals including accepted quotes. Refunds count on refund date, so net can be negative. 22 focused tests passed.

## Phase 13 · Slice 2 — Product performance and inventory insights

Rank products by net mock sales, retaining zero-sale products. Allocate quotes by cumulative list-price share rounded to currency precision. Refunded units reflect the refund date. Current ready-stock variants exclude expired holds and flag shortages, zero availability and low stock at one or two units. Reports never mutate inventory. 24 focused tests passed.

## Phase 13 · Slice 3 — Interactive seller analytics

Open http://127.0.0.1:4180/analytics.html in the local commerce simulator. Sage provides a generated month. Harbor and Orchard reflect the current isolated checkout after Refresh. The store selector simulates roles without real authentication. Chromium verified both date ranges, mobile width, stock before and after shipment and store switching.

## Phase 13 · Slice 4 — Advanced analytics acceptance

Owner-approved isolated development closed after 24 focused tests, Chromium and 34 release checks passed. Platform regression passed 729 with 514 skipped. See docs/PHASE_13_ACCEPTANCE.md for the generated totals and private test boundary.
