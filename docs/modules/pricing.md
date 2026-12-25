# Private pricing

## Phase 4 · Slice 7 — Unit pricing and profit

Set per-unit shipping, handling, packaging, tax and promotional costs in the purchase currency. Fees are a seller-entered percentage of selling price. Margin divides total cost by one minus fee and target fractions. Markup multiplies cost by one plus markup before dividing by one minus fee. Round suggested prices up to the minor unit, fees and displayed percentages to nearest with ties away from zero. Overrides recalculate profit and can show a loss. Changed cost, source, draft or variant requires repricing. Four API and calculation tests, type checks and 115 Seller tests passed. Currency conversion is next.

## Phase 4 · Slice 8 — Store and channel prices

Keep independent private prices for the current store, Shopee, Lazada and TikTok Shop per variant. Enter destination units per source unit (up to eight decimals, exactly one for the same currency). Conversion and converted unit cost round to nearest, ties away from zero. Destination overrides recalculate estimated profit using the base fee rate. Repricing invalidates dependent quotes. No exchange feed, marketplace integration or publication. Five scoped tests, TypeScript and 115 Seller tests passed. Private catalog conversion is next.
