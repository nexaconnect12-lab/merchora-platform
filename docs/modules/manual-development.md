# Production Integration · Stage 14

## Start a private manual session

From PowerShell 7 at the repository root on Windows with Docker Desktop running, enter

```powershell
./scripts/start-manual.ps1
```

Wait for both signed-in Seller browser windows and the Customer app on **MerchoraManual14**. Use the launched browser windows. Their resolver and certificate pins apply only to this private run. Keep the terminal open. Close both windows to stop the services and emulator cleanly. Restart with the same command. Sessions expire independently of the accounts. Sign in again when prompted.

To display the local passwords in a private terminal, run

```powershell
./scripts/start-manual.ps1 -Accounts
```

| Username | Where to use it | Initial products |
| --- | --- | --- |
| orchard | Seller web · Orchard Goods | Market Tote and Garden Tote |
| harbor | Seller web · Harbor Supply | Weekend Tote and Beach Tote |
| customer | Customer on the dedicated Android emulator | Both shops through **Shop multiple stores** |

Each tote starts with 30 counted units and a THB 100 price. Each store has its own owner, private Studio drafts, generated previews and approved private listings. Saved changes, including stock deductions, carry over. The launcher does not refill inventory or recreate deleted data on restart.

## Try an order

1. On Android, sign in with Merchora. Choose **Shop multiple stores**, add an item from each store, review the cart and confirm the two seller orders.
2. In each Seller window, open the store's storefront rehearsal and reserve its order. Refresh seller orders on Android and confirm the simulated payment.
3. Use Seller web for tracking, delivery and refunds. Check the Customer inbox and the Seller dashboard. Close the windows, restart and compare the same order IDs, stock and activity.
4. Keep all data synthetic. No money moves and no product is published.

## Options and requirements

- `-WebOnly` skips Android. `-Verify` runs headless authentication and catalog checks and then stops. It does not place an order. `-Rebuild` refreshes the local builds. Use it after source changes. It does not migrate a saved database.
- Follow [Stage 13](staging-apps.md) for the cached local Docker images, Playwright Chromium, Git for Windows OpenSSL, restored packages, Flutter, adb and Android SDK. Use the API 37 Google Play x86_64 image with the SDK at ANDROID_HOME or C:\Android\Sdk. The launcher creates its own Pixel 5 AVD on port 5562. Reserve host loopback ports 443, 15885 and 15886. The existing personal emulator is separate.
- The Windows user profile under `%LOCALAPPDATA%\Merchora\Manual\profile.dpapi` holds encrypted credentials and stable owner/store bindings. Three Docker named volumes labelled `merchora.manual` retain Keycloak PostgreSQL, commerce PostgreSQL and MinIO data. Containers, private ingress trust and Seller browser sessions are temporary. The dedicated emulator retains its app data.
- Use the same Windows account and Docker context. Keep the encrypted profile and volumes together. Avoid Docker volume pruning, deleting the profile or changing the generated account passwords. Local retention is not a backup. A missing, busy or incorrectly labelled volume stops startup. After an interrupted shutdown check for the previous runner and its containers before retrying. Do not remove volumes to resolve a lock.
- This profile is for private development only. Managed scopes, paid AI, public storefronts, live payments, external notifications and publication remain disabled. Physical-device, signing and launch approvals remain separate.

## Stage 15 · Recover interrupted Chrome setup

After the previous launcher has stopped, restart normally with `./scripts/start-manual.ps1`. On the booted MerchoraManual14 emulator at port 5562 the launcher checks for an existing staging reverse tunnel first. With no active tunnel it can recover the exact Merchora Chrome command file, including a pin from an earlier run. It removes the old configuration before installing the current staging pin. Normal shutdown checks the current pin again before clearing the debug app and file.

The launcher stops for an unknown file, a symbolic link, a different debug target, an active debugger wait or a debug target without its identifying file. Inspect conflicting settings on the dedicated emulator before retrying. Do not wipe emulator data, reset system trust or delete persistent volumes. Other AVDs never receive automatic startup cleanup.

Run `node --test scripts/staging/android-chrome.test.mjs` for the recovery and refusal cases. Use `./scripts/start-manual.ps1 -Verify` with the previous launcher stopped for a local authentication and catalog check.

## Stage 14 · Keep private test accounts and stores across one-command local development sessions

Windows manual testing now reopens dedicated Keycloak, commerce and media volumes with a Windows user-protected profile. The dedicated Android emulator and two isolated Seller web sessions verified three account bindings, two unpublished stores and four available tote drafts after restart. Web-only startup, credential lookup, Flutter analysis, 16 Flutter tests and 15 staging and platform checks passed. Verification stopped temporary services and left the local data in place. Use ./scripts/start-manual.ps1 for interactive testing. Phase 9 remains on HOLD pending owner approval.
