# Additive development realm scope upgrade

The initial public realm import omitted the built-in basic/profile/email definitions. The corrected import fixes new realms. Existing realms need an additive upgrade, not deletion, reimport or volume replacement.

With Docker/Keycloak running and private bootstrap credentials in ignored `infrastructure/.env`, use PowerShell 7:

```powershell
# Read-only configuration preflight and planned change counts:
./scripts/upgrade-keycloak-scopes.ps1
# Apply the reviewed additive plan, then verify convergence:
./scripts/upgrade-keycloak-scopes.ps1 -Apply -NoBuild
# Repeat: expected zero scopes/mappers/links to create.
./scripts/upgrade-keycloak-scopes.ps1 -Apply -NoBuild
```

`-NoBuild` uses the current `.artifacts/live` Release utility; omit it when code changed. The CLI is fixed to `http://localhost:8080` and the `merchora` development realm. The underlying utility also accepts generated integration realm names for tests. It rejects remote servers, privileged realms, enabled app clients, non-OIDC client/scope protocols, duplicate/conflicting required mappers, conflicting scope attributes and required scopes configured as optional. It does not enable or disable clients, change callback allowlists, change realm registration/MFA/SSL, create users, provision memberships or touch client secrets.

The desired configuration comes from checked-in `infrastructure/keycloak/merchora-realm.json`: basic, profile, email and merchora-api-audience. Before writing, the utility reads all required scopes/mappers and all six Seller/Customer/Studio app clients and their default/optional scope links. It then creates only missing scopes/mappers and adds only missing required default links. Custom scopes, extra mappers, unrelated default links and all non-scope client settings are preserved. Existing incompatible settings require manual review; they are never silently overwritten.

A second full preflight checks convergence. A successful repeat issues no configuration writes. Keycloak Admin REST operations are not transactional: an HTTP failure can leave safe partial additive progress. Stop concurrent administration during upgrade, inspect the reported conflict/failure, and rerun after resolution. There is no automatic destructive rollback, no overwrite mode and no scope/client deletion in the utility. A dry run still authenticates a local bootstrap session and logs it out; it performs no configuration mutations.

Credentials are passed through temporary process environment variables, never CLI arguments or tracked configuration. Only change counts and sanitized errors are printed. The local bootstrap password grant is used exclusively for this development administration tool and is not enabled on public clients. Production migration requires its own reviewed deployment identity, secure transport and procedure.

Tests reproduce a legacy realm, verify dry run versus apply, zero-change repetition, actual subject/email/profile claims, missing-mapper repair, preservation of custom/client settings, and refusal of mapper conflicts or optional-to-default promotion. All test mutations are confined to generated realms. See [live security suite](../testing/live-security-suite.md).

Reference: [Keycloak 26.4.7 Admin REST API](https://www.keycloak.org/docs-api/26.4.7/rest-api/).
