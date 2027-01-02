# Production Integration · Stage 13

## Run private application acceptance

Run `./scripts/test-stage-apps.ps1 -Device emulator-5560` with the serial of a dedicated, booted Android emulator. Its AVD name must start with **MerchoraFull** followed by letters or digits. Use a disposable Google Play image with Chrome, no Customer installation, no Chrome debug state and port 18443 free. Keep other devices out of this test. Windows needs Flutter and adb on PATH, Git for Windows with its OpenSSL executable, restored .NET and Next dependencies, Playwright Chromium and the cached [Stage 12 Docker images](keycloak-commerce.md). Reserve host loopback ports 443, 15885 and 15886. Only use a trusted development machine.

The script builds the APIs, gateway, Seller web and debug Customer integration APK. It creates generated Keycloak realms, private stores, credentials and a migrated PostgreSQL ledger. The Docker network and application data are disposable. No external payment or shipping provider runs. Browser checks use generated users and trust scoped to this rehearsal.

## Identity and transport

- A dedicated confidential Seller web client signs in via the real Next.js login route, Keycloak authorization form and HTTPS callback. The browser receives a Secure, HttpOnly host-only session cookie. Next holds tokens in an encrypted local session. A process-local resolver and loopback tunnel preserve the staging hostname and certificate checks. An ephemeral TLS proxy terminates the browser connection in front of Next.
- Android opens Keycloak in a Chrome custom tab. AppAuth handles authorization, PKCE and the native redirect. The integration-only adapter exchanges the returned code and verifier over HTTPS using the generated CA and adb reverse. The normal Customer request path, platform secure session vault and secure checkout storage handle subsequent requests and recovery. The stage certificate in app-private cache selects this path. The earlier [Stage 11 runner](unified-commerce.md) installs the same test target without that certificate.
- Chrome trusts only the additional staging public key pins for this test. No machine or Android CA store is changed. The Android driver uses app-private files for synchronization. The driver removes port mappings, temporary debug settings and the installed app. Discard the dedicated AVD after use. Next session files, short-lived certificates and owned Docker resources are removed on completion.

## Business checks

1. Provision two unrelated Seller owners, each with three units of an approved THB 100 item in an unpublished store. The driver uses signed Seller API calls for setup, reservation and the second store's fulfillment and settlement.
2. Sign in through Seller web and Android. Flutter places one two-store checkout and cancels one child. Stop Flutter, restart the Customer API and recover the saved partial cancellation without re-entering credentials.
3. Place a second two-store checkout and pay THB 200 through the isolated simulation. Settle the second share. The first Seller dashboard shows THB 100 gross. Issue THB 25 back, ship with tracking and confirm delivery. Request a return from Android. Read the Seller alert, approve receipt and refund THB 75. Verify both dashboard windows and the Customer inbox.
4. Stop Flutter and restart the Seller, Customer and Seller reporting services. Restore Flutter and reload Seller web. Replay the original settlement. Require four seller orders, one and two available units, THB 100 refunded with zero first-store net and THB 98 second-store net with zero pending.

## Remaining qualification

This is a private Windows and Android emulator exercise. The debug adapter supplies the private CA and explicit endpoints. Physical Android and iOS, signed release builds, production discovery and trust, real providers, encrypted internal service links and owner launch approval remain separate. Stage 12 retains the dedicated revocation and provider-outage test. Paid AI, publication and managed scopes stay disabled.

## Stage 13 · Exercise Android AppAuth and Seller web across private multi-store HTTPS staging

The private application run passed Android Keycloak callback, Seller web login, two-store checkout, cancellation, simulated payment, shipping, return, refund, inbox, dashboard and restart checks. Four orders and both ledgers reconciled. The Stage 11 and 12 regressions, 16 Flutter tests, 130 Seller web tests and 13 platform and staging checks passed. The Stage 11 debug emulator rerun reported cold starts of 5.70, 6.44 and 2.67 seconds. Device performance remains unqualified. The disposable AVD and staging resources were removed. Phase 9 launch stays on HOLD pending owner approval.
