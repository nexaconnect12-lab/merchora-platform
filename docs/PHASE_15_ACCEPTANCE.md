# Phase 15 · Isolated visual-hull reconstruction

Closed under the owner's conditional approval for calibrated silhouette reconstruction in standalone Studio. No further owner decision is pending within this scope. Commercial launch remains on HOLD.

Run `./scripts/test-phase15.ps1` with cached Seller web dependencies and Chromium. All 8 Studio, 124 Seller and 34 release-policy tests passed with no skips. The two-tab browser check denied a stale download after another tab saved.

## Local operation

Run `node apps/studio-web/server.mjs` and open http://127.0.0.1:4179 in an isolated profile. Use 12 or 24 generated views of a centered object at equal clockwise angles with a level orthographic camera, white or transparent background and consistent scale. Leave a clear margin. Save the turn, select a background threshold and choose Build 3D model. Rotate and tilt to inspect the silhouette fit before consenting to an unencrypted OBJ download. Close discards the mesh. Rebuild from the encrypted project to review again.

## Evidence and limits

Analytic box tests recovered 24 × 16 × 12 grid units at both view counts and checked winding and shared edges. Chromium imported generated views, built a model at 360 px viewport width and verified OBJ face indices. Only the synthetic box was checked for closed topology. Minimum coverage measures how much of each input mask is reproduced. It does not guarantee shape accuracy.

The 48³ voxel surface has stair steps. Concavities hidden from silhouettes may be filled. Lighting, shadows, misalignment and perspective can distort results. Scale is relative to frame size. No physical accuracy, print suitability, texture mapping, automatic camera calibration, unrestricted photogrammetry, AR or release qualification is claimed. No external processing, paid AI or publication.
