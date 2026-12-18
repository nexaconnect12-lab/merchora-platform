# Phase 1 consolidated Seller acceptance

Owner approval: 2026-12-18. [Approved boundary and fixed milestones](PHASE_1_EXIT_REVIEW.md). P1-C1 is complete; P1-C2 is in progress; P1-C3 is not complete. Identity readiness, Admin completion and physical-device/signing/release work remain separate. No shared client/database activation or publication is authorized.

## Source and observed results

The selected initial source is `a192992ba77950665fa2e1eae08b0683091a8199`, [Foundation CI run 50204747601](https://github.com/nexaconnect12-lab/merchora-platform/actions/runs/50204747601). It contains the reviewed Seller development foundation before the separately requested candidate broker. Results below are observed workflow/job summaries, not fresh local native tests or physical-device evidence.

| Required Seller job | Observed result | Meaning / remaining gate |
| --- | --- | --- |
| build-test | Passed | Release .NET, deterministic tests, EF consistency, web checks/tests/builds and configured dependency checks. |
| live-security | Passed | Owned real-backend authorization and Seller web integration gate. |
| seller-mobile-android | Passed | Flutter format/analyze/unit checks and Android builds. |
| seller-mobile-ios | Passed | Unsigned iOS build and actual simulator secure-storage plugin gate. |
| seller-mobile-native-ios-setup | Passed | Complete native setup against the owned real backend; successful workflow cleanup. |
| seller-mobile-native-ios | Passed targeted retry | The initial pre-login-provider-health/cleanup failure is retained. The observed targeted retry completed successfully, including job cleanup. |
| seller-mobile-native-android | Initial failure; targeted retry running | Read-only scenario passed initially, but complete setup failed with only browser-connected diagnostics. GitHub initially refused a simultaneous rerun with HTTP 403 while iOS was running. After iOS succeeded, the Android rerun request returned HTTP 201. No Android setup retry pass is claimed yet. |

The Admin verification job failed separately; it is not a Phase 1 exit criterion under the approved boundary. Its failure is retained as Admin work, not hidden as an all-green workflow. The new candidate broker has an independent Admin job and cannot extend this Seller checklist.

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

Do not add a candidate broker, source worker, social provider, staff feature or real Admin activation requirement to this checklist. Fix only defects against this approved scope. Until the failed/pending native results are resolved, Phase 1 remains open. A passing subset, a cancelled job or an unavailable platform is not consolidated acceptance.

## Next action

Collect the Android retry result; the targeted iOS retry has passed. If failure repeats, use bounded sanitized diagnostics to identify and fix the required Seller defect, rerun the affected gate and preserve the exact source/evidence relationship. Record subsequent commit/run results here. No physical iPhone or production-readiness claim follows from this report.
