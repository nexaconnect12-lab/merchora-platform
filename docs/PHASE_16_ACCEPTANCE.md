# Phase 16 · Private marker-based augmented reality

Closed for isolated standalone Studio under the owner's conditional approval. No further decision is pending within this scope. Phase 9 launch remains on HOLD. Paid AI, managed scopes and publication stay disabled.

Run `./scripts/test-phase16.ps1` with the installed Seller web dependencies and Chromium. All 10 Studio, 124 Seller and 34 release-policy tests passed without skips. The launch assessment returned HOLD.

## Try the generated scene

Start `node apps/studio-web/server.mjs`, open http://127.0.0.1:4179 and [build a saved turn's mesh](PHASE_15_ACCEPTANCE.md). Select **Preview in AR**. Move the demo markers or choose manual placement and tap or drag. Adjust size and model rotation. Reset returns to tracking. No camera is required for the tabletop.

**Start camera** explicitly requests video only. For a controlled fixture, use a white card with equally sized solid magenta and cyan squares, magenta left, centers six square widths apart. Keep both visible and avoid similarly colored surroundings. Stop or close to release the stream. No video is recorded, saved or uploaded.

## Evidence and limitations

Chromium at 360 px verified model motion on a generated tabletop, manual placement, reset and layout. A generated canvas stream simulated marker motion, loss and recovery. Tests checked denied access, stop, close, simulated page hiding and a late grant after cancellation. No physical camera or real permission prompt was exercised.

This estimates screen position, in-plane roll and relative size from colors. Lighting, similar colors or perspective can break tracking. Manual placement is screen-relative. There is no metric calibration, depth occlusion, markerless world tracking, physical device approval or virtual try-on.
