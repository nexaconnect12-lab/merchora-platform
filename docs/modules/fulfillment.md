# Private fulfillment and returns

Generated stores and local simulated shipping and payments only. Paid AI, managed scopes, publication and live transfers remain disabled.

## Stage 7 · Persist shipment milestones and reconcile delivered returns

An authenticated buyer can POST a confirmed child and revision to /api/customer/split/{id}/return after delivery, before settlement. One full child return is supported. Seller approval and receipt are separate steps. Open returns block settlement. Received returns require refund of exactly the remaining capture. Returned stock stays outside verified inventory pending a physical recount. 74 checks passed with two opt-in skips.

## Stage 7 · Connect Flutter tracking and return requests to Seller review and refunds

The Flutter timeline exposes seller shipment references and dated milestones. A confirmed buyer request opens one return on an eligible seller order. Seller web supports in-transit updates, approval, decline and receipt. The payment dashboard blocks intervening adjustments and displays the exact remaining return refund. 15 Flutter tests and 128 Seller tests passed with analysis and type checks.
