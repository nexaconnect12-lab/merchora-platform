
## Phase 8 · Slice 1 — Private marketplace staging

Use a separate in-memory commercial sandbox per authorized store. Shopee, Lazada and TikTok staging accepts current approved listing snapshots, validates bindings and prices and records exact operation receipts. No external client, public route or publication. Next is mock payment processing.

## Phase 8 · Slice 2 — Mock payment provider

The in-process provider checks the accepted order, final quote, currency precision and payment revision. Declines, retries, authorizations, voids, captures and full refunds have scoped operation receipts. No card data, provider credentials or money movement. Next is settlement reconciliation.
