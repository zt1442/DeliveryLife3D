# Delivery Life 3D — Art Polish (Workstream B: Character + City + Lighting)

Code-only pass; **not visually verified** (Unity license inactive during the
pass). Everything below needs one integration rebuild + screenshot check:
`SceneBuilder.BuildAll`, then `SceneValidator.Validate`, then screenshots of
menu backdrop, spawn ride, Pizza Palace front, customer house, courier face
(helmet on/off), bicycle side view, car/van, park fountain.

## Files changed

| File | Change |
|---|---|
| `Assets/Editor/MeshFactory.cs` | **New.** Shaped-geometry factory (below). |
| `Assets/Editor/SceneBuilder.Prefabs.cs` | Rewritten: buildings, props, courier/pedestrian, vehicles, packages, markers from shaped geometry. |
| `Assets/Editor/SceneBuilder.City.cs` | Lighting/sky/camera/volume overhaul, slice dressing, fountain, boundary trees, hero-building facing, courier seat anchor. |
| `Assets/Editor/SceneBuilder.cs` | Lighting section only (commented `ART POLISH`): soft shadows on, additional-light shadow res 1024. |
| `Assets/Scripts/Player/CourierAnimator.cs` | Rewritten pose-blended procedural animation. |
| `docs/ART_POLISH.md` | This file. |

No UI, GpsGuide, CameraRig, Audio, VFX or QAHarness files touched.

## MeshFactory

Authored geometry replacing raw primitives for hero assets. Every mesh is
saved as an asset under `Assets/Meshes/` and cached by key (shared between
instances, survives prefab/scene serialization). `ResetForBuild()` wipes the
folder at the start of `BuildPrefabs` (BuildAll wipes prefabs first, so no
dangling references).

- `RoundedBox(w,h,d,r,seg)` — beveled box, analytic smooth normals.
- `Lathe(key, profile, seg)` — revolve profile (head, torso, helmet, trunk,
  lamp, hydrant, fountain, tank…), analytic normals.
- `Tube(key, points, r0, r1)` — swept tube with parallel-transport frames
  (limbs, frame tubes, handlebars, straps, branches, exhaust, spouts).
- `TorusX(R, tube, arc)` — ring in YZ plane / axle X (tyres, rims,
  mudguards, collar, brim, wreath).
- `Ellipsoid`, `CapsuleY`, `TaperedY`, `Disc`, `Ring`, `Pyramid`,
  `RoofPrism`, `Extrude` (ear-clipped polygon: car/van side profiles,
  scooter shield, sign board, bench sides, GPS arrow, banner flags).
- `Combine(key, parts)` + `MergeSet` in Prefabs: many small parts grouped
  by material baked into one mesh = one draw call per material. This is
  what keeps window grids, spokes, fences, string lights cheap.

Conventions: forward +Z, up +Y. Materials are the existing matte palette
plus ~30 art materials registered from `BuildArtMaterials()` (hair, iris,
cheek/lip, reflective stripe, window warm/cool, interior glow, flowers,
water, mirror glass…).

## Courier (~1.79 m adult)

Segmented rigid parts parented to bones (chosen over skinning: reliable
with procedural pivot animation, no weight painting, cheap):

```
Courier
└─ Body (hips, y .92) ─ Spine ─ Head (face, eyes/iris/pupil/glint, brows,
│                                 nose, smile tube, cheeks, ears,
│                                 EyelidL/R blink pivots, Hair group,
│                                 Helmet group: shell/brim/stripe/vents/
│                                 visor/straps/buckle, fringe peek)
│                      ├─ ArmL/R ─ ElbowL/R ─ HandL/R (palm, thumb,
│                      │                       4 curled fingers merged)
│                      └─ Bag (red backpack: flap, pocket, logo disc,
│                              reflective stripe, side pockets, handle;
│                              shoulder straps live on Spine)
├─ LegL/R (shorts + reflective hem, skin thigh) ─ KneeL/R (shin, sock)
└─ AnkleL/R (sneaker: sole, accent stripe, upper, toe cap, heel, tongue,
             laces)
```

Blue uniform jacket: lathe torso, collar, zipper + pull, reflective chest/
back stripes, logo disc, pockets, sleeve stripes, cuffs. Dark navy shorts,
skin legs, blue/orange sneakers. Layered hair (cap, fringe swoops, side
tufts, back volume) shows when not riding; helmet shows while riding
(`CourierAnimator.ApplyHelmet`).

Pedestrian reuses the same builder (trousers, no bag/helmet, own colours).

### Animation states (`CourierAnimator`, API unchanged + Walk/Brake)

Pose targets computed per frame, exponentially damped (legs faster than
torso/arms) — no snapping between states.

- **Idle** — breathing, weight sway, look-around, blink.
- **Walk** — stride swing, knee bend on swing-through, arm counter-swing,
  bob, body roll/yaw, bag sway.
- **Ride** — circular pedal legs (hip/knee/ankle phased, shoe kept level),
  torso lean grows with speed, hands on bars, head counter-lean + look
  into turns, steering roll, bar vibration. Bicycle/e-bike **crank rotates
  in sync** with pedal phase (found via sibling `VisualRoot`, null-guarded).
- **Brake** — timed `Play("Brake")` or inferred from deceleration in
  `SetRideLean`: forward pitch, arms brace straight, hips shift back.
- **Pickup** — bend + two-hand reach. **Handover** — bow + one-hand reach,
  other hand on strap. **Celebrate** — arms up, hops, knee squash.
- Helmet/hair toggle on riding change. Car seat sink: courier lowers
  0.42 m when the Car visual is active (cabin roof < head height), polled
  via sibling `VisualRoot`.

## Vehicles

- **Bicycle / E-Bike** — full tube frame (down/top/seat/head tubes, chain
  + seat stays, fork), spoked wheels (torus tyre + rim, 14 cross-laced
  merged spokes, hub), swept handlebar + grips + bell + brake levers +
  mirrors, saddle, rotating crank/pedals/chainring, chain hint,
  mudguards, rear rack, kickstand, headlamp/reflector. E-bike adds battery,
  motor hub, thicker tyres, delivery box.
- **Scooter** — extruded leg shield, floorboard, rear body, delivery box.
  **Motorcycle** — lathe tank, engine, swept exhaust, tail.
- **Car / Van / NPC cars** — extruded side profile + rounded lower body,
  glasshouse + roof, chrome trim, door handles, bumpers, grille,
  head/tail lights, mirrors, plates, wheel-arch trim, torus tyres with
  hub disc + 5 merged spokes. Van: cargo profile, stripe, side logo discs,
  rear-door lines. **Drone** — rounded body, dome, guarded rotors
  (`Wheel*` pivots), slung package, status lights.
- Contracts kept: wheels named `Wheel*` (`WheelF*` steered), paint-tinted
  renderers named `Body*`, vehicle visual names = `VehicleType` names.

## City slice

- **Buildings** — beveled body, plinth, cornice, parapet + inset roof with
  AC units/vents/water tank, framed window grid merged per material
  (cool glass + ~25% warm-lit, mullions, sills, flower boxes), balconies
  on apartments, entrance with canopy/lanterns/step/mat. LOD1 = silhouette
  + dark window planes. Houses get pitched roofs, dormer, chimney, garden.
- **Hero restaurant** (Pizza/Burger) — big sign board with food icon
  (pizza disc + pepperoni / stacked burger), striped scalloped awning,
  glowing glass front with mullions + interior silhouettes, menu A-boards,
  planters, string lights, outdoor tables/umbrellas/chairs, roof pole sign
  with glowing ball, **pickup ring + post sign** on the pavement.
- **Hero customer house** (`CustomerHouse`, new prefab, placed beside the
  first customer point facing avenue x=22) — porch with posts/railing/
  swing bench, wreath door, house-number plaque, parcel by the door,
  mailbox with flag + letter, picket fence with gate gap, garden.
  Restaurant fronts rotated to face their delivery points (+Z).
- **Props** — layered-canopy tree + pine (new), curved-arm street lamp,
  slat bench on iron sides, arrow signpost, hooded traffic lights
  (`LampR/A/G` kept), lathe hydrant/bin, planter/flower bed/bush (new).
- **Slice dressing** (`BuildSliceDressing`) — bike lane + bike markings on
  the spawn avenue, merged manholes/drains citywide, planters/benches/
  bins/flower beds/hydrants/bushes/trees along slice sidewalks, banner
  with pennant flags across the avenue at spawn, extra props at Pizza
  Palace and the customer house. Park fountain rebuilt (lathe basin, rim,
  upper bowl, water discs, spout tubes). Boundary: rounded hedges + tree
  row inside.

## Lighting / camera / post

Fixes the dark/backlit menu backdrop:

- Sun: warm (1, .95, .85), intensity 2.7, Euler (55°, 32°) — high
  south-west so the north-looking gameplay/menu camera sees lit faces;
  soft shadows, strength 0.62, bias 0.06 / normal bias 1.0.
- Ambient: **Skybox mode** (URP ignores flat ambient), intensity 1.25,
  reflection 0.55; procedural sky brighter (sky #4A90D9, warm green ground
  #8A9A7A, exposure 1.15). Fog #CDE8F5, 150–420 m.
- **Global URP Volume** (`ArtVolume`, profile asset
  `Assets/Settings/ArtVolumeProfile.asset`, authored in
  `BuildArtVolume`): ColorAdjustments (+0.22 exposure, +10 contrast,
  +16 saturation, warm filter), WhiteBalance (+6 temp), Bloom
  (threshold 1.05, intensity 0.32 — only emissive signs/lamps glow),
  Vignette 0.16, Tonemapping Neutral. Main camera
  `renderPostProcessing = true`. Validator's Volume+profile check reads
  `sharedProfile`, which is assigned explicitly.
- Camera defaults aligned to Workstream C spec (validator-asserted):
  offset (0, 6.4, −8.6), lookOffset (0, 1.15, 0), FOV/baseFieldOfView 52.
  `menuFocus`/`garageFocus` (private serialized CameraRig fields) wired
  via SerializedObject to the player transform, so
  `CameraRig.SetMenuShowcase()` orbits courier+bike at spawn with the
  slice dressing/banner as backdrop. (UI-side `MainMenuScreen.backdropRoot`
  / `courierShowcaseRoot` are Workstream A's; nothing in the 3D builder
  needs them.)
- URP asset (SceneBuilder.cs, commented): soft shadows supported,
  additional-light shadowmap 1024; existing 130 m shadow distance /
  4 cascades / 2048 main map kept.

## Counts (estimates from geometry parameters, not measured)

| Asset | Renderers | Triangles (approx) |
|---|---|---|
| Courier | ~85 | 9–12k |
| Pedestrian | ~70 | 7–9k |
| Bicycle / E-Bike | ~45 | ~6k |
| Scooter / Motorcycle | ~35 | ~5k |
| Car / NPC car | ~35 | ~6k |
| Van | ~35 | ~5k |
| Apartment (LOD0) | ~14 | ~14k (merged windows) |
| House / CustomerHouse (LOD0) | ~20 | ~6k |
| Restaurant (LOD0) | ~35 | ~9k |
| Tree (LOD0) | ~8 | ~3k |

Draw calls stay sane via shared materials + merged detail + LODs, but
renderer count on the courier is the main cost (one hero character, fine).
City-wide visible triangles will be dominated by building window merges
and trees; LOD threshold 0.30 should cull detail at distance. Prefabs:
37 authored (30 original + CustomerHouse, TreePine, Planter, FlowerBed,
Bush, +2). Materials: ~94.

## Contracts preserved

- Prefab names unchanged (additions only). Courier/pedestrian pivots
  `Body/Head/ArmL/ArmR/LegL/LegR/EyelidL/EyelidR` (validator rig check),
  plus new `Spine/ElbowL/R/KneeL/R/AnkleL/R/Helmet/Hair/Bag` wired in
  `WireCourier` and name-resolved in `CourierAnimator.Awake`.
- `CourierAnimator` public API: `Play/SetRiding/SetRideLean/CurrentState/
  IsRiding` + tuning fields; new states `Walk`, `Brake`.
- Vehicle wheels `Wheel*`/`WheelF*`, paint renderers `Body*`, traffic
  lamps `LampR/LampA/LampG`, marker `Beam/Ring/Orb` direct children.
- Camera framing within C spec; Volume with profile present.

## Risks / integration checklist

1. **No visual verification yet.** Proportions, hand-on-bar reach, pedal
   foot path, sign/icon orientation and awning slope are computed, not
   seen. Screenshot-check the list at the top; expect small offset tweaks.
2. **MeshFactory asset churn**: `Assets/Meshes/` is wiped/recreated every
   BuildAll (hundreds of small .asset files). Fine for authored builds;
   don't hand-edit those meshes.
3. **Key-collision discipline**: cached meshes are keyed by name/params.
   Reusing a key with different geometry silently reuses the first mesh.
   New builder code must use unique keys (existing keys audited).
4. **Courier in car**: head would poke through the roof; animator sinks
   the courier 0.42 m when Car is active. Verify seated look; van/scooter/
   motorcycle heights computed to fit.
5. **Idle float**: courier root sits at seat height (y +0.20, z −0.36)
   for the riding pose; a standing Idle pose would float/behind the bike.
   Courier is hidden on drone; if a future mode shows standing courier,
   re-anchor there.
6. **Crank sync** relies on courier being a sibling of `VisualRoot` with
   `Bicycle`/`EBike` children containing `Crank`. Null-guarded; silently
   skips if hierarchy changes.
7. **Showcase call site**: `CameraRig.SetMenuShowcase()` has no caller yet
   (GameBootstrap/MainMenu, outside B ownership). Focus is wired; someone
   must call it on menu show and `SetFollowMode()` on game start.
8. **Post volume on mobile**: bloom + tonemapping cost; threshold/intensity
   are conservative. Check frame time on device; drop bloom first if needed.
9. **Shadow acne/peter-panning** at 130 m distance with bias 0.06/1.0 —
   check building bases and courier feet in screenshots.
10. Eyelid blink assumes lid pivot at eye top edge scaling Y up sweeps the
    lid down (new convention vs old shrink). Verify blink reads correctly.
