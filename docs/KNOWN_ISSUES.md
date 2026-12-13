# Known Issues — v1.1.0 vertical slice

Date: 2026-12-13.

## Performance

- Visible draw calls still far above brief Phase 16 budgets:
  1,665 frustum-visible renderers / 1.78 M triangles (LOD0 upper
  bound) at gameplay camera vs 150–250 draw-call medium target.
  Biggest remaining groups: Blocks LOD0 parts, Intersections
  (traffic-light statics excluded from merging), EnvironmentDetailing
  props not flagged BatchingStatic.
- GC allocation 15–23 KB/frame in early driving frames (PerfProbe),
  settling to ~0.2 KB by frame 120. Suspect HUD text/format churn;
  not profiled to source this milestone.
- No baked lightmaps (chunk meshes have no UV2) and no occlusion
  culling bake; skybox ambient + light-probe grid + limited
  realtime shadows is the current lighting model.
- Adaptive quality thresholds (drop <24 FPS/4 s, restore >55 FPS/
  10 s) are untested on real hardware.

## Visual / UX

- HUD Brake/Reverse labels sit partly under their circles;
  menu tagline partly behind a roof in the live-city backdrop;
  offer banner text wraps ("80\nm") at 1280×720.
- Touch controls visible on desktop browser (brief prefers
  keyboard/mouse priority with touch hidden); both work.
- Courier is the authored procedural character (no pedal clip
  exists in the CC0 packs evaluated); Quaternius characters were
  rejected for scale/style. Pedestrians are Kenney Mini with
  idle/walk only.
- CityMap title overlap and Credits text tightness from
  SCREEN_REVIEW not re-verified this milestone.

## Gameplay / systems

- Single active order (multi-order capacity not implemented);
  no mount/dismount; one district geometry; business/employees
  are simulation-only. See GDD_COMPLIANCE.md.
- WASD cannot be injected into legacy Input in Editor batchmode;
  keyboard driving was verified in the real browser build (W key,
  25 km/h) and the axis path is harness-covered, but arrow keys /
  gamepad are unverified on hardware.
- Mouse-orbit camera and pinch/scroll zoom implemented, not
  verified in browser test.

## Platform / verification gaps

- No real-device Android test (install, touch feel, FPS, thermal)
  and no real-GPU browser test; Firefox headless software WebGL
  only. Chrome/Edge/Safari/Android Chrome/iOS Safari untested.
- WebGL save persistence across reload not proven with progress
  (reload returned to menu cleanly at $0).
- 30-minute stability test not run; browser memory not measured.
- Audio: procedural cues only, no mixer asset; browser autoplay
  deferral implemented, not verified audibly.
- Android build depends on local proxy/truststore plumbing in
  this VM (sdkmanager wrapper + fwd_proxy + updated cacerts);
  a clean machine would need the same setup or direct network.
