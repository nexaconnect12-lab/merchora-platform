# ADR 0010: Seller mobile native sessions and private discovery

Status: accepted for development foundation; native/release gates remain explicit.

## Decision

Keep Seller mobile in `apps/seller-mobile`, separate from Seller web, Customer and Studio. Pin Flutter 3.50.2 (commit `7ba05ddf9b7af365a5d690bd7c42718d74a17a75`), Dart 3.14.2, AppAuth 13.2.0 and secure storage 11.2.0 with a committed pub lockfile. Flutter's extracted Material library is pinned independently. No new backend/schema is needed.

Use the public `merchora-seller-mobile` client in the shared realm. AppAuth owns system-browser Authorization Code/S256, state and nonce handling; no embedded login, password capture, confidential secret or direct password grant exists in the app. Development identifiers are `dev.merchora.seller`, callback `dev.merchora.seller:/oauthredirect` and logout `dev.merchora.seller:/logout`. These are development choices, not a verified production domain. Exact server callbacks and successful native validation precede any real client activation; realm templates stay disabled.

Retain only access token, bounded absolute expiry and issuer/API/client binding as one platform secure-storage value. Android uses the plugin's Keystore-backed encryption; iOS uses device-only unlocked Keychain accessibility and the app's own access group. Refresh/ID tokens are discarded. Expiry is five seconds before the earlier of provider expiry or thirty minutes; no refresh/offline session is promised. Validate stored shape, environment and expiry before restoration; fail closed on corrupt/unavailable storage. Serialize writes/deletions so logout wins over late persistence. Operation generations prevent late browser/API results from restoring private state. Check expiry on resume, before reads and by timer.

Delete local credentials and labels before provider logout. Send `client_id` and exact post-logout URI without token hints; provider confirmation is required. Provider cancellation/failure never restores local authentication. A storage-deletion failure is explicitly visible and requires clearing app data before device sharing. Local logout does not immediately revoke an already issued bearer token at the API, and Keychain may survive uninstall.

Expose only existing self-scoped dashboard, bounded slug-cursor list and freshly authorized store-detail GETs. Construct paths internally, bound response bytes/time, reject redirects rather than forwarding bearer credentials, validate response shapes/order/cursors and withdraw cached labels on denied reads. No GET/login provisions accounts, grants business permission, edits configuration or publishes stores. Policy text is not fetched. The backend remains authoritative for current ownership/membership.

HTTPS is required except explicit debug-only literal loopback. Android debug network policy allows only localhost/127.0.0.1 cleartext; release denies it. Emulator `adb reverse` preserves the same loopback issuer without publishing Docker services or allowing LAN cleartext. iOS has no ATS exception: use a trusted HTTPS identity/API deployment for native iOS validation.

## Consequences and gates

Tests inject identity/storage/transport boundaries; real HTTP tests cover redirect/size behavior. An Android integration harness owns a named disposable AVD, generated realm/schema/identities and exact fixture client, supporting Windows development and dedicated Linux/KVM CI. Passwords travel only through scoped environment and Chrome CDP DOM fills, never command arguments or logs. The standard live suite explicitly skips the opt-in native case; the dedicated native job executes it and checks platform storage first. Android builds and unsigned macOS iOS compilation/storage checks are separate jobs. None substitutes for physical-device validation.

Before production: verified application/domain identifiers and claimed HTTPS links, exact release callbacks, signed platform builds, supported OS/device/browser testing, TLS, token/session/back-channel policy, privacy retention, branded release assets and store distribution review. No real mobile-client enablement or release is implied by a compile/test-only result.

## Validation follow-up — 2026-12-09

Validation addendum, 2026-12-09: the real Android fixture also runs on a disposable Linux/KVM CI runner through a commit-pinned [Android Emulator Runner](https://github.com/ReactiveCircus/android-emulator-runner). It accepts only the named API 35 Google APIs AVD and keeps Docker/API/identity/CDP traffic on loopback. The driver prepares test Chrome without an account, removes forwards/debug flags, and emits fixed phase labels only. A separate job-owned iOS simulator runs real platform storage with fake identity/API boundaries; that result must never be described as native iOS browser/Keycloak evidence. Successful compilation or a storage-only result does not authorize full mobile activation.

Hosted evidence on 2026-12-09 verified the Android native flow and Android/iOS platform storage. Follow-up on 2026-12-11 verified real iOS system-browser login, private detail/pagination, OS process restoration, provider logout and signed-out relaunch on `64dfdd2`; see ADR 0011 and implementation status for observed runs and failed attempts. The real mobile client stays disabled pending exact development activation review; physical-device and release gates remain open.

## References

- [Flutter installation](https://docs.flutter.dev/install/manual)
- [Flutter AppAuth](https://pub.dev/packages/flutter_appauth)
- [Flutter secure storage](https://pub.dev/packages/flutter_secure_storage)
