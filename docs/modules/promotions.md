# Production Integration · Stage 17

## Private multi-store pricing

An approver opens a verified SKU in Seller web and selects **Multi-store promotions**. A campaign requires an approved, current ready-stock THB store listing. Choose 1–90 percent for 1–720 hours, starting immediately. A blank code applies automatically. A code of 3–20 uppercase letters or digits makes a visible coupon that customers can apply or remove. Confirm explicitly to start, replace or end a campaign.

Use **Shop multiple stores** in Flutter. Refresh availability before reviewing the cart. Check each seller subtotal, applied coupon and combined price. An expired or replaced discounted selection must be reviewed again. Shipping, payment and settlement remain simulated. Single-store catalogs and exports retain regular prices.

## How prices are protected

One campaign per SKU, no stacking. Activity depends on server time and the approved listing revision. A new listing revision requires a new campaign. The discount applies per unit before multiplication. Round to the nearest satang, with midpoint ties away from zero. Ignore offers that would produce zero price or no savings.

The server binds the regular price and campaign to the buyer, seller and item in the offer ID, recomputes the price under the checkout lock, and persists discounted amounts for payment and replay. Held orders retain their reviewed price even after a campaign ends. Replaying an existing checkout requires its original selections. A campaign adds a stock history entry without changing quantity.

## Verification and limits

Run the Seller tests from apps/seller-web with `node tests/replenish.mjs` and `npm test`. Run `./scripts/test-customer-shopping.ps1` at the repository root for isolated PostgreSQL, payment recovery and Flutter checks. Rebuild both apps together with `./scripts/start-manual.ps1 -Rebuild` after stopping any previous manual session. Older inventory writers cannot preserve campaign metadata.

Visible coupons are reusable within an active campaign. Private invitation codes, redemption limits, campaign budgets and cross-seller discounts are outside this stage. No live purchasing, publication, paid AI or managed activation.
