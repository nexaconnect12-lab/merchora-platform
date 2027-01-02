# Commercial integration rehearsals

Run `dotnet test tests/Merchora.Tests --filter FullyQualifiedName~Commercial` from the repository root. The integrated example is in `tests/Merchora.Tests/Commercial/SellerRehearsalTests.cs`.

## Trust and lifecycle

The host owns one BillingSandbox per tenant and one CommercialSandbox per store for the run. These application objects take trusted inputs. Scope IDs alone do not authenticate callers. Never bind their methods directly to HTTP. SellerRehearsal loads current Seller workspace grants, private approvals and inventory through existing services. The fixture passes accepted and delivered receipts from the same authorized order desk to payment and statement operations. The Seller order transition and mock capture are separate steps with no cross-system transaction.

The fixture assigns increasing inventory versions and serializes source reads. It must discard the sandbox on access loss. A prior snapshot is historical evidence only. Recheck current authority and listing state before reuse. The channel drafts are local projections with no vendor-specific protocol compatibility claim.

## Limits

The journal, billing state and credit reservations are process-local. Restart discards them. There is no scheduled billing, network dispatch, signed webhook handling, fund custody, payout, external AI or new user-facing commercial UI. Production would need approved provider contracts, durable idempotency, atomic authorization, failure recovery, audit controls, accounting rules and separately reviewed pricing. No phase exit authorizes these changes.

## Phase 8 · Slice 1 — Private marketplace staging

Use a separate in-memory commercial sandbox per authorized store. Shopee, Lazada and TikTok staging accepts current approved listing snapshots, validates bindings and prices and records exact operation receipts. No external client, public route or publication. Next is mock payment processing.

## Phase 8 · Slice 2 — Mock payment provider

The in-process provider checks the accepted order, final quote, currency precision and payment revision. Declines, retries, authorizations, voids, captures and full refunds have scoped operation receipts. No card data, provider credentials or money movement. Next is settlement reconciliation.

## Phase 8 · Slice 3 — Seller settlement simulation

Only delivered orders with a matching captured amount can enter a statement once. The sandbox rounds configurable basis-point fees per order, separates currencies and rejects stale refunds after reconciliation. Statements are read-only projections. No payouts or bank integration. Next is inventory synchronization.

## Phase 8 · Slice 4 — Channel inventory synchronization

The fixture supplies a monotonic source version and current net ready stock from Seller. All staged channels update together by unique size and color. Delayed counts, ambiguous variants and unverified quantities fail closed. Restaged listings require fresh synchronization. Next is subscription billing.

## Phase 8 · Slice 5 — Tenant subscription billing simulation

The fixture supplies plan prices, store limits, credits and feature flags. UTC calendar invoices, declines, retries, cancellation at period end and explicit new term purchases run in memory per tenant. No automatic charge or production entitlement changes. Next is AI credit accounting.

## Phase 8 · Slice 6 — Mock AI credit ledger

Tenant invoice allowances support atomic holds, one completion per request, release on mock failure and term-bound usage history. Only deterministic zero-cost mock usage is accepted. The entitlement adapter is isolated from runtime registration. Next is integrated acceptance.

## Phase 8 · Slice 7 — Integrated commercial acceptance

The owner-approved isolated Phase 8 boundary passed all six areas in a joint Seller rehearsal. [Acceptance record](../PHASE_8_ACCEPTANCE.md) covers nine focused tests, 698 passing .NET tests with 513 skipped, no migration drift, web type checks and 124 passing web tests. Phase 9 has not started. Next is release-readiness review. Live commercial activation, paid AI and publication remain disabled.
