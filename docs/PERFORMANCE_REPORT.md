# Performance Report — Reconstruction v1.1 (before/after, measured)

Date: 2026-12-13. Branch `develop`. All numbers measured with the
tools named; Editor numbers are Mesa software rendering on a 1.5-CPU
VM and are **not** device/browser FPS. Draw-call/triangle counts
transfer to WebGL; frame ms does not.

## Before (v1.0.1, Phase 1 audit + PerfProbe label=before)

Editor Play mode 640×480, StartGameplay, Gas held via real dispatched
pointer press, 120 frames, ProfilerRecorder:

- Draw calls 3,348–4,784 (audit driving sample 3,817–5,102)
- Batches 2,076–3,083; SetPass 283–488
- Triangles/frame 1.59–2.06 M; vertices 1.29–1.53 M
- Shadow casters (recorder) 4,930–7,048
- Scene: 7,900 renderers, 6,104 enabled+active, 5,731 shadow
  casters, 303 LODGroups, **2 cameras** (minimap re-rendered the
  full city at 512² every frame)
- Shadows 2048 / 130 m / 4 cascades; all 1,679 meshes Read/Write on
- WebGL build 17.44 MB; APK 59.3 MB

## After (v1.1.0, this milestone)

Same scene after chunk merging (432 chunk meshes, 1,842 renderers
merged), LOD-level merging (332 meshes, 720 renderers merged),
shadow-caster budget (2,499 casters off), static minimap:

- Enabled+active renderers **6,126 → 4,314** (Optimize pass count;
  PerfProbe scene count 4,345 incl. runtime-spawned)
- LOD0/non-LOD enabled renderers **6,013 → 3,757** (validator;
  LOD1+ excluded — culled by LODGroup at runtime)
- Shadow casters **5,763 → 2,479** (Optimize pass; PerfProbe 2,500)
- Cameras **2 → 1** (minimap camera removed; static 512 px map
  texture + route dots)
- Frustum-visible at gameplay camera (PerfProbe CountVisible,
  measured 2026-12-13): **1,665 renderers, 1.78 M triangles**
  (LOD0 upper bound before SRP batching; chunk meshes count whole
  when any part is visible, so this overstates drawn triangles)
- Quality presets now genuinely differ (Low 0.65 render scale /
  35 m shadows / 1024 / 1 cascade / MSAA1 / HDR off; Medium 0.85 /
  65 m / 2048 / 2 / MSAA2; High 1.0 / 110 m / 2048 / 4 / MSAA4),
  plus adaptive quality with hysteresis
- Mesh Read/Write off for generated + imported meshes; unused
  packages removed (InputSystem, Visual Scripting, Purchasing,
  Analytics, XR, AI Navigation, Timeline, Tilemap, …)
- WebGL build **14.75 MB** Brotli (was 17.44 MB), 0 errors
- Editor frame ms (software render, label=after): avg 21.3,
  median 16.6, p95 58.5 over 120 frames — not a device number
- GC allocated/frame while driving: 15–23 KB in early frames,
  ~0.2 KB by frame 120 (PerfProbe) — early-frame allocation is a
  known issue (see KNOWN_ISSUES.md)
- Browser (Firefox 162 headless, Xvfb, software WebGL): cold load
  to menu 6–10 s on localhost; rAF 2.9–4.0 FPS software-rendered —
  not representative of any real GPU

## Honest gaps vs brief Phase 16 budgets

- Visible draw calls are still far above the 150–250 medium target:
  1,665 frustum-visible renderers before batching. SRP Batcher
  reduces SetPass, but this milestone did not reach the budget.
  Next lever: merge Intersections/traffic-light statics and
  EnvironmentDetailing parts that are not BatchingStatic-flagged,
  and/or larger spatial chunks with distance culling.
- Visible triangles 1.78 M (upper bound) vs 250–500 k medium
  target: chunk granularity (44 m) and skyline/hills dominate.
- No baked lightmaps (chunk meshes have no UV2; bake infeasible on
  this VM in milestone time) and no occlusion-culling bake —
  documented fallbacks in RECONSTRUCTION_V1_1.md.
- No real-device or real-GPU browser FPS measured. 30-minute
  stability test not run.
