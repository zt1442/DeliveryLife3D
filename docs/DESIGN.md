# Design — GDD v0.2 requirement → implementation status

Status key: Implemented = code + authored content present and validator/harness checked. Partial = functional core, reduced fidelity/scope. Expansion = GDD later-phase, stub-free simulation or deferred. UNVERIFIED = not yet proven in Editor/device.

| GDD requirement | Status | Notes |
|---|---|---|
| Landscape offline single-player Unity URP, adult courier, bicycle start | Implemented | 1920x1080 scaler, landscape autorotate, blue-uniform courier + red bag + helmet |
| Core loop receive→accept→collect→travel→deliver→reward→upgrade | Implemented | OrderManager state machine, phone/orders, GPS, settlement, shop |
| One neighborhood district, modular roads/intersections/sidewalks, houses/apartments, 2 restaurants, shops, park, garage | Implemented | 16 intersections, 25 blocks, park+fountain, parking, garage, HQ; 8,744 scene objects (polished slice rebuild) |
| Traffic lights coordinated mutually-exclusive phases + amber/all-red | Implemented | 8/2/1s cycle, phase offsets, harness mutual-exclusion test |
| NPC cars lane-following, stop at red, spacing, yield, recovery | Implemented | 208-node right-hand lane graph, pooled, distant 5Hz; play-mode behavior UNVERIFIED |
| Pedestrians sidewalks + crossings | Implemented | 8 sidewalk routes, curb wait at signals, pooled |
| Order generation reachable, deadline from route | Implemented | Distinct real points, clamp(dist/6.5*1.6+30,60,300)s, BFS 208/208 |
| Pickup/handover interact, package, timer, success/failure | Implemented | Stop-in-zone checks, expiry pays 0 |
| Settlement exact: 120+25+20, fines 20/15/25/15/30/10, floor 0, fail 0 | Implemented | Harness: 165 clean, 125 one red, floor, failed 0 |
| Violations dedup/cooldown, immediate feedback, itemized | Implemented | 5s cooldown (collision 3s), toast + success-screen itemization |
| XP/reputation/stars, levels | Implemented | 50 XP/delivery, level=1+XP/500, level-up screen |
| Vehicles bicycle→drone GDD prices, capacities | Implemented | 0/1500/4000/8500/18000/35000/60000; arcade driving, drone hover |
| Upgrades handling/braking/storage/durability/energy | Implemented | 5 stats x5 levels, cost 200*(lvl+1) |
| Customization outfits/helmets/bags/paint | Partial | Cycling options + paint preview; visual swap limited to paint/bag color |
| Districts locked/unlock (6) | Partial | Configs, map, unlock purchase/screen; only neighborhood geometry built (others = expansion content) |
| Business HQ/employees/passive capped | Implemented | Hire cap by HQ level, 8h cap, gross/costs/net screen, harness cap test |
| Drone management | Partial | Dispatch simulation, battery; player-flyable drone vehicle included |
| Achievements/missions | Implemented | 14 achievements, 7 missions, grant-once |
| 34 UI screens, palette, safe areas, persistent listeners | Implemented | Validator 61/61: 34 screens, persistent listeners, 100 UI sprites (95% images sprited, icons 261/261), contact_sheet_34.jpg inspected round 2 |
| HUD minimap/GPS arrow/marker, touch + keyboard | Implemented | Heading-up minimap RT, joystick+buttons, WASD/Space/E/M/C/Esc |
| Audio mixer groups, original cues, persisted volumes | Partial | Procedural original cues, 5 volume groups persisted; AudioMixer asset not authored (direct volumes) |
| VFX pooled, reduced motion | Implemented | Confetti/coins/warning/dust/sparkle/ring pools |
| Save versioned atomic+backup+migration, anti-duplicate | Implemented | Harness roundtrip + v1→v2 + anti-duplicate + recovery screen |
| Tutorial/onboarding, help replay | Implemented | 6-page tutorial, generous first flow, Help screen |
| Accessibility: volumes, vibration, reduced shake/motion, sensitivity, left-handed, text+icons | Implemented | Settings screen; color-independent labels on warnings |
| Optimization: pooling, LOD, static, shared materials, quality tiers, 30/60 FPS, <250MB | Implemented (targets UNVERIFIED on device) | Auto quality drop; device FPS/thermal UNVERIFIED |
| Animation clips/IK/blend trees (25-40 clips full-game) | Partial | Procedural courier animation (idle/ride/pickup/handover/celebrate/blink); clip rig = expansion |
| Full-game asset quantities (buildings/vehicles/icons/audio counts) | Expansion | GDD estimates, not MVP; current: 49 prefabs, 94 materials, 100 UI sprites |
| Weather/day-night, rush hour, cloud save, monetization | Expansion | Not in MVP per GDD; monetization undecided, none implemented |
| QA acceptance tests | Implemented | Harness 63/63, Validator 61/61 (2026-12-12 slice verification); device/store checks UNVERIFIED |

Gates: design approved (Harry GDD), implementation approved (Harry 2026-12-12), Visual Fidelity + Architecture: editor evidence above, final PASS pending Harry review/playtest; release approval pending Harry.

## Polished vertical slice verification (2026-12-12)

Harry rejected prototype quality; slice pass redesigned menu/HUD with
custom sprite controls (100 sprites, 9-slice panels/pills), shaped-geometry
courier/bicycle/buildings/props (MeshFactory), elevated follow camera
(10.7m, pitch 36.7deg, FOV 52), road-based GPS ribbon+chevrons+beacon+
minimap route dots, procedural music/SFX (62 cues), pooled VFX composites.
Evidence: Logs/verify/ (validator 61/61, harness 63/63), Screenshots/
feature set + screens/ (34) + contact_sheet_34.jpg inspected in 2
render-compare-fix rounds, Screenshots/recording/gameplay_recording.mp4
(14s edit-mode scripted drive; true PlayMode/device recording pending).
Honest limits: courier animation procedural (not clip rig), only
neighborhood geometry (5 districts = configs), customization visual swap
limited, audio volumes direct (no authored AudioMixer asset), device
FPS/touch/thermal UNVERIFIED until Harry tests APK.
