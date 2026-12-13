# Reconstruction v1.1 — Vertical Slice Implementation (Task B)

Status: **code complete, scene regeneration interrupted by Unity
license loss (exit 198) during BuildAll.** Compile verified clean
(0 errors) before BuildAll. BuildAll reached the Optimize pass
(shadow budget casters off=2499, 192+ chunk meshes created, prefabs
128, UI 34 screens, pedestrian animator idle/walk found, clips
stripped) before the VM/license interruption; generated scene/
prefabs/meshes were restored to HEAD so the repo is not left
half-generated. **Next step after license reactivation: rerun
SceneBuilder.BuildAll, then SceneValidator, QAHarness,
RealDragPlayModeTest, PerfProbe (label=after), ScreenshotTool.Capture.**
Do not ship the restored v1.0.1 scene with v1.1 code as v1.1.0.

## Measured baseline (before, same method as audit)
Editor Play mode, 640×480, Mesa software rendering, StartGameplay,
Gas held via real dispatched pointer press, 120 frames,
ProfilerRecorder (Assets/Editor/PerfProbe.cs, Logs/perf_before.txt):
- Draw calls 3,348–4,784; batches 2,076–3,083; SetPass 283–488
- Triangles/frame 1.59–2.06 M; vertices 1.29–1.53 M
- Shadow casters (recorder) 4,930–7,048
- Scene: 7,900 renderers, 6,104 enabled+active, 5,731 casters,
  303 LODGroups, 2 cameras
- Frame ms avg 315 (Editor software only — not a device/browser FPS)
Audit driving sample for reference: 3,817–5,102 draw calls,
1.71–2.17 M tris. After-numbers pending BuildAll rerun.

## What changed (by area)

### Performance P0
- Chunked static merging (SceneBuilder.Optimize): static city
  renderers outside LODGroups combined by 44 m chunk + material +
  shadow mode; originals disabled, colliders/scripts untouched.
  Crosswalk/lane/sidewalk/prop quads collapse into chunk meshes.
- Shadow budget: flat (<0.25 m) and small (<1 m) renderers stop
  casting (2,499 casters off in the interrupted run).
- Static minimap: builder-drawn 512 px map texture, north-up,
  player-centred 110 m uvRect follow + route dots + rotating arrow.
  Minimap camera + discs removed (was a second full city render).
- Quality presets genuinely differ (runtime clone of URP asset):
  Low 0.65 render scale / 35 m / 1024 / 1 cascade / MSAA1 / HDR off /
  soft off; Medium 0.85 / 65 m / 2048 / 2 / MSAA2 / HDR+soft;
  High 1.0 / 110 m / 2048 / 4 / MSAA4 / HDR+soft. Authored RP assets
  set to Medium/High base values; depth+opaque textures off.
- Mesh Read/Write: imported models readable during build, set
  non-readable at end of BuildAll (re-enabled at start); generated
  MeshFactory/chunk meshes m_IsReadable=false. Pending verification
  in the rerun (scene must render after reload — validator/playtest).
- Unused packages removed from manifest: InputSystem (legacy Input
  adopted, activeInputHandler=0), Visual Scripting, Purchasing,
  Analytics, Multiplayer Center, XR legacy, AI Navigation, Timeline,
  Tilemap, Collab Proxy + unused builtin modules (terrain, cloth,
  vehicles, video, VR/XR, wind, physics2d, unityanalytics).
  Compile verified after removal. NOTE: removing InputSystem while
  activeInputHandler was "Both" hung batchmode; handler is now 0.
- Texture audit: ThirdParty colormaps get mipmaps + compression +
  ≤1024 max; UI sprites unchanged (mip-off ≤512 is correct for UI).
- Camera far plane 340→260 m, fog 120–300 m. LODGroups retained for
  buildings/trees (303). Layer culling distances not used: chunk
  frustum culling + LOD + shadow budget cover the measured cost;
  reassigning layers would risk camera/collision masks.
- GPU instancing not enabled: SRP Batcher + merging is the chosen
  path (instancing would fight the batcher and paint property blocks).
- Light probe grid authored (162 probes). Baked lightmaps NOT
  attempted: chunk meshes have no UV2, lightmap bake in this VM
  (1.5 CPU, software rendering) would take very long and risk the
  milestone; skybox ambient + probes + limited realtime shadows is
  the documented fallback. Occlusion culling not baked: chunk
  frustum culling + LOD measured first; bake cost/benefit unproven.

### Controller
- Frictionless capsule kept (regression-critical).
- Per-vehicle handling in VehicleConfig for all 7 vehicles: grip,
  reverse cap, wheel radius, steering lock, wheelbase, coast
  deceleration, throttle curve.
- Turning-radius yaw model (v·tan(lock)/wheelbase, capped by
  turnSpeed × speed factor), acceleration taper near vmax, coast
  vs brake rates, throttle curve (instantaneous, no added latency).
- Input: axis dead zone 0.12 with rescale, gamepad left stick via
  legacy axes + A/B/LB/X/Y/Start buttons, focus-loss/pause clears
  all touch+stick state. Input Update / physics FixedUpdate /
  camera LateUpdate separation unchanged.
- Front-wheel set cached (no linear Contains per wheel).

### Camera
- Brief framing: distance 6.9 m, height 4.0 m, pitch 35.5°, FOV 60.
- Vehicle profiles: car ×1.22 distance/FOV−2, van ×1.32/−2,
  motorcycle ×1.08, drone ×0.9/+2, bicycle/e-bike/scooter default.
- Mouse drag orbit (LMB not over UI, or RMB), scroll/pinch zoom
  limited 4.5–11 m, spherecast collision pull-in (existing),
  auto-recenter after manual hold (existing), SmoothDamp damping.

### Environment / restaurants / characters
- Both restaurants dressed with Kenney Food Kit (pizza/burger/fries/
  soda/coffee/hot-dog/bags/pizza-box stacks on tables, counter,
  staging), Furniture Kit (kitchenBar counters, stools, round table,
  chairs, potted plants), KayKit bench/bush/firehydrant/streetlight/
  dumpster. Signage/awning/menu boards/outdoor seating already
  authored; props add the detail layer.
- Pedestrians: Kenney Mini Characters ×4 variants (2 skinned
  renderers, idle/walk Animator, clips stripped to 2), pooled
  round-robin, Animator culling + existing 5 Hz distant sim.
  Replaces ~70-renderer authored pedestrian (×14 pooled).
- Courier: authored kept (pedals in sync with crank, helmet/bag,
  hands on bars). Kenney Mini has no pedal clip; Quaternius rejected
  (3.4 m, 6 mats, 6.5k tris, style clash). Evaluation numbers in
  Logs/asset_probe.txt. Screenshot comparison pending rerun.
- Bicycle: front delivery basket (merged slats), water bottle,
  spoke reflectors added; frame/wheels already merged parts.

### UI
- Poppins Regular/SemiBold/ExtraBold everywhere (legacy Text, real
  weights). TMP decision documented in UI_RECONSTRUCTION.md.
- HUD on its own dynamic canvas; raycast targets off decor;
  touch controls hidden on desktop (editor keeps them for tests);
  version label v1.1.0; credits updated. Wireframes in
  docs/UI_RECONSTRUCTION.md.

### Gameplay / save
- Order loop unchanged; RealDragPlayModeTest extended with real-tap
  accept → GPS road route → pickup → reroute → handover → result
  screen + cash increase + version check (vehicle positioned at
  zones between legs; driving verified by real drag phases).
- WebGL save persistence: SaveService.FlushToDisk() after every
  save → Assets/Plugins/WebGL/SaveSync.jslib FS.syncfs(false)
  IndexedDB flush. Browser reload test belongs to Task C.

### Audio / VFX / adaptive
- Pooled one-shots + music crossfade already present; mixer groups
  remain optional fields (no authored AudioMixer asset — volumes
  applied directly, documented partial). Browser autoplay: music
  deferred until first pointer/key interaction on WebGL.
- VFX pooled already (pickup/delivery/coins etc.).
- Adaptive quality: drop below 24 FPS sustained 4 s; restore above
  55 FPS sustained 10 s, one level at a time, never above the
  player's manual preset cap; cooldown 12 s hysteresis.

### WebGL config
- Brotli + decompression fallback + data caching, custom loading
  template (Assets/WebGLTemplates/DeliveryLife: real progress bar,
  error box, fullscreen button, DPR cap 1.5), WASM memory
  64 MB initial / 1024 MB max, IL2CPP Medium stripping + link.xml
  preserving Assembly-CSharp (reflection UI handlers + JSON),
  stripUnusedMeshComponents on.

## Verification done / pending
Done: compile 0 errors (AssetProbe run EXIT=0 after package
removal); asset probe numbers; before perf probe; BuildAll partial
(prefabs/UI/optimize start) before license interruption.
Pending (license): BuildAll complete, SceneValidator (extended:
2 canvases, static minimap, renderer/caster budgets, Poppins,
version, pedestrian variants/controller), QAHarness (camera spec
updated), RealDrag (stick/Gas/stick+Gas + delivery loop),
PerfProbe after, screenshots (menu, HUD, both restaurants,
courier/bicycle, result, neighborhood wide) + visual inspection.
Keyboard W cannot be injected into legacy Input in batchmode;
WASD shares the StepInput axis path covered by harness sims —
honest gap, browser test in Task C should confirm.
