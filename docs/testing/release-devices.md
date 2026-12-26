# Private device acceptance

Use a dedicated empty lab installation under the device owner's permission. Record the source commit, build digest, platform, OS version, model, device class and tester role. Omit device identifiers, account details, raw logs and tokens. Stop if an existing app or vault contains user data. Seller storage tests delete their own session.

1. On the attached host run `flutter devices`. On macOS check Xcode, development signing and pairing for the assigned iPhone. Confirm a physical target rather than an emulator or simulator.
2. In each of `apps/seller-mobile` and `apps/customer-mobile` run `flutter pub get`, `flutter analyze`, `flutter test` and `flutter test integration_test/platform_storage_test.dart -d <assigned-device>`. Select exactly one authorized device. No upload, distribution, global trust change or release key is necessary.
3. For a separately configured isolated build, exercise browser sign-in and cancellation, background and resume, network loss, cold restart, expiration and logout. Check another account cannot restore the session. Verify no private data in diagnostics or app switcher previews. Record any unavailable scenario as blocked.
4. Verify Seller setup and private store settings. For Seller web on mobile separately test permission denial, retry, camera focus, gallery cancellation, orientation and offline recovery. For Customer verify catalog, stock change, duplicate-safe checkout and tracking. The emulator's localhost routes cannot be assumed to work on phones.
5. Remove only authorized fixture installations and mappings. Verify server session cleanup, test record disposal and lack of lingering trust changes. A debug vault pass covers storage only. Require a repeat on the eventual signed candidate for release.
