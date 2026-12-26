# iOS development and deployment

The Seller Flutter application is in `apps/seller-mobile`. It uses system-browser PKCE and platform Keychain storage, with explicit account/business/unpublished-store setup and revision-checked private settings. Follow the [Seller mobile runbook](seller-mobile-local.md) for the pinned toolchain and scoped development HTTPS profile.

macOS CI keeps three gates separate: unsigned application compilation plus real Keychain storage, the production read-only browser/process-relaunch/logout flow with a synthetic API, and complete setup against disposable real Keycloak/PostgreSQL/API/YARP. The setup gate builds a dedicated integration entrypoint, gives XCTest ownership of application launch/browser prompts and observes Flutter's framework completion result through a bounded loopback test-control channel before independent SQL/protocol assertions. Executed evidence and failed attempts are in [implementation status](../IMPLEMENTATION_STATUS.md); adding the gate is not a runtime pass.

Use only job-owned simulators and simulator-scoped CA trust. Do not install host-wide trust or use shared business data for fixture tests. No physical iPhone test has been performed. Owned-device testing, claimed links, signing, TestFlight/App Store and production TLS/release remain separately reviewed work; verification approval and publication are not enabled.

Complete native setup against the real isolated backend passed on `081005e` on 2026-12-14, including actual Flutter framework completion, protocol counts, independent SQL ownership/effect checks and cleanup. See implementation status for the job link, separate read-only evidence and failed attempts. Phase 1 remains open for separately authorized work.

Phase 9 also covers Customer in `apps/customer-mobile`. Use the [device checklist](../testing/release-devices.md) for both apps. The Customer identity profile only supports generated debug fixtures. The storage test needs no network account. Simulator CI cannot satisfy the iPhone gate.
