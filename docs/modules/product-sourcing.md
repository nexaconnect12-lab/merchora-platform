# Private product sourcing

## Phase 4 · Slice 1

From a saved Product Studio draft, save pending editor changes and open **Manage sourcing**. Choose **Add shop**, enter the name, optional branch, country and currency, then choose **Create shop**. This adds a reusable record to this store only. Select a shop, enter an optional supplier reference and sourcing notes, and choose **Save sourcing** to associate it with the draft. Reload to verify a save if the connection fails.

**Update shared shop** changes shop details everywhere that shop is used in the same store. A draft can have one current shop. Switching shops requires another explicit sourcing save. Review the reference and notes when switching. They belong to the draft. Exact duplicate country, name and branch combinations are rejected. Countries and currencies use the initial store settings lists and can be chosen independently.

## Private contract

Apply migration `20261225064508_PrivateSourcing` before running the new API. It adds `SourceShops` and `DraftSources` with tenant and store in both foreign keys. The previous migration cannot represent sourcing records. Preserve these tables during application rollback.

Under the existing authenticated Studio draft API, `GET /sourcing` returns draft name and revision, the store directory and current link. `POST /sourcing/shops` creates or edits a shared shop with its exact expected revision. `POST /sourcing` checks the selected shop revision, draft revision and independent link revision. Zero expected revision means create. A conflict requires reloading current details before resubmission. Unknown properties are rejected.

Every request checks current product editing access. Private reads use no-store. Server actions bind requests to the session, path and origin. PostgreSQL writes lock the editor grants, store and draft in order. No sourcing record is included in the Gallery, photo workflow or readiness calculation. No change is made to facts, approvals or draft revision.

## Remaining scope

Purchase costs, discounts, currency calculations, receipt and authenticity evidence, verification, variants, inventory and publication are separate [roadmap](../DEVELOPMENT_ROADMAP.md) work. Linking a shop never asserts availability or authenticity. Paid AI and publication remain disabled. See the [project agreement](../PROJECT_AGREEMENT.md).
