# ADR 0014: Explicit Seller mobile private store creation

Accepted 2026-12-13 following the owner's store-creation request.

## Decision

Add store creation after the current seller business in the existing signed-in setup screen. Opening setup, authentication and refreshes remain read-only. The form accepts only store name and slug; the controller takes the tenant ID from the caller's current self-only seller profile. Use the existing `POST /api/tenants/{tenantId}/stores`; no backend endpoint, schema or identity configuration changes are needed. The server still checks current founding ownership, grants store membership atomically, enforces global slug uniqueness and never repairs revoked grants on retries.

Validate names as 1–160 characters without control characters, and slugs as 3–63 ASCII letters/digits with single internal hyphens. Slugs are trimmed/lowercased consistently with the existing API. Construct a fixed same-origin route and identity-free JSON body using the existing bounded native POST transport. Accept a creation receipt only when tenant, normalized name/slug and Unpublished status match the request. No policy text, settings, staff, verification approval or publication action is added.

Keep unsaved entries only in the mounted form. A stable panel key and persistent child location retain both fields while ownership/status is being refreshed. Leaving setup, sign-out and expiry discard drafts. Busy guards block concurrent taps; session epochs ignore late responses and prevent subsequent reads after logout. HTTP 401 clears the session; 403/404 withdraw cached private ownership/store data and the creation receipt.

Conflict, malformed response and uncertain command outcomes retain input and block submission until **Review stores and ownership** completes current-profile and private discovery reads. Ordinary setup refresh does not bypass that review gate. Do not retry automatically or infer which business owns a conflicting slug. An identical explicit retry relies on server idempotence; differing saved facts are never overwritten.

After a confirmed POST, refresh the private summary/list. Preserve the success receipt if a later discovery refresh fails, clearly distinguish that read failure and prevent another POST. Rechecking a retained receipt also checks store-detail authorization. **Create another store** is a separate explicit action. Stores remain unpublished, including when seller verification is pending.

## Validation and limits

Controller/API/widget tests cover guarded explicit writes, tenant/path/body restrictions, name/slug validation, response mismatches, conflicts, uncertain committed writes, failed post-success discovery, logout races, 401/403 behavior, narrow-layout interaction and ephemeral drafts. Independent existing Keycloak/PostgreSQL tests cover real concurrency, isolation, revocation and discovery. An opt-in host Flutter HTTPS check verifies invalid-token store POST denial without creating records.

See implementation status for executed build/test results and hosted failures. Mocked UI and independent backend checks do not establish complete native device store-creation interoperability. Mobile settings with revision conflicts is the next separate slice; native/device, signing and production release gates remain open.
