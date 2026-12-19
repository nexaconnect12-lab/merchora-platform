# Isolated Admin verification reads

[ADR 0023](../architecture/decisions/0023-postgres-admin-full-stack-operations.md) adds the separate `--bff --postgres` mode with actual PostgreSQL/SELECT-only request DI through TLS, Next, YARP and Kestrel; see the [operations runbook](admin-postgres-operations.md). This newer gate complements the SQLite `--api` bridge and standalone database assertions. It injects database/privilege/identity/session-key failures, provider signing rollover and invalid requests with unchanged business-row verification. Shared activation, decisions, production recovery and publication remain closed.

Scope: [ADR 0021](../architecture/decisions/0021-isolated-admin-verification-reads.md). The platform now contains a named administrator authentication scheme and read-only queue/detail API. The feature is disabled by default and refuses activation outside **VerificationTesting**. This runbook does not authorize enabling shared clients, provisioning real reviewers or applying shared database changes.

## Validate

From the repository root, with Docker, Node, pinned .NET tools and Seller web/Chromium prerequisites from the [MFA runbook](administrator-mfa-gate.md):

```powershell
dotnet build Merchora.slnx -c Release -m:1
dotnet test Merchora.slnx -c Release --no-build -m:1 --filter 'Category!=Live'
node scripts/test-verification-database.mjs --no-build
node apps/seller-web/tests/run-admin-mfa.mjs --api
dotnet ef migrations has-pending-model-changes --project services/platform/Merchora.Infrastructure --configuration Release --no-build
```

Do not build over a running `Merchora.AdminReadGate` process on Windows; its loaded assemblies can hold file locks. Run builds before the browser/API gate. The gate console also supports `--self-test`, with a distinct **SELF_TEST** marker and synthetic signatures; it never substitutes for the real-provider `ADMIN_READ_API_PASS`.

The Node runner creates fresh owned Keycloak realms/clients/users with actual API-scoped read roles. The public negative-control token has the Seller `merchora-api` audience; the Admin token has `merchora-admin-api`. Both are genuinely signed and independently verified. Short privileged tokens require a fresh full MFA login before entering .NET. Public controls remain valid for up to five minutes so test-host startup cannot falsely turn scheme isolation into an expiry test.

The test-only console receives tokens and public fixture CA material through bounded stdin, launches the actual platform through WebApplicationFactory and loads disposable SQLite business fixtures. Its HTTPS handler uses only the generated CA with hostname/chain checks; the runtime document URL guard remains active. It exercises authorized pages/detail, hidden/unknown 404s, exact allowed fields, malformed query/body/cursor rejection, Admin-on-Seller and Seller-on-Admin denial, current revision/revocation and unchanged business graph/policies/publication/audit counts. Output is restricted to fixed diagnostic stages and a pass marker; exception bodies, URLs, tokens and private fixtures are suppressed.

The separate PostgreSQL gate executes eight tests, including real repeatable-read/READ ONLY queries and SELECT-only role permissions. That reader cannot access UserProfiles, private StoreConfigurations or the decision ledger, write status/coverage/lock markers, or create schema objects. Its temporary role/schema are owned fixtures; no shared credentials or data are consumed. This is layered evidence, not a claim that the browser/API bridge ran on PostgreSQL or through the gateway.

## API contract

| Surface | Behavior |
| --- | --- |
| Configuration | `VerificationAdministration:Enabled`, exact HTTPS `Authority` and `Client`, distinct HTTPS `Identity:Authority`; explicit VerificationTesting host only. |
| Authentication | Named VerificationAdmin scheme; exact issuer/client/API audience, signed RS256/MFA/time/client-role profile, current database read grant/conflict declaration. |
| Queue | `GET /api/admin/seller-verifications?pageSize=20&after=<opaque-cursor>`; size 1–50, no unknown/duplicate fields. |
| Detail | `GET /api/admin/seller-verifications/{sellerId}`; eligible, authorized and conflict-free only. |
| Response fields | sellerId, caseId, businessName, status, revision, createdAt; queue adds items/nextCursor. No policies, tenant/profile/reviewer links or audit bodies. |
| Denial | 401 invalid privileged token/profile; 403 missing/revoked current coverage or stale cursor revisions; 404 unknown/ineligible/conflicted target; 400 malformed query/body/cursor. Responses are no-store. |
| Writes | No mapped Admin command routes, decision writer registration, automatic grants/profile creation or publication. |

Cursors expire after five minutes, bind reviewer and current grant/declaration revisions, and use process-local ephemeral protection. Restart invalidates them; explicitly restart discovery. Never log cursors or tokens. A read's database snapshot may complete before a concurrent revocation; subsequent requests observe committed changes.

`VerificationRuntimePrivileges.GrantReadOnlyAsync` is a separate explicit operator helper for a fresh dedicated non-owner/non-inherited/non-privileged principal. It is not called by the API or migrations. Do not use the earlier decision writer role for read-only hosting. Real role credentials, backups/retention, production key/session storage and managed reviewer provisioning need separate review.

The main admin realm/client, shared configuration and business data stay unchanged. [ADR 0022](../architecture/decisions/0022-isolated-admin-bff-review-ui.md) now adds the isolated BFF and actual Kestrel/YARP browser network gate; see [its runbook](admin-bff-isolated.md). Full PostgreSQL browser execution, forced cleanup/tamper, metadata/key rotation/IdP outage recovery, operations, commands and real activation remain separate. Verification decisions and publication remain closed.
