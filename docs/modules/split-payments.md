# Isolated split payments

Development and staging fixtures only. No real payments, transfers, paid AI, managed scopes or publication. Phase 9 launch remains on HOLD.

## Stage 5 · Check seller payment allocations and reconcile simulated THB balances

The deterministic provider works in THB minor units and validates unique allocations against a confirmed total. A delivered seller order can settle once at its original capture less cumulative refunds and the existing 2% simulation fee, rounded half up. Refunds cannot exceed the remaining balance or follow settlement. 71 checks passed and two opt-in checks skipped.

## Stage 5 · Capture accepted split orders in one inventory transaction

POST /api/customer/split/{id}/charge accepts operation, confirmed, total and parts with child, revision and cents. Include all active children and omit cancelled, expired or declined orders. The authenticated owner must retry the exact charge, including part order. Recover via GET /api/customer/split/{id}. Two focused checks passed including unequal allocations, another buyer, stale state, swapped amounts, duplicate capture and legacy command denial.

## Stage 5 · Apply seller-scoped refunds and reconcile delivery settlements

GET and POST /api/commerce/simulation/{tenant}/stores/{store}/split-payments require a configured store and current seller approval rights. Commands require operation, child, revision, action (refund or settle), cents and confirmed. Retry unchanged per child. Partial refunds keep the reservation. A full refund before shipment releases it. Financial adjustments after delivery never restock goods. Two focused tests passed, including fee mismatches and cross-seller denial.
