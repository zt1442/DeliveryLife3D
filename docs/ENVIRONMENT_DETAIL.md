# Environment Detailing — Delivery Life 3D

Denser, richer neighbourhood pass. Authored only: Editor
SceneBuilder places everything; no runtime generation. The single
runtime piece is `Assets/Scripts/Environment/AmbientLife.cs` drifting
authored clouds and circling authored bird flocks (no allocations).

## Files
| File | Change |
|---|---|
| `Assets/Editor/SceneBuilder.Environment.cs` | **New.** Kenney prefab wrapping, facade detail, authored env prop prefabs, road/sidewalk/furniture/block/park/skyline placement, ambient particles. |
| `Assets/Scripts/Environment/AmbientLife.cs` | **New.** Cloud drift + bird flock circling/wing flap. |
| `Assets/ThirdParty/Kenney/**` | 53 CC0 FBX + 4 colormaps + pack licenses, with `.meta` files (see ASSET_CREDITS.md). |
| `Assets/Editor/SceneBuilder.Prefabs.cs` | 2 hooks: env materials before buildings, env prefabs after props; `AddFacadeDetail` call in BuildingShell. |
| `Assets/Editor/SceneBuilder.City.cs` | 2 hooks: `BuildEnvironmentDetailing` after slice dressing; block building pool widened 10 → 29 entries. |
| `docs/ASSET_CREDITS.md`, this file | Credits + notes. |

No joystick/input/vehicle/HUD/QAHarness files touched.

## What was added
- **Buildings**: pool now mixes authored variants (ApartmentCoral/Sage,
  HouseButter/Rose, OfficeSlate, ShopBakery) with Kenney suburban
  houses, commercial blocks and towers. Every BuildingShell building
  gains merged facade detail: AC units with fan discs, shutters,
  ground-floor awnings, drainpipes, wall mailbox + number plaque,
  front shrubs (tall blocks), roof solar panels, antenna or satellite
  dish, front roof railing on balcony blocks.
- **Street furniture** (~88 slots + ~36 street trees estimated from the
  placement loops): bus stops, billboards (2 colours), market stalls,
  bike racks with parked bicycles, hydrants, benches, bins, planters,
  flower beds, hedge rows, fences, street signs, vending machines,
  phone booths, newspaper boxes, street clocks, dumpsters, parasols,
  bollards, nature bushes/flowers/grass — on every avenue sidewalk
  outer edge, skipping crossings, delivery points (4.2 m) and the
  spawn camera clearance for tall props.
- **Road surface** (merged, one draw call per material): asphalt
  patches, cracks, drain grates, extra manholes, painted yellow/red
  curbs, stop bars, lane arrows, tactile paving, corner bollards.
- **Sidewalks** (merged): expansion joints + alternating outer paving
  bands (brick/concrete/stone).
- **Blocks**: hedge/fence frontage, corner flower beds + nature trees,
  stone paths, and a rotating feature per block (market stall,
  billboard, parked car + cone, dumpster + bike rack, bus stop).
- **Construction clusters** x4: fence, barrier, work light, dumpster,
  cone lines. **Power poles + sagging wires** along west/north avenues.
- **Parking lots**: extra parked Kenney cars (sedan/taxi/SUV/van/
  delivery), speed bumps, cones, bike rack.
- **Park**: gazebo, slide, swing set, picnic tables + parasol, market
  stall, bike rack, street clock, palms/oaks, planting ring (rocks,
  bushes, flowers, grass, mushrooms, stump), hedges/fences, ducks on
  the fountain rim.
- **Sky**: 42-building distant skyline ring (Kenney low-detail +
  towers) outside the boundary, 9 hills, 14 drifting clouds,
  3 bird flocks x5 with flapping wings.
- **Particles** (authored, looping, max 140 each): fountain sparkle,
  park leaves, park petals, spawn-avenue pollen.

## Performance / size
- Shared materials throughout (+24 env palette, 5 Kenney colormap,
  1 particle). Merged road/sidewalk/facade detail = few draw calls.
- Kenney buildings/trees/cars get LOD1 silhouette boxes (existing
  AddLod thresholds 0.30/0.06); everything placed static except
  clouds/birds/particles. Parked cars are static dressing, not pooled
  traffic (NPC system unchanged).
- Third-party payload ~3.1 MB; previous APK 56 MB, far under 250 MB.

## Integration (coordinator, license now active)
1. Open project (imports 53 FBX + colormaps; `.meta` files provided,
   ModelImporter defaults fill in — builder sets scale/material/
   collider/LOD itself, and falls back to an authored silhouette with
   a `[SceneBuilder] Kenney model failed to load` warning if any FBX
   fails, so BuildAll cannot break on import).
2. `SceneBuilder.BuildAll` → check log: `Kenney prefabs built,
   fallbacks=0`, `Street furniture placed: N`, prefab/material counts.
3. `SceneValidator.Validate`, `QAHarness.Run`.
4. Screenshots: spawn avenue both directions, bus stop, market stall,
   billboard, park (gazebo/playground/fountain), parking lot parked
   cars, skyline from a high camera, Kenney house/commercial block
   close-ups (scale/orientation check — FBX front axis assumed +Z
   after Unity import; rotate in `KenneyPrefab` if a pack faces -Z),
   power-line avenue, construction cluster.
5. Rebuild WebGL + APK, check size and on-device FPS.

## Verification done without Editor
- Roslyn compile of all 89 project scripts (Scripts + Editor) against
  Unity 6000.0.85f2 module DLLs: **pass**, 1 pre-existing warning
  (StopLineZone.light hides Component.light).
- Static audit: every material name referenced in the environment
  builder is defined; every placed prefab name is built; block pool
  names all exist.
- Kenney pack licenses read from downloaded License.txt files (CC0);
  model bounds measured from the packs' GLB twins to set scales.

## Unverified (needs Editor/device)
FBX import orientation/scale in Unity, colormap UV colours, LOD
silhouette fit, visual density/collisions with pedestrian routes,
shadow cost of added props, particle look, bird/cloud motion,
device FPS, final APK size.

## Verification outcome (2026-12-12/13, Logs/verify2/)
BuildAll fallbacks=0, objects=9852, prefabs=125, street furniture=80;
Validator 61/61, Harness 71/71. FBX orientation is correct after the
target-height normalization fix in KenneyPrefab (raw import units
varied per pack and first rendered houses at 780 m). Screenshots
Screenshots/env_*.jpg inspected; LOD thresholds lowered so silhouettes
no longer appear as slabs at mid-distance; gazebo/slide moved clear
of park trees. WebGL + APK rebuilt and verified (see DESIGN.md).
Device FPS/touch remain UNVERIFIED.
