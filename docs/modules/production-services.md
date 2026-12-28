# Phase 9 service deployment notes

Status is **HOLD** for live activation. These are code paths for staging review. No production issuer, customer accounts, payment accounts, secrets, signed packages or shared migrations were created.

## Customer identity

- Keep the existing Seller authority separate. Configure the API with `CustomerIdentity__Issuer=https://identity.example.invalid/realms/customers` using the approved replacement host. Omit the key to leave the route off. Require HTTPS ingress, an approved host allowlist and a dedicated public AppAuth client with authorization code and PKCE. No password grant or embedded client secret.
- Register only the exact callbacks `dev.merchora.customer:/oauthredirect` and `dev.merchora.customer:/logout` for the current client. Review claimed HTTPS links before distribution. The mobile program uses the system browser and platform vault. It retains only the access token with a bounded lifetime. Local sign-out deletes the session and attempts provider logout. Bearer validation does not implement instant server revocation.
- Configure the access token with the exclusive audience `merchora-customer-api`, authorized party `merchora-customer-mobile`, type claim `Bearer`, RS256 and stable subject. The API validates discovery and the exact realm certificate endpoint under `/protocol/openid-connect/certs`. Readiness checks require reachable metadata and signing keys. Never use email as the account key.
- Build with both `--dart-define=CUSTOMER_ISSUER=https://identity.example.invalid/realms/customers` and `--dart-define=CUSTOMER_API_ORIGIN=https://api.example.invalid` after replacing the example origins. Omit fixture flags. The private account screen only calls GET `/api/customer/account`. The opt-in [Stage 1 shopping profile](customer-catalog.md) and the local debug Seller bridge remain separate from this default.
- Verify normal sign-in, cancellation, session restore, issuer rotation and logout in authorized staging. Automated Customer tests use generated signing keys and controlled discovery responses. The [isolated Docker staging test](private-staging.md) also exercises genuine Keycloak authentication for both Seller and Customer through HTTPS.

## Private commerce

Review migration `20261226231218_CommercialEvents` on an isolated clone before any rollout. The existing readiness check requires the application migration head even if the optional API is off. Keep schema ownership separate from application credentials. Allow only SELECT and INSERT on CommercialEvents for the runtime role and retain existing membership and scope locks. Back up the journal and original Seller data together. Dropping populated history is refused. Restore a verified compatible snapshot for recovery.

Enable only in a private environment with `Commerce__Mode=PrivateSimulation`. All routes are below `/api/commerce/simulation/{tenant}`. GET billing and GET stores/{store}/history require current owner access. Store operations also require editing and approval rights. POST bodies use an operation UUID, explicit confirmation and typed input.

```json
{"operation":"42149236-37f8-4ad6-ade0-71f1dff9d74e","confirmed":true,"input":0}
```

| POST suffix | Input |
| --- | --- |
| trial, cancel | Current billing revision |
| hold | Trial invoice UUID, one synthetic credit |
| release, consume | Original hold operation UUID |
| stores/{store}/stage | draft UUID, channel, binding |
| stores/{store}/sync | draft UUID, increasing version |
| stores/{store}/payment | order UUID, revision, paymentRevision, action enum number (0 authorize, 1 decline, 2 capture, 3 void, 4 refund) |
| stores/{store}/statement | order UUID, revision, paymentRevision |

Retry uncertain writes with the original body and operation. Reusing an ID with changed data is rejected. Missing authority, conflicting input and unavailable state return a generic 404. Reread authorized projections before initiating a different operation. The trial allowance and 200 basis point fee are synthetic. The journal stores private listing snapshots and financial simulations, never card details or identity tokens.

History is rebuilt sequentially using versioned transition inputs and original UTC times. Review replay compatibility before changing rules. Large histories need bounded projections, checkpoints and retention review before scale-up. Simulation commands and Seller order transitions are separate. No financial provider, paid AI, marketplace dispatch, production charging or global entitlement enforcement is enabled.

## Repeat validation

Run `pwsh -File scripts/test-release-readiness.ps1` with restored dependencies. For the additional disposable PostgreSQL and generated Seller Keycloak test, use `pwsh -File scripts/test-live.ps1 -Filter FullyQualifiedName~CommercialPersistenceTests` with the local live-suite prerequisites. Keep real releases and physical devices separate.

## Phase 9 · Services slice 1 — Dedicated Customer bearer authentication

Set CustomerIdentity__Issuer to a separate canonical HTTPS realm to enable GET /api/customer/account. It returns issuer and subject only. Requires RS256, an exclusive merchora-customer-api audience, merchora-customer-mobile authorized party and Bearer type. No shared identity settings changed. Next is Flutter sign-in.

## Phase 9 · Services slice 2 — Customer HTTPS mobile profile

Set Flutter CUSTOMER_ISSUER and CUSTOMER_API_ORIGIN together for the account-only application. Use the dedicated realm and bare API origin without a trailing slash. The native AppAuth flow and secure vault revalidate issuer and subject on restore. No test commerce, session sharing or public storefront. Persistent commercial storage follows.

## Phase 9 · Services slice 3 — Durable subscription and credit history

CommercialEvents persists tenant-scoped typed events with actor, operation and sequence constraints. Ownership is rechecked before replay. Billing and zero-cost credit decisions rebuild at their original UTC times. Populated downgrade is refused. No live collections. Next is store commerce.

## Phase 9 · Services slice 4 — Persistent store commerce

The journal reconstructs channel drafts, net inventory, mock payment state and settlement reports. Commands load private Seller data inside the transaction. Store access requires current edit and approval rights. Replay checks the original actor and exact operation. No payment provider or publishing adapter. Private service endpoints follow.

## Phase 9 · Services slice 5 — Authenticated private commerce API

Commerce__Mode=PrivateSimulation enables the scoped Seller API. Explicit confirmed operations use server-owned synthetic terms. All billing and store projections require current access. No live payments, publishing or AI dispatch. PostgreSQL acceptance follows.

## Phase 9 · Services slice 6 — PostgreSQL restart and concurrency acceptance

The opt-in CommercialPersistenceTests fixture migrated an owned schema, used generated Keycloak Seller tokens, rejected a stranger and verified ten of twelve concurrent credit holds. After API restart it read one invoice and ten holds, returned the exact original receipt and denied revoked replay. No production credentials or shared migrations. Final hardening and regression follow.

## Phase 9 · Services slice 7 — Customer identity discovery and readiness

Customer token validation and health checks share bounded HTTPS discovery with redirects disabled. The issuer and Keycloak certificate endpoint must match the configured realm. A wrong signing-key address makes readiness fail without contacting that address. Final regression follows.

## Phase 9 · Services slice 8 — Schema readiness and recovery validation

Readiness now fails on missing commercial columns. The isolated PostgreSQL downgrade test verified populated history cannot be dropped and receipts survive. Regression passed 705 .NET, 124 Seller web, 61 Flutter and six release checks. 514 opt-in .NET tests and one Flutter check were skipped in the default runs. Separate live commerce acceptance passed. Next is authorized staging identity and recovery validation. Publication and paid AI remain off, physical devices deferred, commercial launch on hold.
