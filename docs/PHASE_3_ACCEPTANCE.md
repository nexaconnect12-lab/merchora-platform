# Phase 3 · Photo Studio acceptance and closeout

**Closed for private Seller web development on 2026-12-25.** The owner approved closure conditional on passing the pinned checks, including Android emulator Chrome. No owner closeout remains for this boundary.

## Slice 11 exit evidence

Application [13f2071](https://github.com/nexaconnect12-lab/merchora-platform/commit/13f2071539b4bdde6f36b2c373c051f6ab270e82) includes slices 1–10. Slice 11 changes the validation harness and documentation only.

- Release build passed without warnings or errors. EF reported no pending model changes. Final regression passed 661 .NET tests with 513 opt-in skips, 109 Seller tests, type generation, TypeScript and both 390 px Chromium editor and Gallery workflows. One intervening WebP recovery failure did not reproduce in the full rerun or four focused runs across three formats. Its cause remains unconfirmed.
- The production Next build passed the live Seller test with local Keycloak, gateway, API, PostgreSQL and temporary private object storage before and after the persistent stack restart. The browser verified original byte equality, no-store retrieval and identical retry. Updated stale Gallery selectors include both new photo filters.
- Android 17 emulator Chrome 145 used a generated account and disposable realm on loopback. No Chrome warning bypass or trust-store change was needed. The 800 px synthetic pouch exercised framing controls, a 640 × 640 WebP at quality 76, renewed review after changes, rotation, 4:5 crop, solid and transparent backgrounds and four enhancement controls. An undersized 600 px fixture could not use the compact preset. The second version decoded as a 400 × 320 PNG with both transparent and visible pixels.
- Compared and approved v2. Cancelled restoration, checked fresh confirmation and restored v1 as v3. Before and after restarting the fixture Seller web process, v3 matched v1 by SHA-256, v2 remained approved and v3 awaited approval. Restored plus earlier-approval filters returned one draft. The private thumbnail decoded at 160 px. Anonymous version and thumbnail reads returned no bytes. History, capture selection and batch review retained three versions, one Ready draft and zero latest approvals. Android completion is required by the opted-in live test, which passed in 3 min 18 s. Temporary storage and added ADB mappings were removed.
- Separately restarted the existing isolated PostgreSQL and MinIO containers with volumes retained, API and Seller web. Before and after fingerprints matched for 17 drafts, 199 facts, 239 evidence records, 13 original bindings, seven angles, eight versions and one approval. Zero digest mismatches. No new versions were written to that store. Applied the trigger privilege restriction migration only to this isolated database. Renewed the expired localhost TLS leaf under the existing development CA with unchanged public key. Native trust marker review remains separate.

## Slice 11 reproduction

Use an isolated Android Studio test emulator named `emulator-5554` with Chrome open, no personal sessions, free reverse port 8080 and the usual local live-test prerequisites. Only use the generated fixture on a dedicated test device. Run in PowerShell from the repository root with the current production Seller build and live .NET artifacts. Omit `-NoBuild` to rebuild with development hosts stopped.

```powershell
$port = adb -s emulator-5554 forward tcp:0 localabstract:chrome_devtools_remote
if ($LASTEXITCODE -or $port -notmatch '^\d+$') { throw 'Android Chrome unavailable' }
try {
    $env:WEB_TEST_ANDROID_PORT = $port
    ./scripts/test-studio-originals.ps1 -NoBuild
} finally {
    Remove-Item Env:WEB_TEST_ANDROID_PORT
    adb -s emulator-5554 forward --remove "tcp:$port"
}
```

Desktop Chromium creates the synthetic eight-field draft, capture and original. Android Chrome signs in independently through the disposable integration realm. The driver uses temporary reverse ports without replacing existing mappings. It checks the photo workflow and Gallery, restarts only the fixture Next process with the same private session store, then repeats authenticated reads. The test requires the Android completion signal when opted in. Allow several minutes for separate API rate windows. After forced termination inspect ADB mappings and remove only those created for this test.

For a separate persistent fixture run `psql -X -qAt -v tenant=<tenant> -v store=<store> -v draft=<draft> -v head=<baseline-number> -f scripts/photo-acceptance.sql` before and after restarting its services with volumes retained. Require identical nonempty counts and fingerprints for each expected group and zero invalid digests. The query hashes PostgreSQL rows including stored version bytes. Original and angle rows cover object bindings only. Check private media retrieval separately.

## Historical Slice 7 acceptance ledger

Application candidate [1cf9b1a](https://github.com/nexaconnect12-lab/merchora-platform/commit/1cf9b1a8cf7533af5eff944d84699ab6628ce504) ran against local Keycloak, Seller web, TLS gateway, .NET API, isolated PostgreSQL and private object storage. Android emulator Chrome 145 used the real Seller sign-in and web UI at 411 CSS pixels. The additive PhotoApprovals migration was applied to the isolated Phase 2 test database only.

| Slice and introduction | Observed on the synthetic Canvas pouch (Gallery sample) |
| --- | --- |
| 1 · d6050d7 · Private history | Opened five existing versions, selected the private original and read saved images. After restart, responses had no-store caching and an anonymous request returned a denial with zero bytes. |
| 2 · 3af173b · Formatting | Chose 4:5, rotated right, set the longest edge to 400 and decoded the saved 400 × 320 PNG. JPEG and WebP coverage comes from prior tests. |
| 3 · 5aaa4d6 · Isolation | Checked the preview corner against solid #123456, switched to transparency and verified the saved PNG contained both transparent and visible pixels. |
| 4 · 5b801c7 · Enhancement | Compared before and after. Version 6 stored brightness 12, contrast 10, saturation 8 and sharpening 25 with the crop and mask. |
| 5 · 569f559 · Approval | Compared 6 with 5, verified the action required confirmation and approved 6. The stored approval digest matched the encoded image. |
| 6 · 1cf9b1a · Recovery | Cancelled restoration, confirmed the checkbox reset, then restored 5 as 7. The encoded SHA-256 hashes matched. Version 6 stayed approved and 7 remained unapproved. |

After restarting the API and Seller web, the read-only verification passed again. The database fingerprints matched before and after for 17 drafts, 199 fact rows, 239 evidence records, 13 original bindings, seven angles and all six pre-existing version records across drafts. These are database checks, not a fresh download of every object. The isolated store retains versions 6 and 7 and the approval of 6.

The API release build passed with zero warnings. All 657 non-live .NET tests, 100 Seller tests and the isolated Chromium editor workflow passed. Revocation, cross-scope denial and replay have backend coverage. Interrupted-response recovery used simulated browser responses. No live outage or physical device test was performed.

## Reproduce on an isolated emulator

Use a local test stack with migrations through PhotoApprovals, an authenticated Android Chrome tab open to the exact synthetic draft's Photo Studio URL, and a temporary ADB forward to chrome_devtools_remote. Keep the debug connection local. From apps/seller-web run the following with the forwarded port, complete URL and original highest version number. The test assumes a private original with the same plain backdrop as this sample, two free version slots and approval rights.

```text
node tests/photo-acceptance.mjs <stage> <port> "<photo-page-url>" <original-head>
```

Run **edit**, **approve**, **restore**, then **verify** with the same original head. The first three stages permanently append test data. Review the current history after any interruption before continuing. Only **verify** is read-only. For the existing fixture use **verify** with original head 5. Remove the temporary forward when finished. The runner contains no account credentials. Run `node tests/cutout-browser.mjs` separately for controlled retry coverage.

## Slice 8 evidence

Synthetic tests cover low contrast, shadows, edge contact, a separate watermark, interior lettering, a one-pixel detail, outward rounding, rotation and all crop presets. Analysis leaves the source bytes unchanged. The 390 px Chromium test verifies manual overrides, padding, hidden guides, clipping warnings, empty mask rejection and renewed confirmation after edits. Type checking and all 107 Seller tests passed.

The outline is an estimate from a preview up to 1,024 px. Tiny or background-colored details may escape detection. The detail check is a client-side review aid, separate from persisted seller approval. See Slice 11 above.

## Slice 9 evidence

Seller tests verify exact aspect ratios, centering within the current frame, undersized input rejection and quality bounds. The mobile-width Chromium fixture verifies portrait selection, compression review, save metadata and private thumbnail URLs. API tests render all five sizes from a synthetic private original, verify the 5 MB ceiling, unchanged source bytes, quality-dependent encoding and replay conflicts. Thumbnail tests cover proportional scaling, small sources, transparency, white fill, no original reads, no-store responses, tenant/store isolation and permission loss.

The presets are generic dimensions. No external channel compatibility or export is claimed. See Slice 11 above.

## Slice 10 evidence

Scoped API tests exercise mixed drafts across pages, combined filtering, an earlier approval followed by isolation and restoration, unchanged confirmed facts and readiness, read-only batch refresh and identical draft IDs across stores. Run `node tests/photo-gallery-browser.mjs` from Seller web for the 390 px synthetic browser check. It covers latest and previous versions, capture access, unavailable photos, retry, combined filtering and refreshed approval status in batch review.

Slice 11 verified the Gallery on the live emulator after restart. The exit checks require that the restored copy remains unapproved, that its predecessor retains approval and that switching to the stored capture leaves the version list unchanged.

## Fixed closeout sequence

| Slice | Remaining scope | Required exit evidence |
| --- | --- | --- |
| 8 · Guided framing and product protection · complete | Local crop suggestions, manual overrides and review of risky edits. | See Slice 8 evidence above. |
| 9 · Output sizes and thumbnails · complete | Five size presets, JPEG/WebP quality and private version thumbnails. | See Slice 9 evidence above. |
| 10 · Gallery integration · complete | Private previews, version history, processing and approval filters, refreshed batch review. | See Slice 10 evidence above. |
| 11 · Exit validation and owner decision · complete | Pinned regression, live services, emulator and restart. | Passed under the owner-approved private development boundary above. |

One synthetic product cannot establish product fidelity across a catalog. Current edge segmentation works best with plain backgrounds. Manual adjustments can materially change color, and the private approval checkbox cannot guarantee accuracy. Review every result against its original.

Physical-device release, external AI provider activation, lifestyle generation, promotional assets and video remain separate. Publication belongs to Phase 4 and export history to Phase 5. No automatic phase transition follows this review.
