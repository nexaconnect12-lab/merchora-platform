# Seller mobile development

The Android/iOS Flutter app is in `apps/seller-mobile`. Read [ADR 0010](../architecture/decisions/0010-seller-mobile-native-sessions.md) and current validation evidence in [implementation status](../IMPLEMENTATION_STATUS.md). Mobile supports private discovery, explicit account/seller onboarding, unpublished store creation and private settings with revision-conflict handling.

## Account and seller onboarding

After sign-in, select **Account and seller setup**. Opening it or selecting **Refresh setup** only reads your current status. Select **Create account profile** to provision the shared account explicitly; it grants no business/store permission. Then enter a business name (1–160 characters, no control characters) and select **Create seller business** to create the initial business and owner membership. Each action requires its own submission. New sellers remain **Pending verification**; no store or publication is created.

Existing businesses show their server-returned name/status without an edit form. If setup changed in another client, refresh and review its current state; this screen cannot rename a business or restore revoked ownership. After a connection failure, refresh before retrying because the server may have saved the command. No automatic command retries occur. Validation/rate-limit errors use fixed messages; a session-ending 401 signs out locally.

Unsaved names remain only in this screen's memory through loading/errors and disappear when leaving setup, signing out or terminating the process. No account/business text is stored in the session vault or diagnostics. See [ADR 0013](../architecture/decisions/0013-explicit-mobile-onboarding.md). Device onboarding against a real seller session remains a separate validation check; automated widget and backend-fixture evidence are recorded individually in implementation status.

## Private store creation

After onboarding, open **Account and seller setup** and use **Create a private store** below the current business. Enter a store name (1–160 characters, no control characters) and slug (3–63 letters/digits with single internal hyphens). Slugs are saved lowercase and must be globally unique. Submit **Create private store** deliberately; no record is created by opening the form or refreshing. The business tenant comes from the current self-only seller profile and is checked again by the backend.

On conflict or uncertain completion, both entries remain in memory and submission is disabled. Select **Review stores and ownership** to read the current business and private store list before choosing an explicit retry. Ordinary **Refresh setup** does not bypass this gate. An identical saved name/slug under the same owned tenant returns the same store; creation cannot rename existing facts or restore revoked memberships. Conflict messages do not identify another business or disclose its store data.

A successful submission shows **Status: Unpublished** and refreshes the private store list/summary. If that later read fails, the app keeps the confirmed creation receipt and asks for review; it does not automatically submit again. Use **Back to stores** to return to discovery or **Create another store** for a fresh explicit form. Unsaved inputs disappear on leaving setup, sign-out, expiry or process loss and never enter the vault/logs. Verification approval and publication remain separate; private settings are described below. See [ADR 0014](../architecture/decisions/0014-explicit-mobile-store-creation.md); native/device validation remains distinct from mocked widget and independent backend checks.

## Private store settings

Open an owned store, then **Edit private settings**. Policy text is fetched only inside that editor. Select supported business country, currency and language values and edit the description/delivery/return/cancellation text. Description is limited to 2,000 characters; each policy to 4,000. **Save private settings** replaces all seven fields; blank optional text clears its stored value. Saving does not approve policy suitability, seller verification or publication.

After a revision conflict or uncertain result, your entries remain unchanged and Save is disabled. Select **Load current settings** to compare the server values. Choose **Keep my edits using current revision**, then press Save separately to deliberately replace that revision, or choose **Discard edits and load current settings** to replace your draft. Loading current values alone never changes your draft or retries a write.

**Back to store — discard unsaved edits** closes the editor and removes private snapshots/drafts. Sign-out, expiry and access denial also clear them. Nothing is persisted in the vault or logs; process loss discards unsaved edits. Return to your stores and use the normal refresh action to update configuration counts after a save. See [ADR 0015](../architecture/decisions/0015-mobile-private-store-settings.md). Native/device settings validation and signed releases remain separate gates.

## Reviewed shared development profile

As of 2026-12-11, the real local Seller mobile client is enabled after the recorded Android/iOS native gates and reviewed activation. See [ADR 0012](../architecture/decisions/0012-seller-mobile-development-activation.md). The persistent realm uses `https://localhost:8443/realms/merchora`; the API uses `https://localhost:5443`. Seller web remains `http://127.0.0.1:3000` with its existing exact callback/logout. Other apps/admin and mobile import templates stay disabled. Sign-in/reads grant no business permission or records.

From the repository root, with the existing web build, ignored private settings, Docker, Node and OpenSSL available:

```powershell
./scripts/configure-seller-mobile.ps1                 # Read-only inventory/review
./scripts/configure-seller-mobile.ps1 -Apply          # Prepare HTTPS and exact client; no new enable
./scripts/configure-seller-mobile.ps1 -Apply -Enable  # Explicit reviewed activation
./scripts/start-mobile-development.ps1 -NoBuild       # Reuse current builds/verified owned processes
node scripts/open-development-seller.mjs --smoke     # Real HTTPS login form, no credentials
node scripts/open-development-seller.mjs             # Optional isolated interactive browser
./scripts/test-live.ps1 -NoBuild                     # Current builds/dependencies required
./scripts/stop-mobile-development.ps1                # Stop only verified owned Windows hosts
```

Build Seller web before the first Apply. Stop conflicting listeners before the first issuer transition; scripts never kill unknown processes. Full `test-live.ps1` restores native Node modules, so stop the owned web process first on Windows (`stop-mobile-development.ps1 -Name web`) and restart it after the suite. `-NoBuild` avoids dependency restoration. Use `compose.yml` plus `compose.https.yml` when manually starting this profile; the local marker makes the live-suite script retain it. Do not downgrade the persistent issuer after business identities exist.

The transition refuses existing profile/membership/seller/store/tenant bindings; this instance had zero of each. It preserves Keycloak users, web client secret, session key/database and business state. Existing HTTP-issuer sessions need fresh sign-in. A populated database requires a reviewed migration, not rewriting issuer keys.

Public URI-only defaults are in `apps/seller-mobile/config/development.json`. Preparation generates ignored `.artifacts/development/mobile-defines.json` with those URLs and the **public CA certificate** encoded as `MERCHORA_DEVELOPMENT_CA_BASE64`. From the app directory:

```powershell
flutter run --debug --dart-define-from-file=../../.artifacts/development/mobile-defines.json
flutter test test/development_tls_smoke_test.dart --dart-define-from-file=../../.artifacts/development/mobile-defines.json --dart-define=MERCHORA_DEVELOPMENT_TLS_SMOKE=true
```

The smoke test checks host Dart HTTPS discovery and invalid-token denial, not native browser login. Custom CA defines are rejected outside debug/the exact loopback profile. Private `ca.key`/`server.key` stay in `.artifacts/development-tls`; distribute only `ca.pem` to an explicitly selected owned development emulator/simulator. Android requires its public CA installed as a user CA for native browser trust; reverse only that device's ports 8443/5443. iOS requires public-CA installation and explicit trust on the owned simulator/device. No host-wide trust installation is performed. Device installation/shared-realm seller sign-in was not executed in this activation slice; physical hardware, signed release, claimed links and production TLS remain open gates.

The optional Chromium launcher uses its own ignored profile and an exact leaf SPKI certificate exception after strict chain/name/expiry checks; other browser/global trust remains unchanged. This is development-only. Near-expiry/incomplete certificate sets fail closed; stop owned processes and review renewal explicitly, then regenerate public defines and update trust on selected devices. Never commit artifacts or use certificate-error bypasses in app code.

## Toolchain and checks

Use Flutter **3.50.2**, Git commit `7ba05ddf9b7af365a5d690bd7c42718d74a17a75`, Dart **3.14.2**. A project-local SDK can live in ignored `.artifacts/toolchains/flutter`; do not commit SDKs, caches, local.properties, credentials, APKs or generated outputs. Android uses compile SDK 36/minimum 24, Gradle 9.5.0, AGP 9.3.1 and NDK 28.2.13676358. Set `JAVA_HOME`, `ANDROID_HOME`/`ANDROID_SDK_ROOT`, `PUB_CACHE` and `GRADLE_USER_HOME` only for your process as needed. iOS minimum is 15; compilation requires macOS/Xcode and signed testing requires suitable provisioning. No global PATH changes are required.

From the app directory with Flutter on the process PATH:

```powershell
flutter pub get --enforce-lockfile
dart format --output=none --set-exit-if-changed lib test integration_test
flutter analyze
flutter test
flutter build apk --debug
flutter build apk --release
```

Release APK is unsigned. Do not distribute the debug build or add debug signing to release. Hosted CI also attempts `flutter build ios --release --no-codesign`; a successful unsigned compile is not a Keychain/browser runtime test.

## Deployment settings

Only public settings belong in `--dart-define`: `MERCHORA_ISSUER` (exact `/realms/name` URL), `MERCHORA_API` (origin only) and optional `MERCHORA_ALLOW_LOCAL_HTTP=true` for debug loopback. Missing/invalid values show an unconfigured screen without making requests. Client ID and development redirect/logout URIs are fixed in code and native platform registration. No secret, password, admin token or refresh token belongs in defines.

For a disposable Android emulator, reverse only its ports 8080 and 5000 to the corresponding loopback development services. Then use issuer `http://localhost:8080/realms/merchora`, API `http://127.0.0.1:5000`, and the explicit debug HTTP flag. Release rejects HTTP even with that flag; iOS does not have a local ATS exemption. Do not substitute a LAN address, wildcard redirect or expose Docker bindings.

The reviewed local `merchora-seller-mobile` client is now enabled under the shared HTTPS profile above. It is public with standard flow/S256 and API audience, no password/service-account/implicit grants or app secret. Register only `dev.merchora.seller:/oauthredirect` and `dev.merchora.seller:/logout` for this development app. Other apps/admin and templates retain their activation gates. Real users/business records are never seeded by the test harness.

## Opt-in Android native scenario

`scripts/test-live.ps1 -NativeMobile -Filter 'FullyQualifiedName~SellerMobileUsesAndroidSystemBrowserAndSecureStorage'` uses the existing generated-realm/schema fixture and an internal driver. It supports Windows development and disposable Linux CI, with PowerShell 7 and Node dependencies under Seller web. Windows uses ignored Flutter/Android SDK paths and Android Studio JBR at `C:/Program Files/Android/Android Studio/jbr`; Linux CI uses its job Android SDK/JDK and the pinned project Flutter checkout. Start only a disposable Android 35 Google APIs x86_64 AVD named `merchora-seller-native-api35` on port 5580 (device `emulator-5580`) and wait for `sys.boot_completed=1`. The driver prepares only that named AVD's Chrome flags/CDP without adding a browser account, verifies mounted storage and clears its debug-app flag on exit. The old Android 36 AVD is no longer accepted. The driver rejects a different AVD, reverses ports, installs a fixture-only debug application, runs the native integration test and removes its forwards. Do not point it at a personal emulator/device or run overlapping invocations.

The scenario is designed to sign in via real Chrome/AppAuth/Keycloak, check S256/state/nonce/exact callback, read 21 owned stores across pages, exclude a foreign store by expected counts, fetch authorized detail, reconstruct the controller using actual secure storage and confirm token-free provider logout/local deletion. Database business counts must remain unchanged. The hosted Linux/KVM scenario passed on 2026-12-09; the Windows emulator remained unreliable. See implementation status for the exact commit/run evidence. The driver checks mounted storage and prepares/waits for Chrome CDP before building/running. Fixed native phases stream without serializing credentials or provider exceptions. This does not test an OS process restart, physical hardware, every callback attack, iOS runtime or production TLS. Existing backend live tests cover foreign ownership and PKCE tampering/replay independently.

All native diagnostics must remain generic: never emit raw callback URLs, plugin/provider exceptions, tokens, passwords or private seller payloads. Fixture credentials arrive only through scoped process environment; the browser companion fills DOM fields through loopback CDP. Native fixtures never alter real-client enablement; a failed run cannot authorize a new activation. Emulator ANRs/startup/toolchain failures are recorded as blockers, not passes. Stop only the named test emulator when done; main Docker/web/API services are separate.

## Complete native Seller setup scenario

Use the same named disposable Android API 35 emulator and generated realm/schema prerequisites as the read-only native scenario. With current live-suite builds and browser dependencies, run from the repository root:

```powershell
./scripts/test-live.ps1 -NoBuild -NativeMobile -Filter 'FullyQualifiedName~SellerMobileCompletesNativeSetupAndRevisionConflict'
```

The dedicated Android CI job runs the existing read-only discovery test and this setup case as separate filtered invocations. The setup browser companion selects only the generated `mobile-setup` identity. Production widgets drive explicit profile/business/store/settings actions against the real backend. The scenario checks a foreign slug conflict, foreign read/write denial, a real second-client settings revision conflict, retained edits, explicit keep-and-save, optional clearing, secure-vault controller reconstruction and provider/local logout. Database postchecks require exactly one new owned business/store graph, pending verification, unpublished state and revision three with exact fixture settings. Foreign grants/configuration remain unchanged; fixture realms/schema/hosts are removed.

No shared-realm users/business records are seeded. Passwords stay only in scoped process/browser memory; generated foreign IDs in Dart defines are fixture identifiers, not credentials. Only allowlisted phase labels reach output. Do not run overlapping native invocations on the same emulator or inspect raw provider/plugin output. A compile, desktop-CDP preflight or unit pass is not a device pass; executed runtime evidence and failures are recorded in implementation status.

This scenario uses the existing Android debug loopback HTTP allowance. It does not establish release TLS, an Android OS process restart, physical hardware or iOS setup writes. The original iOS native browser job uses a synthetic read-only API; the separate real-backend setup job below supplies its own evidence.

### iOS complete setup with real isolated backend

The separate `seller-mobile-native-ios-setup` macOS CI job runs `node apps/seller-web/tests/run-ios-setup.mjs`. It requires a private CI host with free loopback ports 8080/8443/5443/5544/15432/15100/15000, pinned Flutter/Keycloak/.NET and PostgreSQL 17 binaries selected by `MERCHORA_PG_BIN`. It never starts a shared PostgreSQL service. A fresh password-protected loopback cluster/database receives real EF migrations; the actual API and YARP serve setup commands. A generated Keycloak realm enables only the reviewed mobile client and contains two fixture identities.

The shared Flutter integration test drives deliberate profile/business/store/settings actions, foreign slug/read/write denial, real concurrent revision recovery, secure-vault controller reconstruction and provider/local logout. XCTest launches the prebuilt test entrypoint, operates system-browser prompts and checks Flutter's actual post-teardown result (exactly one successful test) through a separate bounded HTTPS test-control listener on port 5544. It accepts only ordered fixed phases and pass/fail counts, never credentials/private text, and cannot serve API/business responses. XCTest never drives setup forms. No concurrent Flutter CLI debug attachment is used. Credentials stay in scoped helper environments; Dart defines contain only public endpoints, an explicit test-entrypoint flag and isolated foreign UUIDs. The generated CA is trusted only inside the owned simulator. Independent SQL checks require exactly one new business graph, pending/unpublished state, revision three and untouched foreign grants/configuration. Owned realm/database/processes/simulator/private files are removed on exit. Interruption cleanup targets only the recorded owned simulator.

This test reconstructs the production controller using the native vault; the original read-only gate separately tests OS process relaunch. A committed test or passing unit checks does not close the native iOS gate. Hosted execution evidence belongs in implementation status. Main development identities/business data and host trust remain untouched; physical-device/signing/release, verification approval and publication remain separate.

The XCTest helper receives only the generated realm, fixture password and public DER CA in its scoped runner environment. Its control-channel trust delegate accepts only localhost:5544 and validates that exact owned CA chain, certificate validity and SSL hostname; it does not install host trust or disable TLS validation. Control rejection diagnostics contain fixed categories/counts only, never headers or payload values. Production API/system-browser trust remains the owned simulator's CA store.

Observed 2026-12-14: the complete iOS setup gate passed on `081005e`, [job 151564800955](https://github.com/nexaconnect12-lab/merchora-platform/actions/runs/49263972717/job/151564800955). All 13 phases, one successful framework result, exact single OAuth/provider logout events, independent SQL effects/isolation and owned cleanup passed. Earlier startup/reporting/post-test failures remain in implementation status. This is simulator development evidence; physical iPhone/signing/release gates remain open.

Observed 2026-12-14: the complete setup native case passed locally on the owned Windows/WHPX API 35 emulator with zero skips, including the independent database assertions. The separate read-only native case also passed with unchanged business counts. Earlier failed attempts and exact limitations remain in implementation status; new-source hosted results are separate from these local runtime passes.

## Platform storage runtime gate

Run `flutter test integration_test/platform_storage_test.dart` on a disposable Android emulator or iOS simulator. It uses the real platform storage plugin, isolated fixture session values and fake identity/API boundaries to verify persisted restoration, logout deletion, expiry, environment mismatch and corrupt-record rejection. It does not validate AppAuth/browser interoperability or physical hardware. Hosted iOS CI creates and removes its own simulator for this test; the Android native CI job runs real AppAuth/Chrome/Keycloak against generated fixture resources. Both are additional to compilation and unit checks, and their observed results belong in implementation status.

Hosted Android and iOS platform-storage checks passed on 2026-12-09. The driver also checks its DOM fixture companion with its own desktop Chromium/server/credential and rejects a missing nonce before any credential POST. This preflight is test-driver evidence only. The real iOS system-browser/Keycloak flow passed on 2026-12-11 at `64dfdd2`, including process restoration and signed-out relaunch; see implementation status for the observed run. The subsequent reviewed development activation is documented above. Simulator and Keychain results do not constitute physical iPhone/release validation.

## iOS system-browser gate

See [ADR 0011](../architecture/decisions/0011-ios-native-browser-validation.md). The dedicated `seller-mobile-native-ios` CI job installs pinned Flutter, Java 21 and checksum-verified Keycloak 26.4.7, then runs `node apps/seller-web/tests/run-ios-browser.mjs` from the repository root. The runner requires macOS and `CI=true`; it owns ports 8080/8443/5443, a new realm/database and cloned simulator. Do not run it against an existing development identity host or personal simulator. No additional npm framework is required.

The test builds the production app with public HTTPS issuer/API configuration, trusts a generated CA only inside its disposable simulator, and drives the real system browser using XCTest. It checks private list/detail/pagination, process termination/relaunch with Keychain restoration, provider-confirmed logout and signed-out relaunch. The API is synthetic and read-only; backend isolation remains independently covered by the real Android/backend live suite. Fixed phase labels are the only runtime diagnostics; raw xcresult/provider output is intentionally not uploaded.

Observed 2026-12-11: the complete gate passed on `64dfdd2` and again on `a0e41f1` with the bounded viewport-readiness fallback exercised. See implementation status for the actual job links, failed attempts and separate environment retries. The subsequent reviewed development activation is documented above.

For a protocol-only local check with Docker available, run `node apps/seller-web/tests/check-ios-native-fixture.mjs`. If OpenSSL is not on the process PATH, set `MERCHORA_TEST_OPENSSL` to its executable path for that command. This creates/removes a separate loopback container on port 18880 and generated HTTPS endpoints on 8443/5443. It validates trust denial, actual Keycloak S256 exchange/logout, signed private reads and invalid-token/write rejection, without changing the main stack. Passing this preflight is not a native iOS result. Exact observed CI results and remaining gates belong in implementation status.
