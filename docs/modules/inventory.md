# Inventory and sourcing availability

## Phase 4 · Slice 4

On a saved Studio draft, open **Manage sourcing**, link a shop and select **Configure availability**. Choose a fulfilment mode, purchase status and availability result. Check the applicable seller confirmations and choose **Save availability**. Reset discards local changes. The saved summary is separate from the form. A conflict requires reloading the current saved configuration before retrying.

| Mode | What the seller checks | Result |
| --- | --- | --- |
| Ready stock | Purchase and physical availability | Only a current available check plus an explicit purchase confirmation qualifies for inventory review. |
| Pre-order | Availability at the linked shop | Source information only. Confirm availability and final price before any future order acceptance. |
| Personal shopper | Shop availability for a buyer request | Source information only. Confirm item and price with the buyer separately. |

The purchase states are not purchased, ordered, purchased and returned. Ordered does not mean received. Purchased requires a separate confirmation. Available and unavailable require a fresh seller check. Changing the mode or purchase state clears the availability selection and confirmations. Saving unverified clears the effective result while retaining the last seller check time. Prices, receipts, photos and identification readiness cannot confirm availability.

## Persistence and freshness

Apply migration `20261225151723_SourcingAvailability` after private source documents. The private Studio draft endpoint `GET /sourcing/availability` returns the current shop and its configuration. `POST /sourcing/availability` checks current product editing rights under the sourcing locks, then checks draft, link, shop and configuration revisions. Each draft and source shop pair has independent settings. Revisiting an earlier shop requires fresh review because the link revision changed.

The initial freshness window is 24 hours from server time, exclusive of the expiry instant. A future timestamp, missing check, expired result or changed draft, link or shop makes availability unverified. The previous purchase status remains historical on a changed context. The API computes eligibility on read. No client-provided verification timestamp, stock flag or quantity is accepted. Reopen the page to see other editors' changes.

## Remaining work

Slice 6 adds verified inventory quantities. Reservations, release on cancellation, overselling prevention and Phase 6 order acceptance remain separate [roadmap](../DEVELOPMENT_ROADMAP.md) work. No configuration creates sellable inventory or publishes a listing.

Owner [agreement](../PROJECT_AGREEMENT.md) governs scope. Validate authorization, tenant/store isolation and affected documentation whenever this module changes.

## Phase 4 · Slice 6 — Physical counts by variant

Save an absolute count only after inspecting that variant. Positive counts require current ready-stock verification. Rechecking availability, changing the variant, expiry, or a changed source removes the effective balance until recount. Previous counts stay visible. Reservations and order acceptance remain separate. Scoped API, TypeScript and 115 Seller tests passed. Pricing is next.
