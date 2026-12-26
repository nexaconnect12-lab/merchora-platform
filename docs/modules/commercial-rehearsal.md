
## Phase 8 · Slice 1 — Private marketplace staging

Use a separate in-memory commercial sandbox per authorized store. Shopee, Lazada and TikTok staging accepts current approved listing snapshots, validates bindings and prices and records exact operation receipts. No external client, public route or publication. Next is mock payment processing.

## Phase 8 · Slice 2 — Mock payment provider

The in-process provider checks the accepted order, final quote, currency precision and payment revision. Declines, retries, authorizations, voids, captures and full refunds have scoped operation receipts. No card data, provider credentials or money movement. Next is settlement reconciliation.

## Phase 8 · Slice 3 — Seller settlement simulation

Only delivered orders with a matching captured amount can enter a statement once. The sandbox rounds configurable basis-point fees per order, separates currencies and rejects stale refunds after reconciliation. Statements are read-only projections. No payouts or bank integration. Next is inventory synchronization.

## Phase 8 · Slice 4 — Channel inventory synchronization

The fixture supplies a monotonic source version and current net ready stock from Seller. All staged channels update together by unique size and color. Delayed counts, ambiguous variants and unverified quantities fail closed. Restaged listings require fresh synchronization. Next is subscription billing.

## Phase 8 · Slice 5 — Tenant subscription billing simulation

The fixture supplies plan prices, store limits, credits and feature flags. UTC calendar invoices, declines, retries, cancellation at period end and explicit new term purchases run in memory per tenant. No automatic charge or production entitlement changes. Next is AI credit accounting.

## Phase 8 · Slice 6 — Mock AI credit ledger

Tenant invoice allowances support atomic holds, one completion per request, release on mock failure and term-bound usage history. Only deterministic zero-cost mock usage is accepted. The entitlement adapter is isolated from runtime registration. Next is integrated acceptance.
