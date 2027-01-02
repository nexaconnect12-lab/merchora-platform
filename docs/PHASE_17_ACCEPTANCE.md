# Phase 17 · Private accessory try-on

Closed under the owner's conditional approval for generated portraits and accessory overlays in standalone Studio. No further owner decision is pending within this scope. Phase 9 commercial launch remains on HOLD. Paid AI, managed scopes and publication remain disabled.

## Local operation

Start `node apps/studio-web/server.mjs`, open http://127.0.0.1:4179 and unlock an isolated workspace. Under Project photos choose **Virtual try-on**. Select a portrait and accessory. Use the sample or a front-facing product preview from the active project. For earrings supply one item. Transparent padding is cropped. Optional near-white removal can hide light product details.

Adjust size, horizontal and vertical position and rotation. Compare with **Show without** and **Show with**. Reset fit restores placement. Closing clears the preview. No fitting data is saved or exported.

## Acceptance

Run `./scripts/test-phase17.ps1` with cached Seller web dependencies and Chromium. All 13 Studio, 124 Seller and 34 release checks passed with no skips. Release assessment returned HOLD.

Generated inputs verified bounded placement, sample comparison, reset, active project overlays at the eyes, both ears and neckline, unusable cutouts, unchanged source previews and 360 px layout. After page load and unlock, the offline browser scenario observed no network or camera requests during try-on. Closing cleared the canvas and switching projects isolated available photos.

These are frontal two-dimensional illustrations. No personal portrait, face tracking, physical sizing, clothing simulation, device validation or release qualification is included.
