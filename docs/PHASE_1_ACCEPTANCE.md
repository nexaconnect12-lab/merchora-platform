# Phase 1 consolidated Seller acceptance

The owner approved the [fixed boundary](PHASE_1_EXIT_REVIEW.md) on 2026-12-18 and directed P1-C3 closeout on 2026-12-21. All three milestones are complete.

## Source and observed results

The selected acceptance source is `a192992ba77950665fa2e1eae08b0683091a8199`, [Foundation CI run 50204747601](https://github.com/nexaconnect12-lab/merchora-platform/actions/runs/50204747601). It contains the reviewed Seller development foundation before the separately requested candidate broker. Results below are observed workflow/job summaries, not fresh local native tests or physical-device evidence.

| Required Seller job | Observed result | Meaning / remaining gate |
| --- | --- | --- |
| [build-test](https://github.com/nexaconnect12-lab/merchora-platform/actions/runs/50204747601/job/154857116758) | Passed | Release .NET, deterministic tests, EF consistency, web checks/tests/builds and configured dependency checks. |
| [live-security](https://github.com/nexaconnect12-lab/merchora-platform/actions/runs/50204747601/job/154857159389) | Passed | Owned real-backend authorization and Seller web integration gate. |
| [seller-mobile-android](https://github.com/nexaconnect12-lab/merchora-platform/actions/runs/50204747601/job/154857184458) | Passed | Flutter format/analyze/unit checks and Android builds. |
| [seller-mobile-ios](https://github.com/nexaconnect12-lab/merchora-platform/actions/runs/50204747601/job/154857115270) | Passed | Unsigned iOS build and actual simulator secure-storage plugin gate. |
| [seller-mobile-native-ios-setup](https://github.com/nexaconnect12-lab/merchora-platform/actions/runs/50204747601/job/154857151333) | Passed | Complete native setup against the owned real backend; successful workflow cleanup. |
| [seller-mobile-native-ios](https://github.com/nexaconnect12-lab/merchora-platform/actions/runs/50204747601/job/154857116228) | Passed targeted retry | The initial pre-login-provider-health/cleanup failure is retained. The observed targeted retry completed successfully, including job cleanup. |
| [seller-mobile-native-android](https://github.com/nexaconnect12-lab/merchora-platform/actions/runs/50204747601/job/154857113573) | Passed targeted retry | Both mandatory native scenarios passed separately, one test each, zero failures/skips; owned stack cleanup succeeded. Initial complete-setup failure and temporary GitHub HTTP 403 retry refusal remain recorded. |

The workflow failed because [verification-admin-mfa](https://github.com/nexaconnect12-lab/merchora-platform/actions/runs/50204747601/job/154857170036) failed at “Exercise PostgreSQL Admin full stack and operational failures” (fixed diagnostic category fixture-operation); it is not a Phase 1 exit criterion under the approved boundary. Its failure is retained as Admin work, not hidden as an all-green workflow. The new candidate broker has an independent Admin job and cannot extend this Seller checklist.

## Fixed acceptance checklist

| Criterion | Required evidence | Executed evidence |
| --- | --- | --- |
| Explicit shared profile/business setup | No profile/business writes on login or GET; deliberate provisioning/onboarding creates one expected owned graph. | live-security and both native setup runs |
| Unpublished stores and dashboard | Exact ownership, slug conflict handling, private discovery and configured-store counts; no publication/verification approval. | live-security and both native setup runs |
| Private settings and conflict recovery | Supported values/bounds, exact replacement revisions, retained stale edits, deliberate keep/discard/retry and no unrelated changes. | build-test, live-security and both native setup runs |
| Authorization and privacy | Foreign tenant/store and revoked membership denial; backend ownership checks; private policies only in authorized editor; no token/credential diagnostics. | live-security and native isolation assertions |
| Web and native sessions | Actual browser PKCE on mobile, secure native restoration, server-held web tokens, explicit logout and signed-out reconstruction. | live-security, seller-mobile-ios and all three native jobs |
| Executed platform effects | Seller web, Android and iOS full-setup/read-only gates with source/run/platform recorded, exact owned database effects and successful cleanup. Simulator/emulator evidence stays distinct from physical devices. | All seven jobs and cleanup evidence below |
| Reproducible closeout | All seven required Seller jobs successful at applicable documented source; no unresolved checklist defect; limitations and deferred work retained; owner accepts the final evidence report. | Pinned run and P1-C3 decision below |

Both native setup runs refer to seller-mobile-native-android and seller-mobile-native-ios-setup. Targeted retries retained the original assertions.

## Executed native evidence

Observed required jobs and their cleanup in the latest attempt summary: Android native [job 154857113573](https://github.com/nexaconnect12-lab/merchora-platform/actions/runs/50204747601/job/154857113573), iOS read-only [job 154857116228](https://github.com/nexaconnect12-lab/merchora-platform/actions/runs/50204747601/job/154857116228), complete iOS setup [job 154857151333](https://github.com/nexaconnect12-lab/merchora-platform/actions/runs/50204747601/job/154857151333). Android logs show two independent one-test passes with zero failures/skips. iOS setup logs explicitly confirm real API/PostgreSQL, isolation, conflict, secure restoration and provider logout. The iOS browser/storage and Android native cleanup steps succeeded. Prior successful jobs are retained for the same source across targeted workflow attempts; this is not a claim that the unrelated Admin job or whole workflow became green.

The full-setup drivers enforce exact owned business-row deltas, ownership/foreign isolation, pending/unpublished state, expected settings/conflict revisions, native secure restoration and signed-out reconstruction before reporting success. See [Android server assertions](../tests/Merchora.Tests/Live/LiveSellerMobileTests.cs), [iOS framework/protocol/SQL gate](../apps/seller-web/tests/run-ios-setup.mjs) and [Seller web setup evidence](IMPLEMENTATION_STATUS.md#phase-1-explicit-seller-web-onboardingstore-setup--2026-12-08). The read-only iOS fixture stays separate from real-backend setup proof.

## P1-C3 decision and handover

On 2026-12-21 the owner directed completion against this report. **Phase 1 Seller development foundation is complete.** No unresolved defect remains against the fixed checklist at the pinned source. The evidence covers the recorded attempts only. Later revisions require their own validation.

| Responsible function | Deferred work |
| --- | --- |
| Identity | Registration, email verification and SMTP, password recovery, Google and Apple sign-in |
| Admin policy, security and operations | Real criteria, operator enrollment, [five operational approvals](deployment/admin-s6-operations.md#operational-decision-record) and separate activation decision. Managed scopes remain disabled. |
| Mobile and release engineering | Physical iPhone and Android testing, claimed links, signing and distribution |
| Seller product | Staff administration, branding, contact details and media |
| Catalog and commercial owners | Separate approval for publication, marketplace and commercial integrations |

**Phase 2 first deliverable** is private Seller product draft capture in Smart Product Studio. Use explicit owner saves and deterministic mocks, preserve confirmed facts and keep paid AI and publication off. Implementation awaits a separate request.
