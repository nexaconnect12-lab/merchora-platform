# Private device acceptance

## Phase 9 · P9-C2 preparation

**Deferred.** No phone, emulator, installation, upload or test account is needed for preparation. P9-C1 signing, role assignments and closeout remain pending. The release decision stays HOLD.

Run `node scripts/release/devices.mjs` from the repository root with the frozen Git commit available locally. This reads the accepted app definitions at `554d08f660f87fc21378e7b08fadaeeb41ad2ea2`, checks development identifiers, callback schemes and platform settings, and fingerprints each vault test. It writes only the generated blank template at `.artifacts/devices/<revision>/template.json`. All four rows start deferred. A new candidate requires a fresh source review and a regenerated packet.

| Pair | Storage | Native workflow |
| --- | --- | --- |
| Seller on iPhone, iOS 16+ | Keychain | Seller setup, private store settings, restart persistence |
| Seller on Android 10+ | Keystore | Seller setup, private store settings, restart persistence |
| Customer on iPhone, iOS 16+ | Keychain | Private catalog, stock change, duplicate-safe checkout, tracking |
| Customer on Android 10+ | Keystore | Private catalog, stock change, duplicate-safe checkout, tracking |

## Future authorized run

Start only after P9-C1 closeout, explicit device-owner authorization and assignment of dedicated empty hardware. Verify the signed candidate manifest independently. Confirm signatures, build IDs, callback schemes, private HTTPS routes and trusted staging certificates before installation. Use synthetic data with simulated commerce. Never bypass trust warnings, enroll a personal account or enable external services. Stop on preexisting app data, a wrong identity, unexpected disclosure or live effects.

1. Copy the template to `results.json` in the same ignored directory. Preserve the preparation header including HOLD and hardwareAuthorized false. It records the state at preparation. Keep actual authorization and tester signoff separately in approved private storage. Enter only model family, OS version, role `mobile-qa`, UTC timestamp ending in Z, physical boolean, timings, signed build SHA-256 and check outcomes. Exclude device identifiers, screenshots, participant identities, credentials, tokens and logs.
2. Create `build-pins.json` independently from the verified signed manifest. Use keys `seller-ios`, `seller-android`, `customer-ios`, `customer-android`, each mapped to the distinct lowercase 64-character SHA-256 of its signed artifact. Never derive expected values from the worksheet.
3. On dedicated hardware validate empty vault, session replacement and deletion. Confirm sign-in returns to the correct app, cancellation leaves no session, and another app or user cannot recover it. Exercise permission denial and retry, backgrounding, network loss, cold restart, expiry, logout, diagnostics and switcher privacy. Run the native workflow above. For a permission the app never requests, verify the workflow remains usable with permission denied. Mark unavailable checks blocked.
4. Measure cold launch from starting a terminated process to the first usable screen and screen response from an action to the usable destination. Enter milliseconds. Use the slowest observed value for repeated trials. Limits are 3,000 ms and 1,000 ms respectively for every pairing. Keep Seller web camera focus, gallery cancellation, orientation and offline recovery separate from native evidence.
5. Revoke test sessions, dispose of generated records and remove only authorized installations and mappings. Verify trust settings remain unchanged. Record pass, fail, blocked or deferred for every check. Mark blockersRetested pass only with no outstanding blockers and successful retests of any fixes.
6. Run `node scripts/release/devices.mjs --check`. Exit 2 indicates gaps. Missing or malformed files fail validation. Zero means structurally complete only. A worksheet cannot establish physical provenance or authorize release. Require signed QA results and owner review before closing P9-C2.

## Optional storage diagnostics after authorization

Use a separate empty fixture installation for Flutter integration tests. From each mobile app directory with cached dependencies, run `flutter test --no-pub integration_test/platform_storage_test.dart -d <assigned-device>` on the approved host. Use the assigned Mac with Xcode for iPhone. The tests can clear their own sessions. Never replace the signed candidate with a diagnostic build during acceptance. A debug result cannot substitute for a signed build result.
