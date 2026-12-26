# marketplace-publishing

Planned delivery: Phase 5 exports; Phase 8 approved APIs. See the authoritative [roadmap](../DEVELOPMENT_ROADMAP.md).

Current scope is private Seller web. No submission, account connections or marketplace API access.

Roadmap requirements. Define channel adapters, category/brand/attribute mapping, title/description/image transformation and validation. Manual export precedes approved TikTok Shop/Shopee/Lazada APIs; track statuses/errors/retries. Export never implies publication.

Owner [agreement](../PROJECT_AGREEMENT.md) governs scope. Validate authorization, tenant/store isolation and affected documentation whenever this module changes.

## Phase 5 · Slice 1 — Private manual packages

Select one to five products in the private catalog, check readiness and explicitly download a ZIP. The current editor session must still have access to every selected product and immutable approved photo. Only current approved listings qualify. Each package contains JSON and re-encoded images. Review the contents before sharing outside Merchora. Seller TypeScript and 117 tests passed.

## Phase 5 · Slice 2 — Destination mappings

Review category and brand codes, the destination model attribute, shipping service and packed weight for each download. These package-only inputs never modify confirmed facts. Ready stock uses the verified count and other modes carry no stock commitment. TypeScript and 118 tests passed.

## Phase 5 · Slice 3 — TikTok Shop manual worksheet

Choose TikTok Shop after approving the corresponding listing. The additional JSON worksheet groups seller SKUs, options, prices and verified quantities under each product. Check regional codes in Seller Center. Worksheets are Merchora transfer aids with no direct import compatibility guarantee. TypeScript and 119 Seller tests passed.

## Phase 5 · Slice 4 — Shopee manual worksheet

Shopee models reference consistent size and color option indexes. A partially filled tier blocks export. Shipping weight is converted from grams to kilograms. TypeScript and 120 Seller tests passed.

## Phase 5 · Slice 5 — Lazada manual worksheet

Lazada groups delivery details, package weight, color, size, selling price and quantity under each seller SKU. Pre-orders carry a null quantity. TypeScript and 121 Seller tests passed.

## Phase 5 · Slice 6 — Channel image formatting

The approved image is re-encoded locally. Store packages use native dimensions in PNG. TikTok Shop, Shopee and Lazada use 1200, 1000 and 1600 pixel square JPEG working presets respectively. Full-frame fit uses white padding. Metadata records source and output sizes and enlargement. Corrupt or oversized images stop the package. TypeScript, 121 tests and Chromium pixel checks passed.

## Phase 5 · Slice 7 — Listing validation and download history

Readiness checks reject invalid stock, prices, duplicate SKUs, missing fields and incomplete Shopee tiers. The ZIP reports checks and image enlargement. Retry by reviewing again. Identical bytes yield a stable reference. The current tab retains up to 20 deduplicated request references scoped by store and session, without product data. This is request history only, with no claim of filesystem delivery or publication. TypeScript, 122 Seller tests and image checks passed.

## Phase 5 · Slice 8 — Acceptance

[Private manual export passed](../PHASE_5_ACCEPTANCE.md). Official marketplace templates and provider connections remain separate.
