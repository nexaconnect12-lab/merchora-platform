# Phase 14 · Private 360-degree photography

Closed for isolated standalone Studio development under conditional owner approval. No further owner decision is pending for this scope. Phase 9 launch stays on HOLD.

Run `./scripts/test-phase14.ps1` with installed Seller web dependencies and Chromium. Five Studio tests, 124 Seller tests and 34 release-policy tests passed without skips. The release assessment returned HOLD.

Run `node apps/studio-web/server.mjs` and open http://127.0.0.1:4179. Use an isolated browser profile and generated images. In a named project select 12 or 24 views, choose an angle, then import matching images in clockwise order. Save project explicitly. Review full turn enables after filling all slots. Confirm only if an unencrypted local ZIP is appropriate.

Chromium at 360 × 780 verified offline import, duplicate rejection, encrypted partial and complete recovery across process restarts, removal cancellation, keyboard and pointer movement, playback, export gating and the 24-frame ZIP manifest. Sequence tests cover both step sizes. Generated frames verify software behavior only. No physical camera, photographic accuracy or real touch hardware was tested.

The camera input requests the rear camera where supported. Studio retains rendered previews up to 720 px, without original spin files. Ordinary photos and their export remain separate. The 32 MiB workspace limit applies. Matching dimensions and distinct previews cannot establish correct angle or framing. Review manually. True 3D, AR, paid AI, publication and public release remain outside this scope.
