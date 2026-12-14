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
