# Seller mobile development

The Android/iOS Flutter app is in `apps/seller-mobile`. Read [ADR 0010](../architecture/decisions/0010-seller-mobile-native-sessions.md) and current validation evidence in [implementation status](../IMPLEMENTATION_STATUS.md). This is a private read-only foundation; use Seller web for explicit account/business/store setup.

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

Keep the real `merchora-seller-mobile` client disabled until callback/logout validation is recorded and reviewed. It is public with standard flow/S256 and API audience, no password/service-account/implicit grants or app secret. Register only `dev.merchora.seller:/oauthredirect` and `dev.merchora.seller:/logout` for this development app. Other apps/admin and templates retain their activation gates. Real users/business records are never seeded by the test harness.

## Opt-in Android native scenario

`scripts/test-live.ps1 -NativeMobile -Filter 'FullyQualifiedName~SellerMobileUsesAndroidSystemBrowserAndSecureStorage'` uses the existing generated-realm/schema fixture and an internal driver. It supports Windows development and disposable Linux CI, with PowerShell 7 and Node dependencies under Seller web. Windows uses ignored Flutter/Android SDK paths and Android Studio JBR at `C:/Program Files/Android/Android Studio/jbr`; Linux CI uses its job Android SDK/JDK and the pinned project Flutter checkout. Start only a disposable Android 35 Google APIs x86_64 AVD named `merchora-seller-native-api35` on port 5580 (device `emulator-5580`) and wait for `sys.boot_completed=1`. The driver prepares only that named AVD's Chrome flags/CDP without adding a browser account, verifies mounted storage and clears its debug-app flag on exit. The old Android 36 AVD is no longer accepted. The driver rejects a different AVD, reverses ports, installs a fixture-only debug application, runs the native integration test and removes its forwards. Do not point it at a personal emulator/device or run overlapping invocations.

The scenario is designed to sign in via real Chrome/AppAuth/Keycloak, check S256/state/nonce/exact callback, read 21 owned stores across pages, exclude a foreign store by expected counts, fetch authorized detail, reconstruct the controller using actual secure storage and confirm token-free provider logout/local deletion. Database business counts must remain unchanged. The hosted Linux/KVM scenario passed on 2026-12-09; the Windows emulator remained unreliable. See implementation status for the exact commit/run evidence. The driver checks mounted storage and prepares/waits for Chrome CDP before building/running. Fixed native phases stream without serializing credentials or provider exceptions. This does not test an OS process restart, physical hardware, every callback attack, iOS runtime or production TLS. Existing backend live tests cover foreign ownership and PKCE tampering/replay independently.

All native diagnostics must remain generic: never emit raw callback URLs, plugin/provider exceptions, tokens, passwords or private seller payloads. Fixture credentials arrive only through scoped process environment; the browser companion fills DOM fields through loopback CDP. A failed native run must leave real app clients disabled. Emulator ANRs/startup/toolchain failures are recorded as blockers, not passes. Stop only the named test emulator when done; main Docker/web/API services are separate.

## Platform storage runtime gate

Run `flutter test integration_test/platform_storage_test.dart` on a disposable Android emulator or iOS simulator. It uses the real platform storage plugin, isolated fixture session values and fake identity/API boundaries to verify persisted restoration, logout deletion, expiry, environment mismatch and corrupt-record rejection. It does not validate AppAuth/browser interoperability or physical hardware. Hosted iOS CI creates and removes its own simulator for this test; the Android native CI job runs real AppAuth/Chrome/Keycloak against generated fixture resources. Both are additional to compilation and unit checks, and their observed results belong in implementation status.

Hosted Android and iOS platform-storage checks passed on 2026-12-09. The driver also checks its DOM fixture companion with its own desktop Chromium/server/credential and rejects a missing nonce before any credential POST. This preflight is test-driver evidence only. The real iOS system-browser/Keycloak flow passed on 2026-12-11 at `64dfdd2`, including process restoration and signed-out relaunch; see implementation status for the observed run. Keep the real mobile client disabled pending exact development activation review. Simulator and Keychain results do not constitute physical iPhone/release validation.

## iOS system-browser gate

See [ADR 0011](../architecture/decisions/0011-ios-native-browser-validation.md). The dedicated `seller-mobile-native-ios` CI job installs pinned Flutter, Java 21 and checksum-verified Keycloak 26.4.7, then runs `node apps/seller-web/tests/run-ios-browser.mjs` from the repository root. The runner requires macOS and `CI=true`; it owns ports 8080/8443/5443, a new realm/database and cloned simulator. Do not run it against an existing development identity host or personal simulator. No additional npm framework is required.

The test builds the production app with public HTTPS issuer/API configuration, trusts a generated CA only inside its disposable simulator, and drives the real system browser using XCTest. It checks private list/detail/pagination, process termination/relaunch with Keychain restoration, provider-confirmed logout and signed-out relaunch. The API is synthetic and read-only; backend isolation remains independently covered by the real Android/backend live suite. Fixed phase labels are the only runtime diagnostics; raw xcresult/provider output is intentionally not uploaded.

Observed 2026-12-11: the complete gate passed on `64dfdd2` and again on `a0e41f1` with the bounded viewport-readiness fallback exercised. See implementation status for the actual job links, failed attempts and separate environment retries. Keep the real mobile client disabled pending activation review.

For a protocol-only local check with Docker available, run `node apps/seller-web/tests/check-ios-native-fixture.mjs`. If OpenSSL is not on the process PATH, set `MERCHORA_TEST_OPENSSL` to its executable path for that command. This creates/removes a separate loopback container on port 18880 and generated HTTPS endpoints on 8443/5443. It validates trust denial, actual Keycloak S256 exchange/logout, signed private reads and invalid-token/write rejection, without changing the main stack. Passing this preflight is not a native iOS result. Exact observed CI results and remaining gates belong in implementation status.
