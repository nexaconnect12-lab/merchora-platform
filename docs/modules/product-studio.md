# Smart Product Studio

## Phase 4 · Private sourcing

Open **Manage sourcing** beside Photo Studio on a saved draft. [Source shops and draft notes](product-sourcing.md) have independent saves and revisions. Sourcing does not change readiness, evidence, photos or approval status.

## Phase 3 · Private photo versions

### Restore an earlier photo

Select an earlier entry in **Version history**, check its image and choose **Restore version**. Confirm the source and new version numbers, tick the checkbox and choose **Confirm restoration**. Cancel or change the selection to clear confirmation. The latest entry cannot be restored until there is a newer version. Each copy uses one of the draft's 50 slots.

Restoration copies the exact encoded image, dimensions and format without reapplying edits. History identifies the source version, new number, draft revision and time. The copy starts unapproved. All prior images and approvals remain in place. The Gallery preview, product facts and readiness stay unchanged.

POST `/versions/restore` requires current scoped editing permission, explicit confirmation, the source number, draft revision, version count and operation UUID. The API locks membership and the draft and checks the stored digest before appending a restore-v1 entry. **Retry restoration** reuses the same request after an uncertain response. If you reload, check for the copy in history before starting another operation. A stale draft or version count requires a fresh review.

### Review and approve a private photo

Choose a saved version in **Version history**. Use **Compare with** to show a second version as a reference. Only the selected version can be approved. After the image loads, check the product details, tick the confirmation and choose **Approve version**. Changing the selection or reference clears confirmation. The approval is permanent for that version. Other approvals remain valid as historical records. New versions start unapproved. Nothing changes the Gallery preview, product facts, readiness or publication state.

Editors can read history. Approving also requires current product approval permission in the same store. History shows the version, draft revision at approval, UTC time and whether you approved it. **Retry approval** repeats the same operation after an uncertain response. Reload history if the draft or version list changes.

Apply `20261224070834_PhotoApprovals` after PhotoEdits before deploying the updated API and Seller web. Include PhotoApprovals in private backups. GET and POST on draft-scoped `/photo-approvals` read and append respectively. Writes lock current memberships and the draft, check the draft revision and version count, verify the stored image digest and bind the approver profile and operation to the exact version. Exact replay requires current permission. Each version permits one approval. PostgreSQL blocks mutation and populated downgrade.

### Enhance a photo

Choose a source and set the crop and optional cutout. Move any slider under **Enhance photo** to see **Before** and **After** with the same framing and background. Brightness offsets channels by up to 50 levels. Contrast changes the distance from mid-gray by up to 50%. Saturation ranges from grayscale (−100) to +50%. Sharpening ranges from 0 to 100 and skips image borders and neighborhoods with transparency.

Adjustments affect all visible source pixels, including any background already baked into the source. A new solid fill is added afterward. Compare the result against the product for accurate color and detail. **Reset enhancements** keeps the crop and cutout. **Create private version** saves the adjusted output and settings without changing earlier versions or the draft. Selecting an enhanced version as a source applies further edits to its saved pixels.

### Isolate a product

Select a photo and leave some backdrop around the product. Under **Isolate product**, choose **Transparent** (PNG or WebP) or **Solid color** and select a color. Choosing transparency switches JPEG to PNG. Pick a corner of the rotated crop that shows the backdrop. Raise tolerance to remove more background or lower it to recover similar product colors. Check the preview against the checkerboard. **Keep original** disables removal. **Create private version** saves a separate result with the settings in history.

The local edge-cutout method samples one output corner and removes pixels connected to any edge through matching neighbors (horizontal or vertical). Each RGB channel must be within tolerance (0–160, default 32). Transparent edges are eligible. A transparent sample matches only transparency. Enclosed details remain. Solid fills composite behind the remaining foreground. Empty results are rejected. This works best on plain backdrops. Shadows, complex scenes, enclosed openings and similar product colors can require a different crop or source. Browser resampling and final server encoding can affect edges. Check the saved version before reusing it.

### Crop, format and save

Save pending draft changes and choose **Open Photo Studio**. Select a private original, saved angle, lower-resolution Gallery preview or earlier version. Drag the crop frame or enter pixel coordinates. Choose a ratio preset or custom dimensions, rotate in quarter turns and set the longest output edge. The preview preserves proportions and limits output to the crop size or 1,024 pixels, whichever is smaller.

**Marketplace output** offers square 1,024 × 1,024, portrait 800 × 1,000, landscape 960 × 720, compact 640 × 640 and grid 256 × 256 px. Each centers an exact-ratio crop inside the current frame. Enlarge or reset the crop if a size is disabled. Check the resulting frame for lost details. These sizes do not guarantee acceptance by any marketplace.

JPEG and WebP accept quality 40–95 with a default of 90. PNG stays lossless. The preview shows the crop before compression. Review the encoded version and actual byte count in history before approval. The maximum encoded size remains 5,000,000 bytes. Changing quality requires another product detail check and a new private save.

History loads private PNG thumbnails on demand through the Seller session. The scoped version thumbnail endpoint verifies current editing access and the saved byte digest before fitting the image within 160 × 160 px without enlargement. Responses are limited to 128,000 bytes and never cached. Thumbnail reads do not fetch original objects or change the Gallery preview. Approval and restoration still use the full saved version.

**Studio Gallery** shows the latest saved version when one exists, otherwise the saved capture preview. This display choice never replaces the capture. Open **Photo history** to switch between versions and the capture, inspect dimensions, date and draft revision, or follow the Photo Studio link for editing and approval. History and image requests recheck permissions. If an image is unavailable, reopen it or search again to refresh.

**Photo processing** describes the latest completed operation. Enhancement takes precedence over background editing in a combined recipe. A restored copy is marked Restored. There is no asynchronous processing queue. **Photo approval** distinguishes no version, awaiting first approval, approval of earlier versions only and approval of the latest version. Earlier approval never transfers to a copy. Capture preview filtering still refers to the stored capture. Search, sorting and all filters combine before pagination. Read-only batch review fetches current photo statuses even if the draft revision has not changed. Photo approval neither changes identification readiness nor authorizes publication.

**Guided framing** uses two edge-connected masks on the rotated source overview. A dashed outline appears for a single sufficiently stable foreground away from the edges. Choose a ratio or Custom for a tight fit. Padding adds 0–50% of the longer product dimension on each side. Choose **Apply suggested crop** to center as closely as the photo permits. Insufficient space or an uncertain outline leaves manual framing available. No background replacement or image correction runs automatically.

Use **Hide guides** to inspect the unobscured source. Compare the preview for clipping, color changes, missing marks, stitching, texture and fine print. Adjust the crop, keep the original background, reset enhancements or reset the entire edit if needed. Confirm the details for the current edit before saving a crop, isolation, enhancement, reduction or compressed format. An empty cutout cannot be saved. A detail check does not approve a version.

Choose PNG, JPEG (white background) or WebP. Check the preview and choose **Create private version**. The server applies encoded orientation, rotation and the crop in rotated coordinates, resizes and encodes without original metadata. Legacy JPEG and WebP edits without a quality setting use 90. Earlier PNG versions remain readable. Saving leaves the primary photo, confirmed facts, evidence and readiness unchanged. No paid AI, approval or publication runs.

Apply EF migrations `20261223224613_PhotoVersions` and `20261224050301_PhotoEdits` before starting the updated API. Stop older API instances before the second migration because it renames Png to Bytes and adds the nullable Edit recipe. Downgrade refuses to discard edited history. Back up the private PostgreSQL table with its immutable bytes, source references, digests, dimensions, draft revision, rendering method and timestamps. Allow up to 50 versions per draft at 5,000,000 bytes each. Original object storage is unchanged.

GET `/versions` lists draft history. POST carries the draft revision, latest known version, source, edit settings and operation UUID. Creation rechecks editor access and revision under lock after rendering. An exact retry returns the original result. A changed recipe cannot reuse that operation. Reload stale history. For uncertain responses use **Retry save** or reload before saving again. GET `/versions/{number}` verifies current scoped access and the stored digest. The Seller server streams the private image through its no-store preview route without exposing object keys or bearer tokens.

See the [Phase 2 acceptance ledger](../PHASE_2_ACCEPTANCE.md) for tested scope, reproduction steps and the fixed finish plan.

### Equivalent barcode and QR readings

Studio compares valid GTIN-8, GTIN-12, GTIN-13 and GTIN-14 readings by left-padding to 14 digits for comparison only. An equivalent scan preserves the editor value or first suggestion, the seller's choice and matching local reference suggestions. A different valid package code still requires review. Scans never confirm a field automatically.

### Local development uploads

Restart the development TLS proxy after updating it. The default 262,144-byte request cap cannot fit a base64 preview plus draft metadata. On tenant/store/draft GUID routes the proxy allows 330,000 bytes for draft PUT, 10,000,000 bytes for original PUT and 1,410,000 bytes for sync POST. Other requests retain the default. Keep these limits aligned with StudioEndpoints and OriginalLimits. Run `npm test` in `apps/seller-web` to verify proxy boundaries.

## Phase 2 · Private draft capture

Open a private store in Seller web and choose **Open Product Studio**. Enter a product name (1–120 characters). Optionally take a photo with a supported browser or choose a JPEG, PNG or WebP up to 10 MB. The browser fits it onto a white square and shows the exact preview. Remove it before saving to keep a text-only draft. Only **Save private draft** writes. Navigating away loses unsaved input.

The server stores one immutable 256 × 256 RGB preview (196,608 bytes). On a new draft or a saved draft without a preview, choose **Camera** or **Photo library**. **Remove preview** discards a pending selection. **Save private draft** commits it under the current edit permission and exact revision. A stale save or attempted replacement conflicts. Saving a preview alone advances the revision and preserves confirmed facts and their history.

The preview accepts no file container, filename or metadata. Keep the original on the device until you verify the separate original upload. The deterministic mock reports the center pixel after save. It can sample the background and never establishes product identity or changes a fact. No paid provider, public asset URL, listing or approval operation is connected.

A name starts as user-entered unless explicitly confirmed. A confirmed name is read-only until the seller allows replacement. Changing the text clears the confirmation choice. Saving the same confirmed text preserves its status. Stale saves fail even with replacement permission. On conflict or uncertain delivery, compare the saved version in another tab before retrying. The pending tab retains its draft ID and expected revision. A lost create response cannot produce a second row on retry.

## Integration and rollout

- The Seller BFF uses the existing server session, same-origin checks and a session and draft specific CSRF binding. Only the current issuer and subject with owner membership and product editing rights can list, read or save within that tenant and store.
- Under `/api/tenants/{tenantId}/stores/{storeId}/studio/drafts`, GET returns the first 12 summaries for compatibility. Use the gallery operation for subsequent pages. GET by ID retrieves private details. PUT by ID requires expected revision zero for creation or the current positive revision for editing. Every accepted save advances the revision. There is no automatic upsert on stale writes.
- Apply the additive `20261221124107_PrivateStudioDrafts` migration through the approved environment migration process before starting the updated API. Readiness requires matching history, columns and scoped key. Downgrade drops private drafts. Preserve data and use a reviewed forward fix for populated stores.
- Run the .NET Studio tests, Seller web checks and the isolated Seller web browser test in [the live suite](../../scripts/test-live.ps1). Use generated identities only.

## Phase 2 · Private originals

Open a saved draft, choose **Original photo** and select **Save original**. This separate action transfers the full file including any location or device metadata. Confirm the file belongs to this product before saving. The preview and original are independent selections. The server does not infer a match or replace any seller fact. Use **Download original** to retrieve the exact file. Anyone with access to the downloaded copy can read its metadata.

- The draft-specific `/original` endpoint permits authenticated GET and PUT only. The Seller web route keeps bearer tokens server-side, checks origin and a session and draft specific CSRF token on upload, and returns a non-cacheable attachment with a fixed filename.
- PUT requires a known byte length, exact MIME type and current positive `X-Draft-Revision`. Still JPEG, PNG and WebP files are limited to 10,000,000 bytes, 8,192 pixels per side and 16 million pixels. The API checks container boundaries and codec format and decodes pixels before allocating storage. This validation does not sanitize embedded metadata or replace malware scanning.
- The private binding has a separate identity from the editable facts. Reserving it leaves the draft revision and confirmed name unchanged. Under ownership locks, PostgreSQL reserves one random object ID, length, type and SHA-256 digest per tenant, store and draft. Updates, deletes and populated downgrade are rejected. The API uses conditional creation in S3. No public URL, object ID or storage key is issued to the browser.
- If a response is lost, reopen the draft and try downloading. A binding alone does not guarantee delivery. Retry only with the identical original and current draft revision. A conflicting file is rejected even after storage loss. Missing or mismatched bytes fail closed. Never delete the binding to resolve an outage. Recover the exact object from a trusted backup or escalate. There is no background purge or seller deletion action.
- Download requires current owner and product edit permission, exact scoped binding, matching length and digest and a final access check. Roles with access to the backing bucket must be controlled separately.

### Configuration and verification

Apply `20261221125416_PrivateStudioOriginals` after the draft migration through the reviewed migration process. Use a dedicated private S3-compatible bucket with anonymous access blocked, conditional write support and encryption at rest. Limit the application identity to reading and conditional creation under `studio/originals/`. Deny overwrite, delete and public ACL changes at the storage policy boundary. Require HTTPS and approved backup and retention controls before shared rollout.

Configure only the API process with `StudioStorage__Endpoint`, `StudioStorage__Bucket`, `StudioStorage__AccessKey` and `StudioStorage__SecretKey` through private configuration. The client uses path-style requests and the us-east-1 signing region. Development permits HTTP only on 127.0.0.1. Leaving all four unset disables originals while preserving draft previews. No automatic bucket creation occurs in the application.

Run [the original media live test](../../scripts/test-studio-originals.ps1) with PowerShell 7, Docker, the existing live suite prerequisites and the two pinned MinIO images. It starts an owned loopback server with temporary storage, exercises the Seller browser against disposable data, checks anonymous denial and database immutability, then stops the exact labeled container and checks removal even after test failure. The test uses generated storage credentials. Never point the fixture at shared storage.

## Phase 2 · Private Studio Gallery

Open **Browse Studio Gallery** from the private store editor. Enter part of a product name, choose A–Z or Z–A, and optionally narrow the results by name confirmation, preview availability and identification status. Select **Search** to apply all choices together from page one. **Previous** and **Next** keep the applied choices. Pending changes pause paging until applied or cleared. **Clear** resets the name, filters and sort order. These controls preserve unsaved product edits and reset when you leave the page. Select a thumbnail to inspect the saved capture without leaving the editor. Selecting the draft name navigates to that draft, so save any current edits first.

- The Seller web action uses the active session, same-origin checks and a session-bound token. It submits a read-only POST to `/api/tenants/{tenantId}/stores/{storeId}/studio/drafts/gallery` with a one-based integer `page` and a `search` string of up to 120 characters. Search text stays out of URLs. Blank text skips name matching. Matching uses database lowercase and literal substring comparison. Unicode case behavior depends on database locale.
- Optional `order` accepts `nameAsc` (default) or `nameDesc`. Ordering follows database collation with ascending draft ID for duplicate names in either direction. Optional `confirmed`, `hasPreview` and `ready` each accept true, false or null. Omitted or null values include both states. Confirmation refers to the seller-confirmed name. Preview availability refers to the saved RGB capture independently of original storage.
- All active conditions must match within the authorized store before counting and paging. Each page returns the filtered total and up to 12 summaries. Each summary contains ID, name, revision, name confirmation, preview availability and [saved readiness indicators](#gallery-readiness) plus [workflow statuses](#gallery-workflow-and-recovery). Counts and pages are live reads. Concurrent saves or renames may shift results between requests.
- GET `/{id}/thumbnail` and `/{id}/preview` under the same drafts path encode the immutable RGB capture as 128 × 128 and 256 × 256 PNGs. Both require current store owner membership and product editing permission. They share an independent 60-request per minute limit per issuer and subject so thumbnail loading cannot exhaust the seller command allowance. Missing captures, absent drafts and forbidden stores return 404 to authenticated callers. The Seller proxy uses same-origin, no-store responses and keeps bearer tokens server-side. A draft without a preview shows a placeholder, even when an original exists.
- Gallery operations never fetch originals, change facts, call paid AI or publish. No new migration or storage configuration is required. Run the Gallery tests and [live Seller browser suite](../../scripts/test-live.ps1) for isolation, preview, search and pagination checks.

## Phase 2 · Read-only batch review

Use **Select** on individual cards or **Select page** for every visible draft. The selection holds up to 48 unique drafts in this open gallery. Changing pages, search, filters or sorting preserves it. **Deselect page** removes only visible drafts. **Clear selection** removes all selections, including hidden ones. Leaving or reloading the gallery resets the selection.

The selection bar counts selected drafts, confirmed names, saved previews and items outside the current page using the facts seen at selection time. **Review selected** rechecks access and revisions on every opening. The dialog displays current saved names, revisions, name confirmation, preview availability and identification readiness in selection order. Closing the dialog discards the review rows. It is a snapshot and cannot update facts, confirm names, approve drafts, fetch originals or publish.

The session-bound Seller web action submits only ID and revision pairs to the scoped read-only POST at `gallery/review` under the drafts route. One database query checks current owner membership, editing permission and all requested drafts within the tenant and store. Duplicate IDs, unknown fields, invalid revisions and empty or oversized batches are rejected. Missing, foreign or inaccessible drafts return 404 without partial results. A stale revision returns 409 without revealing replacement facts. Refresh with **Search** and reselect after a conflict. Permission loss clears the selection and exits the page. Temporary failures allow an explicit retry.

## Phase 2 · Structured draft facts

Open **Product details** in the private draft editor. Brand, category and model accept up to 120 characters each. Description accepts up to 2,000 characters with line breaks. These optional fields use plain text. Category is a seller label. Leave unknown details blank. The product name remains required.

Choose **Confirm** separately for each value you have checked and then **Save private draft**. Editing a value clears its pending confirmation. To change or remove a confirmed field, allow replacement for that field first. Turning replacement off restores its saved value. An unchanged confirmed value stays confirmed. A changed value becomes seller-entered unless explicitly confirmed again. Clearing a field deletes that detail on save.

- The existing draft PUT accepts an optional `changes` array of at most 24 unique edits. An edit contains `field` (the seven original fields or a [supported specification](#extended-specifications-and-evidence-history)), `value`, and optional booleans `confirm` and `replaceConfirmed`. Missing fields are preserved. A blank value clears the field and cannot be confirmed. The server trims text and normalizes description line endings.
- The current scoped owner and editing grant, expected revision and all protected changes are checked before committing the draft and details together. A stale or protected edit leaves the entire save unapplied. Seller-provided provenance labels are rejected. The private detail response includes a `facts` map for name and populated fields, each with its current value and server-derived `UserEntered` or `UserConfirmed` source. The separate evidence history records reported input channels.
- Gallery summaries and batch review continue to show name confirmation only. Mock capture suggestions never populate these fields. Original files and the preview remain unchanged. Saving cannot approve or publish a listing.
- Apply additive migration `20261222005907_StructuredStudioFacts` through the approved migration process before starting the updated API. Existing drafts need no backfill. The database constrains field names, source values and the tenant, store and draft relationship. Populated downgrade is blocked. Use a reviewed forward fix to preserve data.

## Phase 2 · Product identification

In **Product identification**, enter the store's own code under **Seller SKU** and the manufacturer's code under **Manufacturer SKU**. Both are optional. Confirm each independently after checking its source. Saving a changed identifier requires replacement permission for that particular confirmed field. A change starts as seller-entered unless explicitly confirmed again.

- Each saved SKU is 1–64 ASCII characters after trimming. Start with a letter or digit. Letters, digits, dots, hyphens, underscores and slashes are allowed. Case and leading zeros are preserved for display.
- Uniqueness applies separately to each SKU type in a tenant and store, including unconfirmed codes. For example, seller codes `001-Cup` and `001-cup` conflict within one store. Another store can use either code. The manufacturer field may contain the same code as a seller field. Manufacturer uniqueness currently spans brands within a store.
- Checks run after authorization, revision and protected field validation. Duplicate saves return HTTP 409 with `duplicate_sku` and a field indicator. No other draft identity or value is returned. Correct the code in the retained form and explicitly save again. Clearing or replacing a code releases it only after the transaction commits.
- Apply `20261222013023_StoreScopedStudioSkus` after the structured facts migration before starting the updated API. The generated uppercase key is null for non-SKU facts. A unique index protects concurrent writes. The migration refuses downgrade while SKU facts exist. Plan for a table rewrite and index build on populated PostgreSQL databases.

## Phase 2 · Manual barcode entry

Under **Product identification**, type the digits printed on the product into **Barcode (GTIN)**. Include the last digit and any leading zeros. The optional field accepts 8, 12, 13 or 14 ASCII digits after trimming. Internal separators and all-zero placeholders are rejected. Use the full GTIN, without barcode application identifiers or other encoded data.

The editor, API and database validate the [GS1 check digit](https://ref.gs1.org/standards/genspecs/10.0.0/#page=410). A match checks arithmetic only. Compare the number with the product before choosing **Confirm GTIN on save**. Manual entry produces seller-entered or seller-confirmed provenance. Editing resets pending confirmation. Replacing or clearing a confirmed number requires explicit permission, even when only the displayed length changes.

- The private draft stores the entered digit string as `gtin`. For duplicate checks only, a generated key uses the [14-digit representation](https://ref.gs1.org/glossary/leading_zero_es). For example, `036000291452` and `00036000291452` reserve the same code within one store. A nonzero packaging indicator remains significant.
- Every saved code, including an unconfirmed one, is reserved in its tenant and store. A duplicate returns HTTP 409 with `duplicate_gtin` and no other product details. The failed save leaves the prior revision intact. Correct the retained input before saving again. A successful replacement or clear releases the old reservation.
- Apply migration `20261222013756_StoreScopedStudioGtin` after the SKU migration. Plan for a stored generated column and unique index build on the facts table. Downgrade is blocked while GTINs exist. No external lookup, product registry, paid AI or publication is involved.

## Phase 2 - Local barcode scanning

Choose **Scan barcode** in the private Seller web editor. Use **Start camera** on a secure origin, center one barcode and choose **Read frame**, or select a JPEG, PNG or WebP photo (10 MB, 24 megapixels maximum). Camera access requests video only. Capture, cancellation and leaving the page release the stream. The scan stays separate from the draft's original media.

Bundled ZXing reads EAN-8, UPC-A, EAN-13, ITF-14 and [supported QR payloads](#local-qr-and-recognition) locally. The browser samples horizontal and vertical lines at up to 1920 pixels per side. Different detected codes, missing codes and invalid GTINs require retry or manual entry. Sampling can miss additional labels. Compare the displayed digits against the intended product, including any leading zeros.

**Confirm and use GTIN** stages the value and checks pending confirmation. Cancel leaves the editor unchanged. Confirmed GTINs require explicit replacement permission first. **Save private draft** performs the existing authorized, store-scoped duplicate check and persists the seller's choice. Scan images never accompany that request.

## Phone acceptance

Run `npm run test:phone` from apps/seller-web with development dependencies installed. The loopback-only fixture bundles the actual scanner, styles and decoder with a synthetic editor. It has no account, backend, upload or save endpoint. Open http://127.0.0.1:42821/ on the host to display or print the test label. Use only generated labels.

- On an authorized Android device with USB debugging, use `adb -s SERIAL reverse tcp:42821 tcp:42821` and open that same URL in Chrome. Remove the mapping with `adb -s SERIAL reverse --remove tcp:42821` when done.
- For Safari use an approved private HTTPS relay to that loopback server with upstream Host set to 127.0.0.1:42821 and a certificate already trusted by the phone. Do not expose the development server publicly or bypass certificate checks. Stop the relay and fixture after testing.

Record the revision, device model, OS, browser version, date and outcomes below for each physical phone. Keep identifiers, images and private browser logs out of evidence.

1. Start with fresh site permissions. Opening the dialog should not prompt. Start camera, deny access and check recovery guidance and photo fallback. Reset site permissions, retry and grant access. Check inline rear preview without microphone use.
2. Move a printed test label from close range to normal reading distance. Verify optical focus recovers and **Read frame** returns 036000291452. Repeat after rotating portrait to landscape and back. Check the preview is upright and buttons remain reachable by scrolling.
3. Cancel live preview and check the camera indicator turns off. Repeat by backgrounding the browser. Return and verify the editor still shows 96385074.
4. Open the gallery, dismiss it, then select a saved PNG of the test label. Check the preview and leading zero. Cancel review and check the editor is unchanged. Repeat and confirm. Only confirmation should change the editor to 036000291452. Reload to reset.
5. Remove synthetic photos and temporary permissions. Record failures separately. Both physical browsers must pass before closing the device gate.

### Evidence on 2026-12-22

Pixel 10a read-only emulator, Android 17, Chrome 145.0.7632.218. Dismissing the site prompt showed permission guidance. One-time site and OS grants opened inline video. Portrait 720 x 1280 rotated to 1280 x 720 with a live track. Cancel ended that track and preserved 96385074. Native picker cancellation returned to the dialog. Selecting the generated PNG decoded UPC-A 036000291452, confirmation staged it and reload reset it. The emulator reported continuous focus in settings but did not advertise continuous focus in capabilities. No optical focus or real-label capture claim. Physical iPhone Safari and Android Chrome remain pending.

## Local label OCR

Choose **Read product label** in a private Seller web draft. Use a clear English label photo (JPEG, PNG or WebP, up to 10 MB and 24 megapixels). Compare each suggestion with the preview and the current editor value. Correct each proposed value and approve it individually. **Apply approved edits** stages only the checked fields. Changing text or SKU type clears that approval. Cancelling or choosing another label discards the pending review.

- Local rules recognize English headings such as `Product name: Cup`, `Brand: Demo`, `Model: A2`, `Seller SKU: S-01` and `Manufacturer SKU: M-01`. A short first line can suggest a missing product name. Conflicting values for one field are omitted. Check for mistaken headings, especially on multilingual labels.
- A plain `SKU` requires choosing a destination. An explicit SKU heading takes precedence over an unqualified code. SKU syntax and store-scoped uniqueness rules still apply. Duplicates are checked on explicit save.
- Alternatively, correct the extracted text for one destination and choose **Apply reviewed text**. This manual path discards unapplied suggestions.

- Manual review supports product name, brand, category, model, description and both SKU types. Use one line up to 120 characters, up to 2000 for description or 64 for an SKU. GTIN retains its dedicated controls.
- OCR cannot target saved confirmations, even while unlocked for manual edits, or fields with pending confirmation. Apply stages the reviewed value as an unconfirmed edit. Confirm separately if appropriate. Only **Save private draft** persists through normal authorization, revision and fact checks. The applied value uses the existing seller-entered or seller-confirmed provenance.
- Recognition uses a local Tesseract.js worker. Only reviewed edits enter the draft. The label image, raw transcript and preview remain separate from capture and original storage. No paid service, external model host or catalog write is involved.
- Run npm ci and npm run build in apps/seller-web. The prebuild and predev hooks copy the worker, portable LSTM core, license notices and English data into public/label-ocr. Include that generated directory when packaging the web app. The worker alone receives WebAssembly permission and same-origin network access. Loading assets requires access to the Seller host. No offline app guarantee.
- Images are scaled to a 2000-pixel longest side. Unreadable images, transcripts over 8000 characters and a 45-second timeout fall back to retry or manual entry. Test real packaging and memory pressure on physical devices before release.

## Unified identification review

In a new or saved private draft, choose **Review product identification**. The review shows the editor values, saved values where they differ, and locked details. Use **Scan barcode** or **Read product label** inside the review. Compare the preview, correct OCR text and approve individual suggestions. Repeat for additional photos.

- Identical readings are skipped. Different strings, including different GTIN lengths, remain separate choices so the seller controls the displayed value. A new alternative resets the choice for that field only.
- Choose **Keep editor value** or one reading for each difference. Confirmed and pending-confirmation fields stay locked throughout this workflow, including when unlocked for manual editing. Cancel discards the whole review and preserves existing edits.
- **Apply identification** transfers the selected values together as unconfirmed edits. Confirm separately, then **Save private draft** to run store permissions, exact revision and duplicate checks. The review compares the loaded revision and does not query other drafts.
- Unapplied review choices are temporary. Applied sources persist on explicit save. No image or transcript is uploaded by review. The separate barcode and label shortcuts retain their existing behavior.

## Identification readiness

Choose **Review readiness** above **Save private draft**. Follow a field link to correct an entry. The summary uses the current editor values, loaded revision and recent save responses. No additional gallery, media or product queries are made.

- The advisory target counts product name, brand, category, model and description. Supply at least one seller SKU, manufacturer SKU or GTIN. Other identifiers may stay empty. This target does not change the draft save contract.
- **Identification ready** means all five facts and every supplied identifier are valid and confirmed in the loaded saved draft with no outstanding identification edits or known conflicts. Pending confirmations need a successful save. A locally valid identifier can still conflict at save time.
- Warnings cover text limits and control characters, SKU format, GTIN length and check digit, known store duplicates and failed or uncertain saves. Duplicate comparisons preserve SKU case equivalence and GTIN zero padding. Save to recheck uniqueness, permissions and revision. Compare the saved version after a conflict or uncertain save.
- **Mark summary reviewed** acknowledges this view locally, including any remaining gaps. It cannot confirm facts, change readiness, save or publish. Changing the identification details, leaving or reloading clears the marker. Recognition candidates affect the summary only after they enter the editor.

## Gallery readiness

Choose **Identification status** and select **Incomplete** to find drafts with missing facts or outstanding confirmations. Choose **Ready** for saved drafts with confirmed name, brand, category, model, description and at least one SKU or GTIN. Every supplied identifier must be confirmed. **All statuses** removes the readiness condition. Press **Search** to combine it with name, preview and sorting choices before pagination.

Cards list missing field names and the number of supplied fields awaiting confirmation, including the name. An absent identifier counts as one gap only when neither SKU nor GTIN is present. Readiness reflects saved data. Unsaved changes, local review acknowledgements and preview availability do not affect the badge.

**Review selected** reports ready and incomplete totals, the count missing an identifier and each selected draft's gaps after rechecking access and revisions. This includes selections outside the current filter. The API derives the indicators on read and returns no SKU, GTIN or additional private fact values. No migration or background process is needed. Identification readiness grants no approval or publication rights.

## Offline quick capture

On a private device, sign in to Seller web, open the intended store's Product Studio and choose **Open offline quick capture**. This navigates away from the online editor, so save current online work first. Check the workspace code, choose a unique local passphrase of at least 12 characters and wait for **Offline capture ready**. Bookmark `/quick/index.html` on this origin. Use the same browser profile after restart.

1. Choose **Take photo** or **Choose photos**. Add up to six angles, review thumbnails and remove mistakes. The name is optional when a photo exists. A name alone can start a draft.
2. Choose **Save locally & next** after each product and wait for confirmation. Only successfully saved entries survive restart. **Cancel entry** abandons unsaved changes. **Edit** preserves the product ID and list position.
3. Open the bookmark even without connectivity. Unlock with the local passphrase. **Discard** deletes one product after confirmation. **Erase local vault** removes this store's saved local collection after confirmation. Neither changes online drafts.
4. **Lock** or leave the page when finished. Signing out, a new sign-in or preparing another store locks this workspace. After 24 hours, reconnect and open quick capture from the same authorized account and store to renew the browser selector. The page also locks after five minutes of inactivity. Local data remains encrypted between visits.

Up to 50 entries and 32 MiB per workspace including the encoded metadata. Each photo must decode as an image with a JPEG, PNG or WebP file type, up to 10 MB and 24 megapixels. Quota exhaustion can occur sooner. Keep original files separately. Browser eviction, profile removal, clearing storage or forgetting the passphrase can permanently lose local work. Drafts stay local until you explicitly sync them.

### Local storage boundary

The online action rechecks the current session, CSRF binding, origin and scoped gallery permission. A 24-hour SameSite browser cookie scoped to `/quick` selects a namespace derived from issuer, subject, tenant and store. It grants no API authority. Offline access cannot check remote revocation or prove current membership. The selector is browser-readable and locally controlled. Use a private profile, distinct passphrases and a device lock.

The dedicated service worker caches only the static HTML, CSS and four JS modules under its scope. Bump its cache version when changing those assets. IndexedDB stores one AES-GCM snapshot per workspace including names, order and original photo bytes. PBKDF2-SHA256 uses a random salt, 600,000 iterations and the workspace scope. Fresh IVs and authenticated scope bind each save. Neither passphrase nor derived key is persisted by the app. Random revision comparison and replacement share one transaction. A stale tab must reload before saving. The bounded snapshot is rewritten on each save, so test performance at capacity on physical devices.

Run `node tests/quick-browser.mjs` from apps/seller-web with Playwright Chromium installed for the persistent-profile test. The [consolidated runner](../../scripts/test-studio-acceptance.ps1) also exercises production setup and sign-out. Before sync, recheck online authority and validate every original on the server. Never treat local values as verified facts.

## Resumable sync

From the authorized store, open offline quick capture online and unlock the vault. Give a saved entry a name and choose **Sync now**. Only that entry transfers. After interruption, unlock and choose **Resume sync**. If access expires, reopen from the same store. **Cancel transfer** removes partial blocks for that local ID and seller. A committed receipt wins even if its response was lost. Local discard never deletes an online draft.

The Seller BFF verifies origin, session, workspace and a 30-minute HTTP-only transfer cookie. Each probe, append, commit and cancellation locks and checks current product editing permission. The local UUID identifies the draft within the store. The ordered manifest binds expected revision, name, media types, lengths and SHA-256 digests. Up to six distinct JPEG, PNG or WebP angles fit within 32 MiB. Server limits are 10 MB, 16 MP and 8192 pixels per side per photo. Uploads use 1 MiB blocks across photo boundaries and resume from the server offset.

Commit validates new image bytes and writes draft revision, immutable photo bindings, pending bytes and receipt atomically. Create-only private storage delivery can resume on receipt replay. Open the draft in Studio Gallery to download individual angles with current editing rights. The saved layout determines download order. The original attachment and preview stay separate. Stale names require explicit comparison and another sync. Confirmed names and structured facts remain protected.

Apply migration `20261222134514_PrivateStudioSync` before deploying the API. Configure private original storage for photos. Test migrations only in disposable resources. Uncommitted blocks expire after 24 hours and are reclaimed on subsequent authorized staging for the same seller and store. See the [risk register](../RISK_REGISTER.md) for retention limits.

## Guided capture and photo editing

Open quick capture and choose **Guided camera** for a framing overlay. Keep edges inside the guide. Capture saves the full frame to the working entry as a JPEG. **Take photo** and **Choose photos** remain available when camera access fails. Imported originals keep their bytes and metadata. Lighting and blur hints use local 128 × 128 luminance and edge samples. Review the image yourself, especially for plain backgrounds and low-contrast products.

Choose several photos for one product or use **Import separate products** to create one unnamed draft per image. Separate import validates the entire batch before confirmation and writes one encrypted snapshot. Name each product before syncing. For an individual entry, retake with the camera, replace from a file, remove, move earlier or later, and select an independent primary angle. Undo reverses the last photo change. Cancel abandons all unsaved entry changes.

Save locally, then explicitly sync. The primary follows its photo during moves. Removing it promotes the first remaining angle. Replacement keeps the position and primary choice. Studio shows the primary next to private downloads. Gallery previews remain separate. The new manifest includes primary index. Probe returns the indices of missing originals so a reorder needs no file upload. Old pending transfers retain their prior manifest. A competing layout edit stops sync and leaves the local draft available for comparison.

Apply `20261222135729_StudioPhotoLayout` after PrivateStudioSync before deploying. Legacy rows use slot order and first primary. Saved layouts reference immutable scoped slots and track the last photo revision. Downgrade refuses to discard populated layouts. Replaced originals remain private and available for reuse by digest.

## Local QR and recognition

In **Review product identification**, choose **Scan barcode**. Center a single QR. Only valid GTIN digits or the exact lowercase HTTPS host id.gs1.org with path /01/ and 14 valid digits are accepted. No query, fragment, redirect, alternate host or encoded parameter is supported. The scanner only returns validated digits and format. It never navigates or displays payload text. Check the label yourself because sampling may miss other codes.

Choose the code and any approved OCR values in review, then select **Local mock catalog** and **Check local references**. Off is the default. A local provider receives the selected GTIN, name, brand, model and editor RGB preview. Only synthetic examples are available.

| Demo | GTIN | Brand and model | Product | 256 × 256 RGB card |
| --- | --- | --- | --- | --- |
| DEMO-01 | 2000000000015 | Orchard Demo, OM-01 | Orchard test mug | Red upper half, blue lower half |
| DEMO-02 | 2000000000022 | Harbor Demo, HT-02 | Harbor test tote | Blue upper half, red lower half |

A valid equivalent GTIN, exact title, brand and model pair or exact test card can match. Medium means one matching signal and High means multiple agreeing signals. These are deterministic demo labels, with no statistical calibration or authenticity assurance. Conflicting evidence or unknown inputs withhold suggestions. Retry with a clearer photo or product label. Compare category and description against the actual product before staging. Choose each field, apply to the editor, then confirm and save separately.

Each review limits uncached calls to 12 including failures, caches successful evaluations in memory and shows model, elapsed time, usage and zero cost. Provider failure allows manual retry. Closing the dialog drops results. No paid adapter, credential, external lookup or publication path is configured. Saved mock selections retain their demo reference in evidence history.

## Extended specifications and evidence history

Open **Specifications** in a private Seller draft. Leave unknown values blank. Sales unit and condition use closed choices. Enter up to ten distinct comma-separated tags, each at most 32 characters. Subcategory, size, material and color use short text.

Use a positive decimal number with up to seven whole and three fractional digits, a space and the exact unit. Length, width and height accept mm, cm, m or in. Weight accepts g, kg, oz or lb. Category matching ignores case.

| Category | Additional field | Units |
| --- | --- | --- |
| Kitchen or Drinkware | Capacity | mL, L |
| Bags | Strap drop | mm, cm, m, in |
| Apparel | Sleeve length | mm, cm, m, in |

Clear incompatible attributes deliberately before changing categories. The API validates the resulting draft, including retained fields. Supplied specifications count toward confirmation checks without increasing the five required identification facts. A care, country of origin or warranty claim needs a distinct 3–240 character source note and explicit confirmation. Use a product label or document reference and avoid personal data. To correct a confirmed source, unlock the field, enter the replacement note and reconfirm.

**Evidence history** shows the 100 most recent field events in authorized detail reads. The database retains earlier events. Each event stores the revision, timestamp, field, previous and new values, input channel, confirmation state and any required source note. Name changes from quick capture are included. A cleared value becomes unknown. Unchanged fields do not receive a new source when another field changes. Confirming an existing value records a separate event. The original channel stays in the preceding event.

The PUT accepts optional `nameOrigin` and per-edit `origin` for reviewed OCR, Barcode or specific mock reference IDs, and `evidence` for the three documented claims. Manual typing after a suggestion resets the channel. These channels are client-reported. The API checks field compatibility and exact mock catalog pairs. No input grants verification authority. Raw OCR transcripts and scan images stay local.

Apply `20261223004517_StudioEvidence` after StudioPhotoLayout before deployment. It expands the field constraint and creates a scoped append-only PostgreSQL table. History begins with new saved changes. No historical evidence is inferred for legacy values. The migration refuses to drop populated history.

## Gallery workflow and recovery

Use **Search** to apply Capture, Transfer, Recognition and Seller review together with existing filters. The private gallery and read-only batch dialog show the same saved indicators. Each filter applies before counting and paging. Select **Continue review** to reopen the current saved draft, supply missing facts, confirm the values you have checked and explicitly save. Completion means the saved identification readiness checks passed. Publication stays disabled.

| Indicator | Meaning and recovery |
| --- | --- |
| Capture | No capture, preview only or private photos. An original binding or active angle counts as a photo even if transfer is pending. Preview availability stays independent. |
| Transfer | Pending angle delivery takes priority over a partial upload, then an unconfirmed original, stored files or no upload. Stored reflects the last successful delivery. Browsing never probes object storage. |
| Recognition | Last saved local mock outcome, otherwise historical barcode, OCR or mock evidence, otherwise no result. Choose **Retry recognition** and open identification review to check new evidence. Stage the outcome or apply the selected edits, then save. A mock match never confirms facts. |
| Seller review | Missing details, needs confirmation or complete. The review can finish without a mock match. |

**Retry transfer** sends only the draft ID and revision to the separate scoped POST at `drafts/retry-transfer`. It rechecks editing rights and revision and retries create-only delivery of the already validated private bytes. Replaying delivery does not advance the draft revision or change seller facts. Refresh after an uncertain response. For partial transfers, open quick capture on the originating device, unlock the vault and resume the local entry. Device-only drafts do not appear online before their first commit. Unconfirmed original files require selecting the identical file in the saved draft.

Apply `20261223022330_StudioGalleryStatus` after StudioEvidence before deployment. Legacy originals have no delivery marker. Retry the identical file to record successful delivery. Gallery reads omit image bytes, evidence values and object identifiers. Local outcomes are seller-reported and may predate later edits.
