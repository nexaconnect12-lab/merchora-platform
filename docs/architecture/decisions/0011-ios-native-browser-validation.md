# ADR 0011: Disposable iOS system-browser validation

Status: accepted for test infrastructure; execution evidence is recorded separately.

## Decision

Exercise the production Flutter entry point with a separate simulator-only Xcode UI-test target and shared `NativeBrowser` scheme. XCTest interacts with the actual AppAuth system-browser login, secure password field, callback, private store list/detail/pagination, OS process termination/relaunch, and token-free provider-confirmed logout. The production archive scheme and authentication implementation are unchanged.

Run only on a disposable macOS CI runner. Clone a compatible available iPhone simulator and remove only that UUID afterwards. Generate a short-lived private CA and localhost leaf, with TLS 1.2 minimum, and add the CA only to that simulator's trust store. Never change host trust, app ATS policy, Dart certificate validation, global environment or production TLS configuration. Probe that an untrusted connection fails and an explicitly trusted connection succeeds before the native test.

Use checksum-verified Keycloak 26.4.7 with Java 21, an isolated development database, loopback bindings, and a generated realm/user/password. Enable only the disposable realm's public Seller mobile client with exact development callback/logout and S256. Proxy HTTPS to that job-owned Keycloak; no main development realm, database, user or app client is changed.

The HTTPS API is an explicit **synthetic read-only fixture**, with 21 deterministic unpublished stores. It verifies real Keycloak RS256 access-token signatures, issuer, subject, client, API audience and expiry. It exposes no commands. This proves iOS HTTPS/token interoperability and production UI behavior; it does **not** independently prove backend ownership, tenant isolation or database behavior. Existing real backend/Android live tests provide those separate checks.

Build without credential environment. Pass the generated password only to the test runner with Xcode's `TEST_RUNNER_` environment forwarding, then type it only into the provider's secure field. No password/token belongs in Dart defines, command arguments, app configuration or output. Suppress raw Xcode/provider/UI diagnostics and report fixed phases only; do not upload result bundles, screenshots or credentials. Delete the generated realm, owned identity process, simulator and ignored temporary certificates/results on exit. Hosted-runner disposal is the final interruption boundary.

The local protocol preflight creates a separate loopback Docker container, validates strict TLS, real PKCE/code exchange, signed reads, invalid-token/write denial and provider logout, then removes its own resources. It is infrastructure evidence, never a substitute for executing the iOS browser.

Compile before booting the simulator and starting the job's bounded identity JVM, using a generated and strictly validated planned realm name for public build configuration. Recheck HTTPS discovery immediately before native execution. Diagnostic counters may compare only generated fixture form values in memory and classify exact code/state redirects and public PKCE token exchanges; never serialize those values or response bodies. This separates discovery, form submission, callback and token failures while limiting compiler/runtime resource overlap.

Before simulator boot, warm the real provider's anonymous login page directly through the owned loopback backend and require its actual form. No credential/code exchange occurs during warmup, and it is excluded from native authorization counters. The HTTPS proxy uses fresh upstream connections with bounded timeouts and removes response hop-by-hop framing headers. Only predefined transport/resource error categories may be reported; raw provider output remains suppressed.

Warmup also fetches a bounded set of same-origin stylesheet/script/link resources before native rendering. XCTest scrolls editable fields above the keyboard/accessory area, targets their text area rather than visibility controls, verifies the fixture username and keeps the password field secure. Input diagnostics report flags only. The stock provider form and native keyboard remain in use; no credentials are prefilled into HTML or application configuration.

Initial readiness may make at most three native viewport swipes on the hittable browser surface to expose offscreen/lazy accessibility fields. This does not reload authorization or submit the form. Failure diagnostics report only label counts and fixed public-label/error flags; never export page text.

## Consequences

During callback handoff, decline only a password-save alert's `Not Now` action or confirm `Open` on a Merchora-named alert through the surviving app's alert mirror. Report fixed prompt flags only. Synchronize on the app's completed authenticated or enabled signed-out UI before reactivation, avoiding Safari's disposed remote accessibility process. Target the enabled/hittable logout button's measured screen point through the surviving app. Flutter text queries tolerate accessibility roles and private rows use their actual button role. Native UI operations have bounded deadlines that include slow hosted alert transitions.

Require exactly one native authorization and token exchange across process termination/relaunch, so silent browser reauthentication cannot stand in for Keychain restoration. Provider logout requires the actual confirmation POST, successful custom callback, local deletion and signed-out process relaunch. Keep these assertions separate from protocol-preflight and storage-only results.

Physical-device behavior, production certificate/domain/claimed-link registration, signing/distribution, and release security remain separate gates. Keep the real mobile client disabled until the required native result and exact development activation have been reviewed. Compilation, fixtures or queued CI do not establish a passing runtime result.

Observed 2026-12-11: the complete gate passed on `64dfdd2` and in both independent `a0e41f1` native jobs, exercising two and three viewport gestures respectively, all final runner assertions and cleanup. All six PR workflow jobs passed on `a0e41f1`. See implementation status for native job links, earlier failures and targeted environment-retry evidence. This result advances simulator interoperability evidence only.

## References

- [Xcode environment variable reference](https://developer.apple.com/documentation/xcode/environment-variable-reference)
- [Xcode 13 release notes: test-runner environment forwarding](https://developer.apple.com/documentation/Xcode-Release-Notes/xcode-13-release-notes)
- [Dart default security context](https://api.dart.dev/dart-io/SecurityContext/defaultContext.html)
- [Keycloak 26.4.7 release](https://github.com/keycloak/keycloak/releases/tag/26.4.7)
