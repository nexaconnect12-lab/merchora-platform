# Isolated split payments

Development and staging fixtures only. No real payments, transfers, paid AI, managed scopes or publication. Phase 9 launch remains on HOLD.

## Stage 5 · Check seller payment allocations and reconcile simulated THB balances

The deterministic provider works in THB minor units and validates unique allocations against a confirmed total. A delivered seller order can settle once at its original capture less cumulative refunds and the existing 2% simulation fee, rounded half up. Refunds cannot exceed the remaining balance or follow settlement. 71 checks passed and two opt-in checks skipped.
