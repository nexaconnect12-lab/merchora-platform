# Phase 10 · Standalone Merchora Studio

**Closed for private local-first browser development.** The owner approved this scope subject to browser restart, mobile layout and regression checks. Phase 9 commercial launch stays on HOLD. The frozen source does not contain the new application.

## What passed

- Standalone loopback server and encrypted project vault. Explicit saves, search, manual lock, incorrect passphrase denial, authenticated revision checks and stale-tab rejection passed.
- Local photo batch import rejected invalid files and duplicates. Saved photo order, primary selection, preview persistence and abandonment of unsaved removals passed.
- Reviewed manual export produced ordered PNG and square JPEG ZIPs with product.json. Browser tests inspected downloaded entries, dimensions and listing fields. Unsaved edits disabled review.
- A temporary Chromium profile saved a generated project with a photo after network access was disabled. A new browser process reopened the profile and recovered the project. A 360 × 780 viewport had no document overflow on the lock, editor and review screens. The test also checked literal markup rendering and cancellation.
- Three Studio tests, 124 Seller web tests and 34 release tests passed. The original Phase 9 archive digest matched and the release decision remained HOLD.

## Reproduction and limits

See [local operation](modules/standalone-studio.md). From the root run `node --test apps/studio-web/*.test.mjs` and `node --test scripts/release/*.test.mjs`. Run `npm test` in apps/seller-web. Use the original trusted digest with the [P9-C1 freeze check](PHASE_9_CLOSEOUT.md). Keep generated projects and downloaded ZIPs outside Git.

Use Node 24 with restored Seller web dependencies. The app reuses the local fflate module and the existing TypeScript photo formatter via Node's experimental type stripping. No Seller process, sign-in, store, marketplace or backend is needed. A loaded tab can work offline. Opening or reloading the UI requires the local Node process. One browser profile on the fixed origin holds one vault. Local storage can be lost and exported ZIPs are unencrypted, rendered deliverables without an import or full-fidelity backup workflow.

This acceptance covers Chromium on Windows, including a narrow viewport. Physical devices, native clients, Safari, connected accounts, synchronization, paid AI, public release and independent security review remain separate. A connected version would require approved identity and scoped authorization. Future expansion remains an owner decision.
