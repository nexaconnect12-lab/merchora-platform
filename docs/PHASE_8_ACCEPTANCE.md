# Phase 8 acceptance

Closed for isolated development under the owner's conditional approval. See the [rehearsal guide](modules/commercial-rehearsal.md) for the test command and integration limits.

| Area | Observed acceptance |
| --- | --- |
| Marketplace | Three channel projections, approval checks, replay and isolation |
| Payment | Decline, retry, capture, refund and mismatched order or amount denial |
| Settlement | Delivered and captured amounts, rounded fee, currency separation and duplicate denial |
| Inventory | Concurrent submissions, stale updates, zero stock and all-channel rollback on mapping failure |
| Subscription | Synthetic invoice, decline, store limits, cancellation and explicit renewal |
| Credits | Concurrent holds, failure release, renewal isolation and zero-cost provider restriction |

The combined SQLite Seller API fixture approved a private Shopee listing, synchronized three units, reserved two, synchronized one remaining unit, captured a mock payment and reconciled delivery. It used the deterministic recognition provider and denied further Seller staging and sync after revocation.

Nine focused tests passed. The default .NET run included those checks and passed 698 with 513 skipped. EF found no model drift. Seller web type checking and 124 tests passed. This gate did not run live provider, live PostgreSQL, mobile or release tests.

Phase 9 has not started. The recommended next step is a release-readiness gap review covering physical devices, security, deployment and outstanding commercial approvals. No live integration, deployment or launch is approved by this closeout.
