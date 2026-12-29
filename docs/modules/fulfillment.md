# Private fulfillment and returns

Generated stores and local simulated shipping and payments only. Paid AI, managed scopes, publication and live transfers remain disabled.

## Stage 7 · Persist shipment milestones and reconcile delivered returns

An authenticated buyer can POST a confirmed child and revision to /api/customer/split/{id}/return after delivery, before settlement. One full child return is supported. Seller approval and receipt are separate steps. Open returns block settlement. Received returns require refund of exactly the remaining capture. Returned stock stays outside verified inventory pending a physical recount. 74 checks passed with two opt-in skips.
