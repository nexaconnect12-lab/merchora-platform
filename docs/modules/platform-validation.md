# Production Integration · Stage 10

Run `./scripts/test-integrated-platform.ps1 -Device emulator-5560` from a private Windows development checkout. Supply the serial of a fresh, booted, dedicated Android emulator without Customer installed. Use the cached dependencies and Docker prerequisites of [platform acceptance](../PLATFORM_ACCEPTANCE.md) and [joint fulfillment](fulfillment.md). Reserve ports 15884 and 15885. The script stops on failure and prints the base revision, workspace change flag and elapsed time per group. Keep logs private. A dirty run requires review of the changes before attributing it to a commit.

| Group | Evidence | Limit |
| --- | --- | --- |
| Recovery | Local encrypted generation rotation, replica and monitoring behavior, workload thresholds | No external copy, real custodian or timed infrastructure restore |
| Regression | Phases 1–17 inventory, release safeguards, both Flutter clients, .NET, migration drift, Seller web, standalone Studio and simulator | Inventory checks coverage records. Skipped tests remain unverified. |
| PostgreSQL | Signed fixture buyers, isolated store grants, transaction failure, replay, activity, payment and return tests, Flutter contract exchange | In-process HTTP with owned database resources. No deployed identity or provider traffic. |
| AndroidSeller | Flutter process restarts and Seller browser review across checkout, cancellation, payment, shipment, returns, inbox and reporting | Stage 10 used SQLite. The current [Stage 11 runner](unified-commerce.md) uses owned PostgreSQL and generated signed sessions. |

## Measurement contract

Two concurrent signed buyers each place four two-store orders and cancel the second child. Each cycle reads the receipt, inbox, order history and catalog before and after cancellation. The test requires 64 successful reads and 16 successful writes. A failed request aborts the run without a passing report. Request times include JSON decoding. Throughput includes two initial catalog lookups in elapsed time only. Percentiles use nearest rank. The private smoke test applies the 500 ms p95 budget to this short sample.

A separate timer covers opening a fresh host and replaying the first checkout with its original ID. The surviving order must remain requested and its sibling cancelled. Starting with 12 units per store, exactly four and twelve must be available after recovery. Reopen latency excludes shutdown and database recovery. Rerun the PostgreSQL group alone with `./scripts/test-customer-shopping.ps1`. Metrics contain aggregate timings and counts only.

The [release gates](../PHASE_9_CLOSEOUT.md) remain independent. Private acceptance never enables paid AI, managed scopes, provider dispatch, publication or launch.

## Stage 10 · Measure split checkout and verify stock after host recovery

Seven isolated PostgreSQL tests and 17 Flutter Customer checks passed. The two-buyer smoke run recorded 64 reads, 16 writes and zero errors at 60.55 requests/s. Latencies were 9.95 ms median, 133.35 ms p95 and 234.98 ms maximum. Host reopen and checkout replay took 448.12 ms. Both stock counts reconciled. Sustained capacity and disaster recovery remain unqualified. Phase 9 launch stays on HOLD.

## Stage 10 · Consolidate private platform acceptance and review release gaps

The four groups passed on the Stage 10 working tree based on 7db3353. Seven staging checks, six inventory tests, 34 release tests, Flutter Seller 49 (one skipped), Flutter Customer 16, .NET 752 (522 skipped), Seller web 130, Studio 13 and the simulator passed with no migration drift. The separate PostgreSQL and Flutter contract group passed. Android and Seller browser verified partial cancellation, payment, shipment, return, restart and 7/30-day dashboards. The disposable emulator was removed. See the [gap review](../PLATFORM_INTEGRATION_GAPS.md) for remaining qualification. Private acceptance is complete. Phase 9 remains on HOLD with eleven open items and owner approval pending.
