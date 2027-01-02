# Phase 6 · Slice 8 — Private storefront and order rehearsal

**Closed on 2026-12-26 for private Seller web rehearsals.** The owner approved closing this boundary if regression, browser and live PostgreSQL checks passed. All three passed. No further owner decision is pending for this private scope.

## Try it

In Studio, open **Browse private catalog → Preview storefront**. To display an item, use the Store listing in the product workspace. It needs an active catalog snapshot with current approved photo, current store prices, applicable stock and sourcing checks and private approval. Existing drafts are unchanged. Approval never publishes.

Browse as an authorized editor, choose a variant and add it to the cart. Select a demo address and explicitly confirm a test request. An editor with product approval rights can respond in the seller inbox. For ready stock, confirm the reservation. For pre-orders and personal shopping, verify sourcing and quote a final price. The requester must accept the quote. Use **Refresh updates** to review outcomes before retrying. The same authorized test owner can rehearse both roles.

## Delivery

| Slice | Revision | Scope |
| --- | --- | --- |
| 1 | e6d5d1e | Authenticated, scoped listing preview and private photo retrieval |
| 2 | d219507 | Search, category and fulfilment filters, catalog order and private links |
| 3 | 167e7aa | Details, variant pricing, favorites and store following |
| 4 | f1607fe | Single-store cart, quantity limits and exact subtotals |
| 5 | 647b98d | Synthetic checkout, revision checks, replay and persistent receipts |
| 6 | 71760d4 | Serialized test reservations, cancellation, sourcing quotes and acceptance |
| 7 | 009211b | Activity history, simulated payment, packing, shipment, delivery and refund |

## Acceptance evidence

- Production Seller web and Release .NET builds passed. EF reports no pending model changes. The isolated development upgrade added only PreviewOrders. Fingerprints matched across the existing 17 drafts and photos. No rehearsal orders were created there.
- Standard .NET regression passed 688 tests with 513 opt-in skips. Seller TypeScript and 124 tests passed. Chromium checks covered cutout, photo Gallery, availability, export images, export packages and storefront. The storefront test used a 360-pixel viewport and checked variant selection, totals, tab reload and session separation.
- Separate live acceptance passed in 2 minutes 42 seconds with generated Keycloak identities, PostgreSQL, private object storage, YARP, API and production Next. Two independent requests for two units competed against three available. Exactly one acceptance succeeded, the other conflicted, one unit remained and cancellation restored three. Another store's identity could not read the queue. A 390-pixel Chromium session opened an approved product, retrieved its image, placed a test request, confirmed, cancelled and verified the restored quantity and demo address after reload. Owned temporary storage was removed.

To reproduce, use the local live test prerequisites and a current production Seller web build. Run the following from the repository root in PowerShell with the Android and Phase 4 test switches unset.

```powershell
$env:WEB_TEST_PHASE6 = '1'
try { ./scripts/test-studio-originals.ps1 }
finally { Remove-Item Env:WEB_TEST_PHASE6 }
```

## Limits

The cart and preferences are tab and session scoped. Each request supports ten variants in one currency and fulfilment mode. The rehearsal ledger caps history at 100 requests per store, including cancelled requests. Only test balances are reserved. Delivered quantities stay consumed in the rehearsal. Physical counts are unchanged. Payment and refund events are synthetic. Notifications are in-app history visible on refresh.

Public websites, public sharing, guest access, public discovery, real customer identities and addresses, commercial inventory commitments, live payment or refund, real delivery and external notifications remain separate. No dedicated mobile client or device acceptance is claimed. Publication, paid AI and managed scopes remain disabled. Phase 7 has not started.
