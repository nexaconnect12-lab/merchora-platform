# Production Integration · Stage 1

Isolated private Customer and Seller data only. No public storefront, live payment, paid AI, managed scopes or publication. Phase 9 remains on HOLD.

## Slice 1 · Durable scoped buyer identity

Use the existing persisted PreviewOrders creator with a deterministic UUIDv8 from versioned tenant, store, issuer and exact subject. This is a pseudonym, not a secret. Legacy random creators are never claimed. The sponsor must still have current editing authority. 21 focused tests passed including fresh database contexts, conflicting replay, seller action denial and revocation.

## Slice 2 · Authenticated private catalog

CustomerShopping is off by default. Development or Staging only, Mode Isolated, one configured Tenant, Store, SellerIssuer, SellerSubject and explicit Subjects list. GET /api/customer/catalog uses the dedicated Customer scheme, first Seller page and THB only. Scoped offer handles, public-facing fields and authorized thumbnails only. 22 focused checks passed.
