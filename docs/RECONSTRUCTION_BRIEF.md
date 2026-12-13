# Delivery Life 3D — Reconstruction Brief (Harry, 2026-12-13)

Primary target: Unity WebGL browsers; Android retained. Existing build judged a
basic technical prototype; deliver professionally designed, responsive, polished,
optimized game. No placeholder scripts/primitives as final quality.

## Phases
1. Audit first: backup/checkpoint, inspect project+GDD v0.2, placeholders,
   incomplete systems, UI/controller/camera problems, rendering/CPU/GC costs,
   WebGL unsupported deps, duplicates. Build/profile baseline with real numbers
   (FPS, frame time, draw calls, triangles, memory, load time, build size).
   Never invent profiling results.
2. Research free assets before creating: Kenney, Quaternius, Poly Pizza, KayKit,
   Unity Asset Store, Poly Haven, ambientCG, Mixamo, OpenGameArt, itch.io,
   Freesound, Sonniss, Google Fonts. City/buildings/restaurants/roads/signals/
   furniture/vegetation/vehicles/courier/pedestrians/packages/animations/UI/
   audio/fonts. Evaluate quality, style, polys, materials, textures, animation,
   URP/WebGL, commercial license, availability. Asset register: source URL,
   author, license, attribution, filename, modifications. No pirated/ripped
   assets; never claim a download/import that did not succeed.
3. Custom Blender assets only where free assets unsuitable: headless Python/
   BMesh real mesh ops (extrude/inset/bevel/subdivision/mirror/topology/UV/
   baking/simplification), master+runtime models, LOD0/1/2, clean FBX, saved
   .blend sources, multi-angle renders inspected before Unity import.
4. Environment: modular consistent neighborhood — houses, apartments, pizza/
   burger restaurants, cafés, supermarket, offices, park, garage, roads,
   intersections, sidewalks, curbs, crossings, signals, streetlights, benches,
   bins, fences, trees/bushes/flowers, parking, signs. Designed placement,
   landmarks, varied heights/roofs/storefronts/colors. Authored scenes/prefabs
   for baking/static optimization. One polished neighborhood first.
5. Controller: diagnose input/physics/timing/rigidbody/camera/GC causes.
   WASD/arrows/touch joystick+accel/brake/mouse camera/gamepad optional.
   Input in Update, physics FixedUpdate, camera LateUpdate/Cinemachine.
   Interpolation, smooth accel/decel/brake, speed-sensitive steering, turning
   radius, dead zones, filtering, ground/slope, stable collision, mount/
   dismount, reverse, wheel rotation, pedaling, leaning. Arcade handling,
   ScriptableObject configs per vehicle (bicycle/e-bike/scooter/motorcycle/
   car/van/drone). Test frame rates; focus loss/tab switch/pointer cancel safe.
6. Camera: third-person, Cinemachine if compatible; smooth follow/rotation,
   collision avoidance, recentering, vehicle profiles, limited zoom, optional
   shake, low-FPS stable. Start FOV 55–65, distance 5–8 m, height 3–5 m,
   angle 30–45°, damping 0.2–0.5 s. See courier/road/signals/intersections;
   no building clipping.
7. UI/UX: redesign all 34 GDD screens, unified design system (typography,
   icons, rounded panels, palette, hierarchy, spacing, responsive, button/
   hover/pressed/disabled/loading/empty/error/confirm states, sound). Poppins/
   Nunito Sans or licensed font. Reusable components/prefabs. Cinematic menu,
   logo, prominent Play. HUD: cash, level, timer, objective, distance, minimap,
   GPS, contextual interaction, circular joystick, accel/brake, smartphone,
   pause, traffic warning; hide irrelevant controls, no clutter. Desktop
   keyboard/mouse priority, mobile touch; responsive scaling/aspect/safe area/
   resize/fullscreen. Wireframes before final UI; inspect in browser build.
8. Gameplay: preserve GDD. Order lifecycle receive→accept→restaurant→collect→
   customer→deliver→reward→upgrade. Road-graph A* GPS (not straight line),
   route arrows, markers, pickup/customer zones, recalculation, instructions,
   collect/handover animation, feedback, success/failure. Deadlines allow
   legal travel/signals/interaction. Preserve progression/economy/fines/
   upgrades/business/drone. No duplicate rewards/invalid transitions.
9. Rendering: frustum culling, accurate bounds, clip planes, layer culling
   distances; occlusion culling only if measured beneficial; LOD0/1 (40–60%)/
   2 (10–20%)/billboard-cull; GPU instancing, shared mesh/material, SRP
   Batcher, spatial-chunk static batching (not whole city one mesh); texture
   atlases, 256–512 props, 512–1024 buildings/vehicles, ≤2048 hero/atlas,
   mipmaps, no Read/Write, browser compression; baked lighting, light probes,
   sparing reflection probes, one directional light, limited realtime lights/
   shadows, baked AO, low-quality effect cuts.
10. CPU/physics/NPC: pooling (traffic/peds/packages/particles/notifications/
    floating text/interactables), cached refs, no scene searches, staggered
    updates, low allocations, no per-frame NPC pathfinding, near/medium/far NPC
    simulation levels, simple colliders, collision matrix, non-alloc queries,
    sane physics timestep.
11. Streaming: district chunks, load current+nearby, preload, unload distant,
    additive scenes/Addressables if apt, mission state safe, async loading.
12. UI performance: separate dynamic/static canvas, text update on change,
    TMP appropriately, raycast targets off non-interactive, avoid nested
    layouts, pool list entries, sprite atlases, hidden screens disabled, no
    fullscreen blur, static/road-graph minimap (no second full city camera
    unless profiled acceptable).
13. Audio/animation/VFX: licensed music/UI/order/bicycle/engine/traffic/
    footsteps/package/reward/warning/purchase/level-up; mixer channels,
    compression, voice limits, pooled sources, browser autoplay after user
    interaction. Real animation clips/blend trees/culling. Pooled VFX: pickup,
    delivery, coins, level-up, dust, brake, purchase, unlock; low overdraw.
14. WebGL: lightweight URP Forward, evaluate HDR/MSAA/depth/opaque/shadows/
    lights/post/render scale/shader variants; Low/Medium/High presets; WebGL2
    shaders, no compute/native/Android APIs; IL2CPP stripping verified; remove
    unused packages; Brotli/Gzip + correct headers/HTTPS/caching; lazy load;
    measured WASM memory; browser save persistence across reload; HTML loading
    page with real progress/errors/fullscreen.
15. Adaptive quality: rolling frame-time monitor, hysteresis/cooldown, reduce
    render scale/shadows/NPC density/particles/LOD/VFX, gradual restore,
    manual preset, never remove mission objects/signals/nearby NPCs.
16. Targets (initial, profile-adjusted): desktop 60 FPS/16.7 ms, low-end
    stable 30 FPS/33.3 ms; draw calls 100–150 low, 150–250 medium; visible
    triangles 100–250k low, 250–500k medium; minimal recurring allocations,
    no memory growth/spikes; compressed download 30–60 MB where practical.
    No optimization claims from poly counts or Editor FPS alone.
17. Browser testing: real WebGL build, correct local/test server; Chrome/Edge/
    Firefox/Safari/Android Chrome/iOS Safari as supported/available. Cold/
    cached startup, loading, keyboard/touch/camera/resize/fullscreen/tab/
    focus/audio/missions/signals/rewards/save/districts/memory/long session/
    quality settings. Profiler/Frame Debugger/Memory Profiler/devtools/build
    reports; avg+1% low FPS, frame percentiles, memory, load, download size;
    30-min stability; document hardware/OS/browser versions.
18. Quality review each stage: checkpoint, screenshots, recording, GDD and
    reference comparison, profile, fix, retest, document. Feature complete
    only when function+appearance+performance+UX verified.
19. Deliverables: project, optimized WebGL, hosted test URL if available,
    Android APK, Blender sources, asset register/licenses, UI designs, prefabs,
    LODs, quality profiles, before/after performance, browser compatibility,
    GDD compliance, known issues, recordings, screenshots of all screens,
    technical docs.

## First milestone (only scope until Harry approves)
One polished optimized playable neighborhood: professional courier + bicycle,
smooth controls, third-person camera, two detailed restaurants, residential
buildings, roads/signals, moving vehicles/pedestrians, complete delivery
gameplay, professional HUD + main menu + delivery result, SFX, VFX, baked
lighting, LODs, pooling, culling, browser saving, actual WebGL deployment.
Expand districts/vehicles/business only after approval.

Rules: research before replacing; no unlicensed/incompatible assets; no
placeholder primitives final; no hiding controller problems with camera
smoothing; no blind optimization; no removing gameplay for FPS; no paid deps;
preserve working gameplay/saves; honest limits; no browser claims untested.
