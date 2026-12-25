# ADR 0016: Native Seller setup validation against the real backend

Accepted 2026-12-14 for the owner's complete native setup validation request. Executed evidence belongs in implementation status; adding this test is not itself a native pass.

## Decision

Add a separate Android native setup scenario beside the existing read-only browser/discovery/storage case. Use the production Flutter widgets, controller, AppAuth, secure-storage plugin and HTTP clients against real Keycloak/PostgreSQL/API/YARP in the existing generated realm/schema fixture. Only the named disposable API 35 emulator is accepted. The existing debug loopback HTTP allowance is fixture transport, not production TLS proof. The iOS browser fixture remains read-only/synthetic and cannot substantiate real setup writes.

The new generated `mobile-setup` identity starts without business records. The browser companion selects only its reviewed discovery/setup fixture identities; credentials remain scoped to process/browser memory and never enter Dart defines or logs. Fixture IDs in defines refer only to an isolated foreign store. The scenario requires one browser credential submission and one provider logout submission, without granting business permissions at sign-in.

Drive explicit account and business submissions, confirm pending verification, exercise a globally conflicting foreign slug without disclosing its store, then create exactly one unpublished owned store. Test real foreign configuration-read and store-create denial from the native HTTP client. Save initial private settings, then use a second authenticated client in test memory to write a newer revision under the same identity. The UI must retain its stale draft, load the comparison, explicitly keep edits using the current revision and separately save. Optional policy clearing is verified by final database values.

Reconstruct the production widget/controller using the actual secure vault and reload saved private settings without another browser login. Confirm provider logout, vault deletion and a fresh signed-out widget/controller. This is native plugin reconstruction, not an Android OS process-kill test or physical-device evidence.

After the device succeeds, independently query the generated schema: exactly one new profile/seller/tenant/tenant membership/store/store membership/configuration, correct issuer/subject ownership, PendingVerification, Unpublished and configuration revision three with exact fixture facts. Foreign membership/configuration stays untouched. The original discovery scenario continues to require unchanged business counts. Fixture cleanup removes realms/schema/hosts even on failure; real realm templates and main business data are untouched.

## Execution and limits

CI runs discovery and setup as separate filtered opt-in cases on the job-owned emulator. Only fixed phase labels reach diagnostics; raw provider/plugin/command output is suppressed. Browser-companion preflight covers both fixture identities plus invalid nonce/scenario denial. Build/unit/CDP preflight results are reported separately from actual native execution.

Native iOS setup against a real backend, physical devices, claimed links, signed distribution and production TLS remain separate gates. No administrator client, verification approval or publication is enabled.

## iOS real-backend extension, 2026-12-14

Keep the original read-only/synthetic browser job as a separate gate. Add a macOS setup job with a fresh PostgreSQL 17 cluster, real EF migrations/API/YARP, generated Keycloak realm, HTTPS loopback proxies and a cloned simulator with scoped CA trust. The shared native Flutter setup test drives application actions; an XCTest helper supplies only provider consent/credentials/logout. Independent SQL postconditions enforce exact graph counts, issuer/subject ownership, pending verification, unpublished state, settings revision/facts and foreign isolation.

The HTTPS fixture has an explicit real-API proxy mode. It delegates token and business authorization to the real API and never synthesizes setup responses. Defaults retain the original synthetic read-only behavior. Passwords stay in scoped process environments/private files, never Dart defines or command arguments. PostgreSQL binds loopback and is stopped before its validated owned artifact directory is removed. Runtime diagnostics allow only fixed phases, booleans and source line numbers. Native execution results are recorded separately from analysis/unit results; physical-device and release gates remain open.

Use a single XCTest-owned native lifecycle for iOS. Build `integration_test/ios_native_setup.dart`, launch that app from XCTest and let the shared Flutter integration test drive its widgets directly, as supported by Flutter's native test binding. Observe `allTestsPassed` after teardown and require exactly one framework result equal to `success`. Missing/skipped/failed tests cannot report success. This avoids a second Flutter CLI build/debug-service attachment competing with XCTest for the same application. No test runner code enters the production entrypoint.

Report fixed phases and the framework result through a separate simulator-trusted HTTPS control listener on loopback port 5544. It never serves `/api`, returns business data, receives authorization headers or substitutes for API/SQL assertions. Bind it to the generated realm and require all 13 phases in order, exactly one final successful test and no invalid reports. Limit payloads to 512 bytes with exact fields and bounded timeouts; reject duplicate/out-of-order/private-field payloads without echoing them. XCTest polls only public status booleans while handling callback prompts and restoring an already-running background app after provider logout. It cannot declare completion without the actual framework report; the Node runner independently checks protocol and database effects. This replaces the failed transient screen-marker observation, preserving its failed runtime evidence.

Await each phase acknowledgement through the integration tester's real-async boundary before advancing the widgets. Do not queue phase telemetry without awaiting it: loss of the first cold-start request invalidates the ordered sequence. Encode JSON explicitly as UTF-8 and bound connection/report deadlines. A report failure fails the test before the next business action; the framework result remains mandatory.

XCTest activates native accessibility during a test-only bootstrap before the shared widget test captures its semantics-handle baseline. Keep framework leak/invariant checks enabled. On failure, classify only known framework messages locally into fixed codes; raw failure details never cross the control channel. A diagnostic prevents a successful final result. This distinguishes a completed flow body from successful framework teardown and independent SQL validation.
