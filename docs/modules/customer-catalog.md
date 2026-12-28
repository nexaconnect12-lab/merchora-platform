# Production Integration · Stage 1

Isolated private Customer and Seller data only. No public storefront, live payment, paid AI, managed scopes or publication. Phase 9 remains on HOLD.

## Slice 1 · Durable scoped buyer identity

Use the existing persisted PreviewOrders creator with a deterministic UUIDv8 from versioned tenant, store, issuer and exact subject. This is a pseudonym, not a secret. Legacy random creators are never claimed. The sponsor must still have current editing authority. 21 focused tests passed including fresh database contexts, conflicting replay, seller action denial and revocation.

## Slice 2 · Authenticated private catalog

CustomerShopping is off by default. Development or Staging only, Mode Isolated, one configured Tenant, Store, SellerIssuer, SellerSubject and explicit Subjects list. GET /api/customer/catalog uses the dedicated Customer scheme, first Seller page and THB only. Scoped offer handles, public-facing fields and authorized thumbnails only. 22 focused checks passed.

## Slice 3 · Persistent signed order workflow

GET and POST /api/customer/orders and POST /api/customer/transition use the same scoped principal. Explicitly confirmed orders bind the buyer, original offer, amount and quantities. Exact retries survive a full API restart. Only revision-matched accept and cancel are available to buyers. History includes a read-only event timeline. 23 focused tests passed with disposable SQLite and signed tokens.

## Slice 4 · Private Flutter HTTPS shopping

Debug only with CUSTOMER_ISOLATED_SHOPPING=true, CUSTOMER_ISSUER and CUSTOMER_API_ORIGIN. Leave both legacy fixture flags off. Default HTTPS stays account-only. Separate session binding, explicit confirmed requests, order refresh and read-only timeline. Flutter analysis and 13 Customer tests passed using controlled transport.

## Slice 5 · PostgreSQL restart and replay acceptance

The opt-in CustomerShoppingTests fixture provisions an owned migrated PostgreSQL schema and exercises the signed API using generated Customer tokens and a test Seller identity. Four concurrent exact retries, host restart, Seller readback and revocation passed. No shared migration or real user data.

## Slice 6 · Cross-client API contract acceptance

Run ./scripts/test-customer-shopping.ps1 with the local test-live prerequisites, restored live artifacts and Flutter packages. The PostgreSQL test emits temporary synthetic account, catalog, order and cancellation JSON without tokens. Flutter consumed the exact responses and matched both commands. One live database test and 14 Flutter tests passed. Transport is replayed, not a device or deployed TLS run.

## Operator notes

Use a dedicated generated Customer issuer with the existing [HTTPS Customer identity requirements](production-services.md). Configure the server only in isolated Development or Staging. The following names are environment variables. Keep actual identifiers outside Git.

| Variable | Isolated value |
| --- | --- |
| CustomerIdentity__Issuer | Canonical HTTPS realm separate from Seller |
| CustomerShopping__Mode | Isolated |
| CustomerShopping__Tenant and CustomerShopping__Store | Generated tenant and store UUIDs |
| CustomerShopping__SellerIssuer and CustomerShopping__SellerSubject | Exact generated Seller editor identity for that store |
| CustomerShopping__Subjects__0 through __99 | Explicit generated Customer subjects, one per index starting at zero |

Restart the API to apply membership list changes. Remove the shopping configuration and restart to disable the routes. The configured Seller is a server-side sponsor. Customer commands never receive Seller credentials or approval rights. Current Seller product editing permission is required even to retrieve history. Customer bearer lifetime and provider logout limitations still apply. Keep issuer and subject stable across restarts and never recycle identities. The database stores the opaque creator directly on each order. There is no email lookup, guest claiming or profile merge.

Use only the first private Seller page (up to 12 candidates), THB, the existing 100-order rehearsal limit and Demo home or Demo office. The debug Flutter profile lists approved offers and refreshes history on sign-in. Checkout retries must retain the original operation ID and unchanged request. After client restart, check Orders before starting another checkout. Unsubmitted carts and inbox read markers do not persist. A conflict requires refreshing history or current offers. Accept and cancel require the latest revision. Issuer replacement needs an independently reviewed identity migration.

Run the shopping script with `-Sqlite` for the local file-backed variant. Run without switches for the disposable PostgreSQL contract. Run live tests sequentially because they share build artifacts. Both modes delete the generated exchange file. The joint emulator test uses the separate HTTP fixture and does not qualify the HTTPS deployment.

## Slice 7 · Isolated Stage 1 acceptance

27 focused API tests passed including signed quote acceptance, injected owner rejection and conflicting retries. Flutter UI review, abandonment, submission, cancellation and logout passed with SQLite and PostgreSQL response replay. The separate generated Keycloak Android debug bridge and Seller browser passed in 6m52s with cleanup. Consolidated regression at ef91af0 passed with 732 platform tests and 515 skipped, before four additional focused cases. Six integration inventory tests passed. Real HTTPS device qualification, production consent, commercial activation and release remain pending.
