# order-management

Planned delivery: Phase 6. See the authoritative [roadmap](../DEVELOPMENT_ROADMAP.md).

Private order rehearsals use authenticated Seller sessions and fixed synthetic addresses. No public ordering or live payment.

Requirements and next work: Ready stock requires reservation. Pre-orders require seller availability/final-price confirmation before acceptance. Add cancellation, fulfillment/tracking/refund states and notifications. Mock payment only until commercial architecture approval.

Owner [agreement](../PROJECT_AGREEMENT.md) governs scope. Validate authorization, tenant/store isolation and affected documentation whenever this module changes.

## Phase 6 · Slice 5 — Persistent private order requests

Confirm a single-store cart with a demo address. The server reloads scoped offers under locks, checks exact revision, currency and price, and stores a private receipt with a creator-bound replay key. Retry an unchanged uncertain request in the same tab. The development fixture caps history at 100 orders per store. Editors see their own orders and product approvers with editing access see the store queue. Ten scoped API tests, 124 Seller tests, Chromium and TypeScript passed.

## Phase 6 · Slice 6 — Seller confirmation and test reservations

Only current product approvers with editing rights may reserve, decline or quote. Store and draft locks serialize ready-stock acceptance. Active reservations reduce remaining preview quantities without changing physical counts. Requesters can cancel before packing. Pre-orders and personal shopping require explicit sourcing verification, a positive final quote and requester acceptance. Every acceptance checks current offers. Thirteen API and 124 Seller tests plus TypeScript passed.

## Phase 6 · Slice 7 — Fulfilment and private activity inbox

The store rehearsal inbox shows status changes on refresh, with an ordered activity history and simulated payment, packing, tracking and delivery. Only fixed TEST- tracking references are accepted. A simulated refund before shipment releases the hold. Shipped and delivered quantities remain consumed in this rehearsal store. No provider traffic, notifications outside the app, live payments or shipments. Fifteen scoped API tests, TypeScript, 124 Seller tests and browser checks passed.
