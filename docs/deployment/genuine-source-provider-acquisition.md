# Genuine source-provider acquisition gate

Scope: [ADR 0052](../architecture/decisions/0052-genuine-source-provider-acquisition.md), the owned credential-acquisition portion of S3 after the [isolated service gate](authenticated-source-service.md).

```powershell
dotnet build Merchora.slnx -c Release -m:1
dotnet test tests/Merchora.Tests -c Release --no-build --filter "Category!=Live"
dotnet ef migrations has-pending-model-changes --project services/platform/Merchora.Infrastructure --configuration Release --no-build
node --test apps/seller-web/tests/source-provider-contract.test.mjs
node apps/seller-web/tests/run-source-provider-network.mjs
```

Prerequisites are the repository's pinned SDK/Node/dependencies, Docker Engine, OpenSSL and Playwright Chromium. The runner uses the existing digest-pinned Keycloak 26.4.7 and PostgreSQL fixture image; it does not install host trust, change shared services or copy source approvals into a persistent database. Its eight fixed phases must all pass, with `SOURCE_PROVIDER_CLEANUP_PASS` recorded separately. Early failures are never full-gate passes.

The fixture owner creates an exact `.artifacts/admin-mfa/<id>` directory and marker with restrictive permissions, a generated CA/identity leaf and four independent purpose peer keys/PFX files. The container uses a unique name and ownership label and loopback-only published port. Before deletion the runner verifies the label and the resolved exact owned artifact path/marker; .NET similarly checks generated schema/role suffixes and its separate exact certificate directory, then deletes only owned resources. Browser contexts, private hosts, connections and certificates close before database/container/artifact removal. Cleanup failure fails the gate.

Browser password/TOTP/PKCE/nonce and source client-credentials acquisition use only these generated identities. Real access and ID tokens remain in private memory/stdio IPC; no fixture signing shortcut exists in provider mode. Provider-side grants, signed purpose/role/certificate mappings and finite audience ceilings remain independent of the owner-provisioned session/scoped permits and synthetic identity/consent evidence in PostgreSQL. Provider credentials cannot create authority or auto-select a target. The service still rejects dangling/mixed/unsafe profiles and remains off outside the owned `SourceTesting` configuration. Keys are pinned from scoped authenticated discovery/JWKS; rotation/re-enrollment is separate.

The runner verifies wrong OTP/lower-assurance requests, code replay, disabled password/human service grants, wrong source secret, missing API trust/certificate, cross-purpose/ID/tampered tokens, exact admission replay, fresh provider-session/service-token denial, actual read-privilege loss, owner session revocation, incident audit rollback/exact retry and mapped consent/source self-denial. Original business snapshots and recovery-blocked manifests are checked through a finite test-only control channel; no arbitrary SQL, provider URL, permission expansion or production endpoint is exposed.

Executed locally: eight genuine phases and owned cleanup; 615 deterministic .NET cases, eight Node provider-contract cases, all 191 existing PostgreSQL regressions with zero skips/owned cleanup, and Release/EF checks. The independent CI job installs Chromium only in its job and invokes this gate; its registration is not a hosted pass.

Corrected attempts are explicit: generated peer common names and realm storage IDs initially exceeded provider/tool limits; short owned names/IDs fixed them. Early .NET provider authentication treated provider references as local GUIDs; bounded opaque references with exact versioned mapping fixed that mismatch without changing the fixture profile. The standalone API fixture needed an explicit content root, which fixed its startup I/O failure. Initial xUnit analyzer failures were corrected without suppressions or assertion weakening. Safe diagnostics report only fixed stage/purpose/file-line/status categories; no raw private values are printed. Final passes exclude these failed attempts.

Next: separately request S4 staged all-path integration/cutover validation with the full guarded/fenced DEP inventory. Actual human identity/source approval, informed consent UI/BFF BindIdentity, external provider/session consumers and verified reconciliation, restore/retention/custody and operational activation remain open. Phase 1's approved Seller boundary stays fixed.
