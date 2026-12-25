# Phase 2 Smart Product Studio acceptance and finish plan

## Slice 23 decision on 2026-12-23

**Phase 2 is closed for private Seller web development.** The owner explicitly approved this boundary and closure conditional on the pinned checks passing. The checks passed. Deterministic local recognition and synthetic references satisfy this development milestone. No further owner decision is pending for this boundary. Production or provider activation, public listings and a Phase 3 start were outside the decision.

The [application candidate](https://github.com/nexaconnect12-lab/merchora-platform/commit/ecf60b6d9ec2cc2a2486744c9e17ea707c3a7f95) includes Slices 1–22. Slice 23 changes the runner and documentation only. The [ledger](#acceptance-ledger) maps the introduction commits to cumulative coverage. Slice 10 retains partial physical-device evidence.

### Exit evidence

Run completed at 2026-12-23 02:37 UTC on Windows with .NET SDK 10.0.400 and Node 24.19.0. SHA-256 of the executed PowerShell file was `A7BFBAC70AD8EF435781E19C59EEB52040EF2C207653C044DE39EB767E57DBA7`. Git checkout line endings can affect this file digest.

| Gate | Pinned result |
| --- | --- |
| Revision | Source and test inputs matched before and after. A negative run against the preceding Slice 21 revision was rejected before build. |
| Backend | Release solution built. All 650 non-live cases passed, including 1 draft, 4 originals and sync, 5 Gallery, 3 structured fact, 2 SKU and 5 GTIN cases. EF found no pending model changes. |
| Seller | Type check, 93 Node tests, persistent-profile offline Chromium and production Next build passed. |
| Integrated Seller | One fresh live TRX passed with generated Keycloak sign-in, production Chromium workflow, disposable PostgreSQL and temporary private MinIO. The live harness completed cleanup and the owning script verified container removal. No shared schema rollout. |
| Disabled integrations | Mock-only API provider registrations, zero-cost fixture behavior, restricted Seller transport and local review request checks passed. The live test rejected publication input and asserted unpublished stores. Paid AI, publication and managed scopes stay disabled. |

To repeat on the closeout checkout, use the prerequisites under [reproducible acceptance](#reproducible-acceptance) and run from the root.

```powershell
./scripts/test-studio-acceptance.ps1 -CandidateRevision ecf60b6d9ec2cc2a2486744c9e17ea707c3a7f95
```

The pinned mode requires an ancestor commit and unchanged tracked and untracked implementation inputs. It excludes docs and the separately hashed runner. It writes a local `exit.json` only on success alongside the ignored regression reports. Keep private reports out of Git. A passing run cannot grant approval.

### Remaining work by boundary

- **Device and native clients.** Existing Android emulator evidence and synthetic browser streams cannot verify physical focus, orientation, real labels, background recovery or mobile storage pressure. Repeat the [phone matrix](modules/product-studio.md#phone-acceptance) on iPhone Safari and Android Chrome. Native Seller Studio and standalone clients remain separate.
- **Recognition and verification.** English OCR, restricted QR payloads, two synthetic references and simple quality heuristics bound the results. Multimodal accuracy, authorized manufacturer sources and independent verification of identity or seller claims remain unproven. The mock tracks session usage, cache and retry outcomes. Production cost controls, durable provider retry history and real provider configuration need separate review and authorization.
- **Operations and release.** Offline recovery needs the original browser profile and passphrase. Verify retention and cleanup for expired blocks, pending deliveries, replaced originals and evidence before rollout. Shared migrations, backup recovery, hosted CI, signing, deployment, identity and Admin operational approvals remain separate.
- **Later roadmap.** Phase 3 covers product-preserving photo processing and version review. Phase 4 owns variants, pricing and publication approval. Phase 5 owns export history. Gallery statuses for these workflows remain deferred. No phase transition is automatic.

## Historical slice updates

### Slice 22 update on 2026-12-23

[Gallery workflow and recovery](modules/product-studio.md#gallery-workflow-and-recovery) passed 650 non-live .NET tests, 93 Seller web tests, type checks, production build, offline Chromium and one live Seller flow. Tests cover combined filters before paging, scoped read-only review, failed delivery, exact retries, stale revisions, revoked access and recognition recovery without seller confirmation. Live Chromium verified combined filters and a saved no-match result with a retry option. EF reported no pending model changes. No shared migration was applied. Slice 23 subsequently completed the pinned exit run and owner decision.

## Slice 21 update on 2026-12-23

[Extended specifications and evidence history](modules/product-studio.md#extended-specifications-and-evidence-history) passed 649 non-live .NET tests, 93 Seller tests, type checks, production build, offline Chromium and one isolated live Seller flow. Tests cover typed values, category transitions, missing claim evidence, OCR, barcode, mock reference attribution, stale saves, confirmation and clearing. Live Chromium verified measurements and evidence after reload. Disposable PostgreSQL rejected history deletion. EF reported no pending model changes. Next is Slice 22.

## Slice 20 update on 2026-12-23

[Local QR and recognition](modules/product-studio.md#local-qr-and-recognition) passed 648 non-live .NET tests, 92 Seller tests, type checks, production build, offline Chromium and one isolated live Seller flow. The live test rejects an external QR link, reads a GS1 path, checks the reference cache and requires separate seller selection before staging an unconfirmed category and GTIN. It observed no external requests or writes during this review. Unit tests cover synthetic image and text matches, conflicting and unknown evidence, disabled and failing providers, bounded retries and stale reference choices. Real product accuracy and phone acceptance remain unverified. Next is Slice 21.

## Slice 19 update on 2026-12-22

[Guided capture](modules/product-studio.md#guided-capture-and-photo-editing) passed the consolidated runner with 648 non-live .NET tests, 86 Seller tests, type checks, production build, offline Chromium and one isolated live Seller flow. Generated dark, bright, sharp and blurred patterns exercise warning thresholds. A canvas camera exercises retake, cancellation and track release. The offline test checks undo, invalid and successful batches, order and primary after restart. The live test checks primary and original bytes after reordering without further uploads. API tests check replacement, exact retry, stale edits and reuse of unchanged originals. Real shop, indoor and outdoor photography on phones remains separate. Next is Slice 20.

## Slice 18 update on 2026-12-22

[Resumable sync](modules/product-studio.md#resumable-sync) acceptance covers 648 non-live .NET tests, 86 Seller tests, type checks, production build, offline Chromium and one isolated live Seller flow. Chromium loses the first block reply and the commit reply in turn, reloads the vault after each, resumes at 1 MiB and downloads the second angle byte-for-byte. PostgreSQL checks verify one draft revision, one receipt, two delivered angles and no partial blocks. API tests exercise corrupt bytes, duplicate photos, changed permission, stale revisions, confirmed names, cancellation and lost object-storage replies. Physical-device acceptance remains separate. Next is Slice 19.

## Slice 17 update on 2026-12-22

[Offline quick capture](modules/product-studio.md#offline-quick-capture) passed the Slice 17 exit test in Chromium. The updated runner passed 647 non-live .NET tests, 86 Seller tests, type checks, the production build, a persistent-profile offline test and one isolated live Seller test. The persistent test stopped its fixture server, saved two products with two photos each, restarted Chromium offline and verified ordered recovery, cancellation, discard, quota failure, stale-tab protection, namespace change and erasure. The live test verified authenticated enrollment, offline reload and sign-out locking. Physical devices remain separate. Next is Slice 18. The Slice 16 baseline below remains historical.

## Historical Slice 16 decision on 2026-12-22

**Slice 16 passed for the implemented private Seller web workflows. Phase 2 stays open.** Fourteen slices have automated acceptance for their delivered scope. Slice 10 has partial evidence. An Android emulator cannot establish optical focus or iPhone Safari behavior. The proposed development boundary below needs owner approval before it can define final closeout.

The [roadmap](DEVELOPMENT_ROADMAP.md#phase-2--smart-product-studio) sets the ten capability areas. The [agreement](PROJECT_AGREEMENT.md), especially sections 7–9, sets the broader requirements. A ready draft badge measures identification completeness only. It grants no authority to publish, approve a seller or claim a verified product identity.

## Reproducible acceptance

Tested application source `f6f69a60302f02e4498757d0e45f11d73b82049d` on the feature branch with the new [runner](../scripts/test-studio-acceptance.ps1). No application code changed in Slice 16. From the repository root use PowerShell 7 with .NET 10, Node 24 per the Seller package, installed locked Seller dependencies, Playwright Chromium, Docker and the existing ignored development infrastructure configuration.

```powershell
./scripts/test-studio-acceptance.ps1
```

Run alone because the existing live harness shares build paths and the test results directory. It starts the development dependencies, then uses generated identities, an isolated business database and temporary loopback MinIO. No shared migration or real seller record is required. Keep local reports private. The runner writes regression reports under ignored `.artifacts/studio-acceptance` and checks for one newly generated live TRX. Missing named backend suites, missing Seller suite files, skipped Seller cases, build failures, a missing live pass or storage cleanup failure block success.

| Fresh check | Result |
| --- | --- |
| Release solution build and non-live .NET suite | 647 passed, zero skipped in this filter. Includes 1 draft, 3 original, 4 gallery, 2 SKU and 5 GTIN cases. Other opt-in suites excluded. |
| Seller type check, Node tests and production build | Passed, 83 tests passed. Includes real local decoders on generated inputs. |
| Selected live Seller test | One passed. Chromium, generated Keycloak identity, PostgreSQL, real Seller server and temporary object storage. Owned storage removal verified. |
| Physical phones, native Seller Studio, hosted CI and release signing | No fresh evidence from this run. |

The [browser scenario](../apps/seller-web/tests/live-browser.mjs) and [server assertions](../tests/Merchora.Tests/Live/LiveSellerWebTests.cs) exercise a continuous workflow. [Backend cases](../tests/Merchora.Tests/) and [Seller unit cases](../apps/seller-web/tests/) supplement it. Results are cumulative at the tested revision. The commit column identifies introduction, not separate historical reruns.

## Acceptance ledger

| Slice | Commit | Observed coverage and limits |
| --- | --- | --- |
| 1 Private drafts | 1ced39f | Explicit capture save, deterministic center-pixel suggestion, store isolation, revision and confirmed-name protection. Synthetic preview only. |
| 2 Originals | 5b217ad | JPEG, PNG and WebP validation, immutable binding, scoped retrieval, retry and cleanup. One bound original per draft. |
| 3 Gallery | 4a8ead4 | Private search, paging, 128 px thumbnails, 256 px previews, inaccessible reads denied. |
| 4 Filters | 6914016 | Combined name order, confirmation and preview filters, paging and clearing without losing editor input. |
| 5 Selection | 5c6cacb | Cross-page selection, current permission and revision checks, stale or foreign selections rejected as a whole. Read-only. |
| 6 Structured facts | 57654a8 | Brand, category, model and description edits, confirmation, deliberate replacement and reload. |
| 7 SKUs | 4bd6954 | Independent seller and manufacturer codes, normalized store uniqueness, competing writes and retained duplicate input. |
| 8 GTIN | 1b5f757 | Four lengths, check digits, padded equivalents and scoped uniqueness. No registry lookup. |
| 9 Local scanning | bec23d8 | Generated barcode images, simulated video, cancellation and explicit confirmation. |
| 10 Device acceptance | 223cb44 | **Partial.** Earlier [Android 17 emulator evidence](modules/product-studio.md#phone-acceptance) covers permissions, rotation, gallery and cancellation. Fresh Chromium covers simulated denial and focus fallback. Real labels, optical focus and both physical browsers remain open. |
| 11 Local OCR | 39fa4d8 | Actual local English OCR on synthetic PNG, cancellation, correction and protected destinations. No accuracy claim for real packaging. |
| 12 Suggestions | b3e8f4d | Individual selection, SKU ownership, approval reset and locked facts. |
| 13 Unified review | a9287cd | Combine label and scan, keep or choose values, reject unresolved application, cancel and reopen. |
| 14 Readiness | 22d02f0 | Advisory missing facts, validation, duplicate and pending confirmation warnings. Review marker resets after edits. |
| 15 Gallery readiness | f6f69a6 | Server filtering before count and paging, mixed batch counts, scoped missing-field summaries, unchanged stored facts and revisions. |
| 16 Consolidated review | 15fc3a0 | Reconciled the ten roadmap capabilities, isolated live runner and fixed 17–23 plan. The original baseline remains below for comparison. |
| 17 Quick capture | b6beb2e | Offline persistent Chromium profile, encrypted order and bytes, restart without the server, interrupted storage, stale tabs, workspace change, erase and sign-out. Device eviction and lost passwords can destroy local work. |
| 18 Resumable sync | 52abbc9 | Lost block and commit replies, offset recovery, scoped immutable angles, exact replay, digest rejection and current permission. Uncommitted drafts still need the originating vault. |
| 19 Guided capture | 7772aee | Generated lighting and blur samples, simulated camera and track release, valid and invalid batches, undo, replacement, primary and order after reload. Real-world photography remains a device check. |
| 20 QR and recognition | d58843a | Checked numeric and GS1 QR images, unsafe payload rejection, deterministic image and text matches, agreement, conflict, failure and retry limits. Two demo references only. |
| 21 Specifications and provenance | 45472d1 | Unit and category rules, claims with seller notes, saved changes, correction, confirmation, clearing and immutable PostgreSQL history. Input channels are reported, with no external attestation. |
| 22 Gallery recovery | ecf60b6 | Combined filters, read-only review, saved recognition outcome, delivery retries, revision and permission checks. Stored reflects prior delivery, not a live storage probe. |

## Roadmap reconciliation

| Roadmap capability | Evidence and remaining commitment | Finish slice |
| --- | --- | --- |
| Camera capture | Guided framing, retake, quality hints and multiple angles delivered. Physical checks remain separate. | 17–19 |
| Gallery import | Multiple angles per product and separate-product batch import delivered. | 17–19 |
| Product drafts | Online persistence, immutable originals, scoped local recovery and resumable transfer delivered. | 17–18 |
| OCR | English extraction and reported OCR origin through review and save are supported. | 20–21 |
| Barcode scanning | Supported linear formats and restricted QR identification work. Unknown evidence prompts another label. | 20 |
| AI product recognition | Local mock provider supports exact synthetic image and text references, uncertainty and failure handling. Actual multimodal/provider accuracy remains unproven. | 20 |
| Structured product information | The editor supports 25 fields including name. Evidence and seller confirmation are tracked separately. | 21 |
| Verification and editing | Seller review protects confirmations and supports photo ordering, primary selection, discard and evidence correction. | 19, 21 |
| Persistent Studio Gallery | Capture, transfer, recognition and seller review indicators, filtering and recovery delivered. | 22 |
| Offline and quick capture workflows | Protected offline drafts and quick capture delivered in Slice 17. Explicit resumable sync delivered in Slice 18. | 18 |

## Fixed finish sequence

The seven-slice sequence agreed for private Studio development is complete. The original exit tests below provide traceability.

| Slice | Deliverable | Exit test |
| --- | --- | --- |
| 17 | Seller web offline quick capture. Support a previously authorized store, cached capture UI, protected local drafts, multiple products and photos, manual discard and storage limits. | Disconnect after authenticated setup, capture two products with multiple angles, restart offline, recover in order, cancel one and handle quota failure. No cross-account or cross-store reads. Lock on sign-out and test cleanup. |
| 18 | Explicit resumable sync and private multi-photo bindings. Recheck current authority and revision, preserve originals, deduplicate retries and reconcile uncertain outcomes. | Interrupt a transfer mid-file and after commit, restart and resume without duplicate drafts or assets. Reject corrupted data, revoked access and stale revisions. Preserve recoverable edits and clean up owned partial uploads. |
| 19 | Guided capture and photo editing. Add framing, blur and lighting warnings, retake, batch import, cancel, reorder, replace by new binding and primary choice. | Exercise authorized indoor, outdoor and shop fixtures, including dark and blurred samples. Verify order and primary after reload, unchanged original bytes and reversible edits before save. |
| 20 | Local QR and provider-independent recognition. Use deterministic image, text, categorization, description and reference fixtures. Include provider selection, bounded usage, caching, model, duration, confidence when available, zero mock cost and retry/error metadata. | Test known, conflicting, unknown and failing inputs. Never follow a QR URL automatically. Request another photo or label on uncertainty. No invented specifications, authenticity claims, external calls or paid credentials. |
| 21 | Extended facts and durable provenance. Add subcategory, units, tags, color, size, material, condition, dimensions, weight, category attributes and evidence-backed care, origin and warranty. Separate source history from seller confirmation and unknowns. | Round-trip supported types and provenance across edits and reload, including OCR, barcode, mock suggestions and synthetic references. Reject invalid units and unsupported claims. Confirmed fields survive retries, corrections and new suggestions. |
| 22 | Integrate capture, transfer, recognition and seller-review status into private Gallery. Include retry and completion from saved drafts. | Filter and review across pages, recheck scope and revisions, handle stale selections and failed processing. Confirm no private values leak and batch review performs no writes. |
| 23 | Consolidated exit run and owner decision. Extend this runner and ledger for 17–22. | Pin the candidate revision, pass all applicable automated gates, record exceptions and device evidence separately, verify cleanup and disabled integrations. Record explicit owner acceptance or remaining blockers. No automatic phase transition. |

## Approved development boundary

The owner accepted deterministic recognition contracts and synthetic reference fixtures for private Seller web development. Live AI recognition and independent product verification remain separate. No external data source, paid AI, shared activation or publication is authorized.

- Keep physical iPhone Safari and Android Chrome checks in the device workstream. Repeat the [phone matrix](modules/product-studio.md#phone-acceptance) and real-label OCR, offline recovery and sync checks before device sign-off. Flutter Seller Studio and standalone clients have no acceptance claim here.
- Phase 3 owns professional image processing, enhanced versions and review. Phase 4 owns catalog variants, pricing and publication approval. Phase 5 owns export and history. Add their gallery states only with those workflows. Never display simulated approval, export or publication as real.
- Phase 1 Seller foundation remains closed. Identity, Admin operations, signing and release approvals remain independent. Managed scopes, paid providers and publication stay disabled.
