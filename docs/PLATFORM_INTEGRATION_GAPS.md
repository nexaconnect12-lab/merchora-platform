# Integration gap review · Phases 1–17

Read with the [acceptance matrix](PLATFORM_ACCEPTANCE.md). The critical product decision is which surfaces enter the next signed candidate. The existing roadmap permits independent Seller Studio and export delivery. Keep the other surfaces excluded unless the owner selects them. No release scope has been approved by this review.

## Candidate boundaries

| Phases | Current connection | Missing production behavior | Evidence required to include it |
| --- | --- | --- | --- |
| 1, 9 | [Seller foundation](PHASE_1_ACCEPTANCE.md) covers private setup. [Admin operations](deployment/admin-s6-operations.md) use separate authority. | Shared enrollment, operator ownership, revocation and recovery approvals | Identity owner tests removal during active sessions and names incident responders. Keep managed scopes disabled pending the five Admin decisions. |
| 2–5 | Seller web drafts feed private photo approval, sourcing and [manual export](PHASE_5_ACCEPTANCE.md). | Native parity, real camera evidence and external marketplace compatibility | Seller QA imports originals, interrupts sync, reopens approvals and validates the downloaded package against each claimed format. Exclude direct marketplace delivery and provider claims. |
| 6–7, 9 | [Debug checkout](modules/customer-seller-integration.md) uses temporary ownership. The default [HTTPS profile](modules/production-services.md) exposes account access. [Stage 1](modules/customer-catalog.md) adds opt-in authenticated shopping and persisted scoped order ownership for isolated fixtures. | Release-profile shopping, deployed identity lifecycle, cross-tenant verification and immediate revocation behavior | Mobile and API owners prove two buyers cannot cross-read, revoked tokens fail under the agreed policy and an order survives sign-out, restart and provider rotation. |
| 8–9 | [Commercial events](modules/production-services.md) persist private simulations. | Authorized payment, settlement and subscription providers, financial reconciliation and recovery | Commerce owner verifies duplicate callbacks, timeout recovery, reversals and balanced totals in approved sandboxes before any live activation. |
| 10, 14–17 | [Standalone vault](PHASE_10_ACCEPTANCE.md) feeds turntable frames, mesh and AR. Accessory try-on uses local project previews. | Seller account linking, cross-device transfer, hardware and accuracy claims | Keep local-only unless separately scoped. Test explicit transfer consent, conflict handling, vault loss and device limits before offering sync. Exclude automatic physical fit. |
| 11–12 | [Order books](PHASE_11_ACCEPTANCE.md) and [split checkout](PHASE_12_ACCEPTANCE.md) coordinate in one process. | Durable multi-seller holds, expiry, retry and partial refund recovery across instances | Inventory owner races two processes for the last unit, kills one between children and verifies a single outcome after replay. Cancel one child and reconcile the sibling independently. |
| 13 | [Seller metrics](PHASE_13_ACCEPTANCE.md) read simulator histories. | Projection from durable transactions, corrections, access revocation and currency reconciliation | Data owner rebuilds twice and matches the ledger by seller, day and currency including late refunds. No cross-store exposure. |

## Review order

1. Release owner selects included clients and features at P9-C1. For a Seller-only candidate document which marketplace and buyer claims are absent. The existing commercial assessment remains HOLD regardless of this narrower proposal.
2. For connected commerce, resolve authenticated catalog and ownership first, then inventory transaction boundaries, then provider reconciliation and finally reporting. Use one generated order ID across the full chain and reconcile every retry. The current joint demo and commerce simulator do not share a production ledger.
3. Recheck affected user journeys on the candidate before freezing it. Retain sensitive evidence outside Git. Apply the [existing release checkpoints](PHASE_9_CLOSEOUT.md) to any approved scope. Independent security, hardware and operator decisions cannot be inferred from this matrix.
