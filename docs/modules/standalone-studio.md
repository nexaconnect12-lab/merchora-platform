# Standalone Merchora Studio

Owner-approved private local-first development without a Seller store. No server account or new identity provider. A passphrase unlocks one local workspace per browser profile and origin. Signing into a future connected service must use the shared Merchora account with fresh authorization. Phase 9 remains frozen and on HOLD.

Use Node 24 from the repository root. Run `node apps/studio-web/server.mjs` and open `http://127.0.0.1:4179/` in a dedicated browser profile on a trusted computer. Use only the project server on that origin. Run `node --test apps/studio-web/*.test.mjs` with the existing Seller web development dependencies and Chromium.

Project data stays in IndexedDB and is decrypted in memory. Keep the passphrase private. There is no recovery service or sync. Browser data loss, private browsing cleanup or origin changes can leave projects inaccessible. Lock every open tab before leaving the device. Do not treat the local passphrase as a business permission or production identity.

## Phase 10 · Slice 1 — Encrypted local projects

The separate loopback app supports multiple product projects, search, explicit saves and manual locking. AES-GCM protects one workspace with a passphrase-derived key. A revision check prevents stale tabs overwriting newer edits. The encoded workspace limit is 32 MiB. Encryption and Chromium tests passed. Next add private original photos and selection.

## Phase 10 · Slice 2 — Private project photos

Import up to six PNG, JPEG or WebP photos per project, at most 4 MB and 25 megapixels per image within the shared workspace limit. Originals and previews stay in the encrypted workspace after explicit save. Local Chromium covered invalid batches, duplicates, reordering, primary selection and unsaved removals. Next prepare manual exports without original file metadata.

## Phase 10 · Slice 3 — Reviewed manual export

Review a saved project with photos and explicitly acknowledge the unencrypted download. ZIP contents are product.json and ordered, re-encoded PNG or square JPEG files. No original filenames, project IDs or vault credentials are included. Files use the shared Seller Studio formatter and locally installed fflate. The 32 MB export budget applies to rendered photo bytes. Chromium ZIP tests and 124 Seller web tests passed. Next verify standalone operation and recovery across browser restarts.

## Phase 10 · Slice 4 — Standalone Studio acceptance

The owner-approved private scope passed offline project and photo recovery after Chromium restart, incorrect passphrase denial, 360-pixel layout and local export checks. Three Studio, 124 Seller web and 34 release tests passed. See docs/PHASE_10_ACCEPTANCE.md. Connected services, native apps, sync and public release remain separate. Phase 9 stays on HOLD. Select the next expansion scope with the owner.
