# Private product sourcing

## Phase 4 · Slice 1

From a saved Product Studio draft, save pending editor changes and open **Manage sourcing**. Choose **Add shop**, enter the name, optional branch, country and currency, then choose **Create shop**. This adds a reusable record to this store only. Select a shop, enter an optional supplier reference and sourcing notes, and choose **Save sourcing** to associate it with the draft. Reload to verify a save if the connection fails.

**Update shared shop** changes shop details everywhere that shop is used in the same store. A draft can have one current shop. Switching shops requires another explicit sourcing save. Review the reference and notes when switching. They belong to the draft. Exact duplicate country, name and branch combinations are rejected. Countries and currencies use the initial store settings lists and can be chosen independently.

## Private contract

Apply migration `20261225064508_PrivateSourcing` before running the new API. It adds `SourceShops` and `DraftSources` with tenant and store in both foreign keys. The previous migration cannot represent sourcing records. Preserve these tables during application rollback.

Under the existing authenticated Studio draft API, `GET /sourcing` returns draft name and revision, the store directory and current link. `POST /sourcing/shops` creates or edits a shared shop with its exact expected revision. `POST /sourcing` checks the selected shop revision, draft revision and independent link revision. Zero expected revision means create. A conflict requires reloading current details before resubmission. Unknown properties are rejected.

Every request checks current product editing access. Private reads use no-store. Server actions bind requests to the session, path and origin. PostgreSQL writes lock the editor grants, store and draft in order. No sourcing record is included in the Gallery, photo workflow or readiness calculation. No change is made to facts, approvals or draft revision.

## Phase 4 · Slice 2 — Unit purchase costs

With a saved source selected, open **Manage purchase costs**. Enter the original retail price, discounted purchase price and actual unit cost. **No discount** copies retail into the discounted price. **Use discounted price** copies that amount into cost. Both actions only change the form. Choose **Save purchase costs** to persist the values.

Retail must be positive. The discounted price can range from zero to retail. Actual cost is a separate nonnegative amount. For example, THB 120 retail and THB 90 discounted yield THB 30 off (25.00%). An actual cost of THB 89.95 does not alter this discount. Only the percentage is rounded, to two places with midpoint ties rounded away from zero.

Currency defaults to the linked shop for new entries. JPY and VND accept whole amounts. Other supported store currencies allow up to two decimal places. Enter at most 12 digits before the decimal point without grouping or exponents. The browser uses integer hundredths for previews. The API validates invariant decimal strings and calculates authoritative values using decimal arithmetic. Changing the currency clears all three inputs. There is no automatic exchange or conversion.

Apply migration `20261225142810_PrivatePurchaseCosts` after private sourcing. The private Studio draft endpoint `GET /sourcing/purchase` returns the currently linked shop and its saved amounts. `POST /sourcing/purchase` checks current editor rights, draft, source link, shop and cost revisions in the sourcing transaction. A conflict requires a reload. A shop currency edit cannot relabel saved costs. Switching source shops selects a separate record, and linking the old shop again retrieves its earlier values. Costs stay out of source summaries, Studio facts, Gallery and customer listings.

## Remaining scope

Exchange rates, receipt and authenticity evidence, verification, variants, inventory and publication are separate [roadmap](../DEVELOPMENT_ROADMAP.md) work. Recording costs never asserts availability or authenticity. Paid AI and publication remain disabled. See the [project agreement](../PROJECT_AGREEMENT.md).
