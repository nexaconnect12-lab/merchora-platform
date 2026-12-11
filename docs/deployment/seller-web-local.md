# Seller web local development

Requires Node **24.19.0**, npm, existing .NET API/YARP and loopback Docker/Keycloak. The app is not a public deployment. Keep infrastructure/.env and apps/seller-web/.env.local ignored and private. No NEXT_PUBLIC secret or credential belongs in source.

After reviewed [mobile development activation](seller-mobile-local.md), the shared identity issuer is `https://localhost:8443/realms/merchora` and API origin is `https://localhost:5443`. This supersedes the legacy HTTP identity/API addresses below for that profile. The Seller web address/callback/logout stay exact `http://127.0.0.1:3000`; startup scopes `NODE_EXTRA_CA_CERTS` to the web process without changing global trust. Existing secret/session key/database are preserved; old HTTP-issuer sessions need fresh sign-in. Use `node scripts/open-development-seller.mjs` from the repository root for the optional isolated development browser; its leaf SPKI exception is development-only. Both reviewed Seller clients may be enabled; customer/Studio/admin stay disabled. Do not overwrite the HTTPS overlay or issue a new web secret when restarting this profile. Stop the owned web process before `npm ci` on Windows to avoid native-module locks.

From apps/seller-web:

```powershell
npm ci --ignore-scripts --no-fund --audit=false
npm run check
npm test
$env:NEXT_TELEMETRY_DISABLED = '1'
npm run build
npm audit --omit=dev --audit-level=high
```

Before enabling a real local client, run the isolated real browser suite with `./scripts/test-live.ps1` from the repository root. It builds both stacks and installs Chromium (Linux system packages via --with-deps). `-NoBuild` requires current .NET and production web builds plus an already installed Chromium. The fixture enables a confidential client only in its disposable realm, seeds only its generated schema and cleans hosts/realms/schema. Screenshots remain in ignored .artifacts/seller-web-live; encrypted session databases are removed when the driver exits normally.

After browser validation, from the repository root:

```powershell
./scripts/configure-seller-web.ps1                 # Read-only preflight
./scripts/configure-seller-web.ps1 -Apply          # Exact settings + ignored secrets, client stays disabled
./scripts/start-seller-web.ps1                    # Windows hidden loopback production server
# Verify http://127.0.0.1:3000/health is 200, then:
./scripts/configure-seller-web.ps1 -Apply -Enable
./scripts/configure-seller-web.ps1 -Apply -Enable # Convergence check; preserves local secret/key
```

Open [Merchora Seller](http://127.0.0.1:3000). Exact callback: http://127.0.0.1:3000/auth/callback; exact logout return: http://127.0.0.1:3000/?signedout=1. Do not substitute localhost in the application address: Origin and callbacks are intentionally exact. Keycloak remains http://localhost:8080 and YARP http://127.0.0.1:5000. Only the seller-web client is enabled; other apps and admin are unchanged. No real users/business records are seeded. Existing account credentials are managed by Keycloak; SMTP/social/registration readiness and real-user provisioning are separate work. The bootstrap administrator is not a seller login.

Sign-in and page reads create no profile/tenant/store. Use **Account and seller setup** from the dashboard for the separate explicit account and pending-business steps; then **Create a private store** and its **Edit private settings** form. Creation derives the tenant server-side. All stores remain unpublished; setup is not verification approval or a public storefront. Settings use full replacement: blank optional text clears it. A stale revision preserves unsaved entries in an encrypted five-minute draft and offers comparison/discard/reload; it never silently overwrites another save. A draft is unavailable after expiry/new login. Sessions remain short-lived with no refresh tokens retained. Sign-out clears the local session before provider confirmation; if that fails or is cancelled, only local logout is guaranteed.

The startup script writes ignored logs under .artifacts/seller-web and refuses an occupied port. Stop only the verified owned node process before rebuilding/restarting on Windows; do not kill all Node processes. It must be restarted after reboot. For a foreground process on another OS, run `npm start -- --port 3000` in apps/seller-web after supplying the same private settings. Bind only to loopback. Never overwrite ignored local secrets while reusing configured clients/session databases. Protect files with OS ACLs; production needs shared session storage/secret management, HTTPS and additional operational/security validation.
