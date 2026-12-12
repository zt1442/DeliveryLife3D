# Architecture — Delivery Life 3D

Namespace `DeliveryLife` (runtime), `DeliveryLife.EditorTools` (editor). Authored scene/prefabs only: `SceneBuilder` (Editor) generates and serializes the city scene, prefabs, materials, ScriptableObjects and the 34-screen UI canvas with persistent listeners. Runtime only instantiates authored prefabs through pools.

## Modules
| Module | Responsibility |
|---|---|
| Core | Enums, GameEvents bus, Palette, ObjectPool<T>, GameConfig/VehicleConfig/DistrictConfig SOs, GameBootstrap (init order, pause, quality), PerformanceMonitor (auto quality) |
| Data | SaveData v2, SaveService (atomic write + backup + migration + recovery flag), SettlementCalculator (pure, harness-tested) |
| Economy | Cash/XP/levels, vehicle/upgrade/district purchases, employees/business, capped passive income, anti-duplicate settlement |
| Orders | Order state machine, reachable generation, deadline from route distance, pause-aware timer, pickup/handover validation |
| Traffic | Coordinated signal phases (mutually exclusive), lane graph, pooled NPC cars (stop at red, spacing, yield, recovery, distant 5 Hz), pedestrians on sidewalk routes |
| Player | Arcade VehicleController (7 vehicles, drone hover), InputReader (touch+keyboard), CameraRig (elevated follow/orbit/zoom/recenter/shake), CourierAnimator (procedural), GpsGuide (arrow/route/marker) |
| Violations | Dedup/cooldown tracker; stop-line, sidewalk, parking, lane/speed/wrong-way, collision detection zones |
| UI | UIManager stack/modals, 34 screens, HUD + minimap + touch controls, event-driven refresh |
| Audio | Procedural original cues, pooled sources, Music/SFX/Vehicle/Environment/Voice volumes persisted, music states |
| VFX | Pooled particle effects, reduced-motion aware |
| Business | HQ/employees/drone dispatch simulation, achievements/missions |

## Optimization
Pooling everywhere dynamic; shared materials; static city; LODGroups; MaterialPropertyBlock for lamps/paint (no material clones); non-alloc physics (SphereCastNonAlloc); cached components; no LINQ/alloc in Update hot paths; 10 Hz GPS, 4 Hz timer UI, 5 Hz distant AI; quality Low/Med/High (shadows, LOD bias, pixel lights, AA, traffic population, 30/60 FPS target); auto quality drop under sustained <24 FPS.

## Persistence
Versioned JSON, atomic tmp→replace with .bak, v1→v2 migration, settled mission IDs prevent duplicate payout, save on transactions/settlement/backgrounding. Corrupt main falls back to backup and shows Save Recovery — progress is never silently erased.

## QA
SceneValidator (wiring/content counts/GDD prices), QAHarness (GDD acceptance tests as pure-logic + graph checks), ScreenshotTool. Device profiling, store readiness: UNVERIFIED.
