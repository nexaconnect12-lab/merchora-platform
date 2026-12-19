# Phase 1 consolidated Seller acceptance

Owner approval: 2026-12-18. [Approved boundary and fixed milestones](PHASE_1_EXIT_REVIEW.md). P1-C1 and P1-C2 are complete; P1-C3 awaits owner acceptance of this report. Identity readiness, Admin completion and physical-device/signing/release work remain separate. No shared client/database activation or publication is authorized.

## Source and observed results

The selected acceptance source is `a192992ba77950665fa2e1eae08b0683091a8199`, [Foundation CI run 50204747601](https://github.com/nexaconnect12-lab/merchora-platform/actions/runs/50204747601). It contains the reviewed Seller development foundation before the separately requested candidate broker. Results below are observed workflow/job summaries, not fresh local native tests or physical-device evidence.

| Required Seller job | Observed result | Meaning / remaining gate |
| --- | --- | --- |
| build-test | Passed | Release .NET, deterministic tests, EF consistency, web checks/tests/builds and configured dependency checks. |
| live-security | Passed | Owned real-backend authorization and Seller web integration gate. |
| seller-mobile-android | Passed | Flutter format/analyze/unit checks and Android builds. |
| seller-mobile-ios | Passed | Unsigned iOS build and actual simulator secure-storage plugin gate. |
| seller-mobile-native-ios-setup | Passed | Complete native setup against the owned real backend; successful workflow cleanup. |
| seller-mobile-native-ios | Passed targeted retry | The initial pre-login-provider-health/cleanup failure is retained. The observed targeted retry completed successfully, including job cleanup. |
| seller-mobile-native-android | Passed targeted retry | Both mandatory native scenarios passed separately, one test each, zero failures/skips; owned stack cleanup succeeded. Initial complete-setup failure and temporary GitHub HTTP 403 retry refusal remain recorded. |

The Admin verification job failed separately at “Exercise PostgreSQL Admin full stack and operational failures” (fixed diagnostic category fixture-operation); it is not a Phase 1 exit criterion under the approved boundary. Its failure is retained as Admin work, not hidden as an all-green workflow. The new candidate broker has an independent Admin job and cannot extend this Seller checklist.

## Fixed acceptance checklist

| Criterion | Required evidence |
| --- | --- |
| Explicit shared profile/business setup | No profile/business writes on login or GET; deliberate provisioning/onboarding creates one expected owned graph. |
| Unpublished stores and dashboard | Exact ownership, slug conflict handling, private discovery and configured-store counts; no publication/verification approval. |
| Private settings and conflict recovery | Supported values/bounds, exact replacement revisions, retained stale edits, deliberate keep/discard/retry and no unrelated changes. |
| Authorization and privacy | Foreign tenant/store and revoked membership denial; backend ownership checks; private policies only in authorized editor; no token/credential diagnostics. |
| Web and native sessions | Actual browser PKCE on mobile, secure native restoration, server-held web tokens, explicit logout and signed-out reconstruction. |
| Executed platform effects | Seller web, Android and iOS full-setup/read-only gates with source/run/platform recorded, exact owned database effects and successful cleanup. Simulator/emulator evidence stays distinct from physical devices. |
| Reproducible closeout | All seven required Seller jobs successful at applicable documented source; no unresolved checklist defect; limitations and deferred work retained; owner accepts the final evidence report. |

Do not add a candidate broker, source worker, social provider, staff feature or real Admin activation requirement to this checklist. Fix only defects against this approved scope. All seven required Seller jobs are now successful at the pinned acceptance source. Initial failures were resolved through targeted retries without changing assertions or counting failed attempts as passes. P1-C2 is complete; Phase 1 remains open only for the approved P1-C3 evidence acceptance/closeout, not for unrelated Admin, identity or release work.

## Executed native evidence

Observed required jobs and their cleanup in the latest attempt summary: Android native [job 154857113573](https://github.com/nexaconnect12-lab/merchora-platform/actions/runs/50204747601/job/154857113573), iOS read-only [job 154857116228](https://github.com/nexaconnect12-lab/merchora-platform/actions/runs/50204747601/job/154857116228), complete iOS setup [job 154857151333](https://github.com/nexaconnect12-lab/merchora-platform/actions/runs/50204747601/job/154857151333). Android logs show two independent one-test passes with zero failures/skips. iOS setup logs explicitly confirm real API/PostgreSQL, isolation, conflict, secure restoration and provider logout. The iOS browser/storage and Android native cleanup steps succeeded. Prior successful jobs are retained for the same source across targeted workflow attempts; this is not a claim that the unrelated Admin job or whole workflow became green.

The full-setup drivers enforce exact owned business-row deltas, ownership/foreign isolation, pending/unpublished state, expected settings/conflict revisions, native secure restoration and signed-out reconstruction before reporting success. See [Android server assertions](../tests/Merchora.Tests/Live/LiveSellerMobileTests.cs), [iOS framework/protocol/SQL gate](../apps/seller-web/tests/run-ios-setup.mjs) and [Seller web setup evidence](IMPLEMENTATION_STATUS.md#phase-1-explicit-seller-web-onboardingstore-setup--2026-12-08). The read-only iOS fixture stays separate from real-backend setup proof.

## Closeout for owner acceptance

The approved development checklist has executable evidence and no unresolved failure in its seven required jobs at a192992. Accept this report for P1-C3, retain identity/Admin/device/release requirements as separate workstreams, then mark Phase 1 development foundation complete and proceed to a separately requested Phase 2 private Product Studio draft/capture foundation with deterministic mocks. No physical iPhone, signing, distribution, real verification approval, public storefront or production-readiness claim follows.

Later Admin changes have separate local regression evidence; this report deliberately pins the accepted Seller baseline rather than pretending every native gate ran at a later commit. New hosted runs triggered by subsequent commits must be observed independently.
