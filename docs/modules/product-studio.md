# Smart Product Studio

## Phase 2 · Private draft capture

Open a private store in Seller web and choose **Open Product Studio**. Enter a product name (1–120 characters). Optionally take a photo with a supported browser or choose a JPEG, PNG or WebP up to 10 MB. The browser fits it onto a white square and shows the exact preview. Remove it before saving to keep a text-only draft. Only **Save private draft** writes. Navigating away loses unsaved input.

The server stores an immutable 256 × 256 RGB preview (196,608 bytes) on creation. It accepts no file container, filename or metadata. Keep the original on the device. The deterministic mock reports the center pixel after save. It can sample the background and never establishes product identity or changes a fact. No paid provider, public asset URL, listing or approval operation is connected.

A name starts as user-entered unless explicitly confirmed. A confirmed name is read-only until the seller allows replacement. Changing the text clears the confirmation choice. Saving the same confirmed text preserves its status. Stale saves fail even with replacement permission. On conflict or uncertain delivery, compare the saved version in another tab before retrying. The pending tab retains its draft ID and expected revision. A lost create response cannot produce a second row on retry.

## Integration and rollout

- The Seller BFF uses the existing server session, same-origin checks and a session and draft specific CSRF binding. Only the current issuer and subject with owner membership and product editing rights can list, read or save within that tenant and store.
- Under `/api/tenants/{tenantId}/stores/{storeId}/studio/drafts`, GET lists name, ID and revision. GET by ID retrieves private details. PUT by ID requires expected revision zero for creation or the current positive revision for editing. Every accepted save advances the revision. There is no automatic upsert on stale writes.
- Apply the additive `20261221124107_PrivateStudioDrafts` migration through the approved environment migration process before starting the updated API. Readiness requires matching history, columns and scoped key. Downgrade drops private drafts. Preserve data and use a reviewed forward fix for populated stores.
- Run the .NET Studio tests, Seller web checks and the isolated Seller web browser test in [the live suite](../../scripts/test-live.ps1). Use generated identities only.

First slice limits include one name, one optional creation-time preview and an unpaginated store list. Native capture, private original storage, offline drafts, recognition and gallery search remain later work. Next recommended slice is private original capture storage and authorized retrieval with size, type, isolation and cleanup tests.
