# Delivery Life 3D — Verification Plan (Polished Vertical Slice)

Status key: **verified** = evidence artifact produced and inspected ·
**pending-integration** = code/tooling complete, awaiting the single
integration pass (compile → rebuild → validate → harness → screenshots →
recording) now that the Unity license is active again ·
**unverified-device** = needs a real phone / human playtest.

Nothing in this plan is claimed verified until its evidence artifact
exists. As of this workstream report, all rows are pending-integration
or unverified-device; the previous build's evidence (validator 48/48,
harness 18/18, gameplay.jpg) predates the polish changes.

## Integration entry points (exact)

Run in this order, one Editor session / batchmode invocation each:

```sh
UNITY=~/Unity/Hub/Editor/6000.0.85f2/Editor/Unity
PROJ=~/workspace/unity-games/DeliveryLife3D

# 1. Compile + rebuild scene/prefabs/UI (SceneBuilder workstream)
$UNITY -batchmode -quit -projectPath $PROJ \
  -executeMethod DeliveryLife.EditorTools.SceneBuilder.BuildAll

# 2. Scene validation (exit 0 pass / 1 fail)
$UNITY -batchmode -quit -projectPath $PROJ \
  -executeMethod DeliveryLife.EditorTools.SceneValidator.Validate

# 3. Acceptance harness (exit 0 pass / 1 fail)
$UNITY -batchmode -quit -projectPath $PROJ \
  -executeMethod DeliveryLife.EditorTools.QAHarness.Run

# 4. Feature screenshots -> Screenshots/*.jpg
$UNITY -batchmode -quit -projectPath $PROJ \
  -executeMethod DeliveryLife.EditorTools.ScreenshotTool.Capture

# 5. All 34 screens + contact sheet
$UNITY -batchmode -quit -projectPath $PROJ \
  -executeMethod DeliveryLife.EditorTools.ScreenshotTool.CaptureAllScreens

# 6. Scripted delivery-drive recording frames + ffmpeg script
$UNITY -batchmode -quit -projectPath $PROJ \
  -executeMethod DeliveryLife.EditorTools.ScreenshotTool.CaptureRecordingFrames
sh $PROJ/Screenshots/recording/assemble_recording.sh   # needs ffmpeg
```

PlayMode true-gameplay recording (manual, Editor GUI): menu
**Delivery Life/Record Gameplay (Play Mode)** — enters Play mode,
auto-drives along the GPS route to the restaurant, captures Game-view
frames (incl. HUD) at 12 fps to `Screenshots/recording_playmode/`,
writes the same ffmpeg assembly script, exits Play mode.

## Per-feature acceptance

| # | GDD acceptance criterion | Test method | Evidence artifact | Status |
|---|---|---|---|---|
| 1 | Elevated third-person camera; courier+bike clearly visible, larger than old gameplay.jpg | QAHarness camera framing spec (dist 10.7m, pitch 36.6°, height 6.4m, FOV 52); ScreenshotTool gameplay/hud/character_closeup/bicycle | Harness log; Screenshots/gameplay.jpg, hud.jpg, character_closeup.jpg, bicycle.jpg | pending-integration |
| 2 | Camera smoothing, collision avoidance, recenter, manual orbit/zoom, reduced shake | Code: critically-damped SmoothDamp, sphere-cast pull-in, Recenter, orbit/pinch, reduced-motion gates; harness mode + reduced-motion checks; human drive test | Harness log; PlayMode recording; playtest notes | pending-integration / unverified-device (feel) |
| 3 | Menu showcase + garage showroom orbit | CameraRig.SetMenuShowcase/SetGarageOrbit; harness mode check; menu.jpg + garage.jpg (requires bootstrap/UI hooks, see below) | Harness log; Screenshots/menu.jpg, garage.jpg | pending-integration |
| 4 | GPS guides player to restaurant/customer along roads | A* on 208-node LaneNode graph; harness: road route restaurant→every customer, detour ratio, reroute from deviated start, straight fallback, minimap data | Harness log; Screenshots/gps_route.jpg | pending-integration |
| 5 | GPS ribbon/chevrons/beacon readable, distance readout | Glowing ribbon + marching chevrons + Beam/Ring/Orb beacon; DistanceMeters = remaining road distance (HUD hook below) | gps_route.jpg, pickup.jpg, handover.jpg; playtest | pending-integration |
| 6 | Core loop receive→accept→collect→travel→deliver→reward | Harness order-flow: pickup correct/wrong/duplicate, handover correct/wrong/duplicate, expiry | Harness log | pending-integration |
| 7 | Settlement exact: 120+25+20=165, fines 20/15/25/15/30/10, floor 0, fail 0 | Harness settlement table (clean/late/failed/floor/each fine/two fines) | Harness log | pending-integration |
| 8 | Violations recorded once per incident + cooldown | Harness: all 6 types twice → 6 records/115 fines; cooldown expiry re-record; no record outside order | Harness log | pending-integration |
| 9 | Timer starts on acceptance, pause freezes it, expiry pays 0 | Harness pause + expiry checks | Harness log | pending-integration |
| 10 | No duplicate payout; purchases/upgrades persist; insufficient funds rejected | Harness anti-duplicate, vehicle+upgrade purchase, save roundtrip, duplicate purchase | Harness log | pending-integration |
| 11 | Music states: menu cheerful, explore relaxed, delivery upbeat + tension, garage soft; success/fail stingers | Distinct synthesized loops + tension layer by deadline; harness music-state check; listen test | Harness log; audio listen notes | pending-integration / unverified-device (listen) |
| 12 | SFX inventory (UI/orders/navigation/vehicles/world/economy), mixer groups, persisted volumes, pooled, no clipping, limited repeats | AudioManager.RequiredCues (62 cues); harness inventory + peak ≤0.95 + volume fields; per-cue cooldowns | Harness log | pending-integration |
| 13 | VFX: pickup ring, delivery confetti/stars, coins to counter, violation flash/icon, wheel dust/speed lines, beacon pulse, level-up glow, button sparkle; pooled, capped, reduced motion | VfxManager composites + events; harness effect inventory + caps; screenshots pickup/handover/success | Harness log; screenshots | pending-integration |
| 14 | Traffic signals mutually exclusive; lane graph connected | Harness signal cycle + BFS 208/208; validator signals/lamps/nodes | Harness + validator logs; traffic.jpg, intersection.jpg | pending-integration |
| 15 | Vehicle movement/brake/reverse; bicycle start; vehicle prices | Harness FixedUpdate sim (accel/travel/brake/reverse cap); validator GDD prices | Harness + validator logs | pending-integration |
| 16 | 34 screens, back paths, sprites assigned, persistent listeners | Validator screens/listeners/sprite ratio/icon sprites; CaptureAllScreens contact sheet review (table below) | Validator log; contact_sheet_34.jpg + screens/*.jpg | pending-integration |
| 17 | Lighting/volume, no missing scripts/materials, courier rig | Validator directional/ambient/URP Volume/profile, missing scripts/materials, rig/animator | Validator log | pending-integration (Volume + sprite checks fail until SceneBuilder rebuild adds them — intentional) |
| 18 | Save versioned, backup recovery, migration, passive cap | Harness migration v1→v2, roundtrip, passive cap/no-double | Harness log | pending-integration |
| 19 | Gameplay recording per feature set | CaptureRecordingFrames (edit-mode scripted drive, honest limit in RECORDING_README) + PlayMode recorder (true gameplay) | recording/frame_*.jpg + gameplay_recording.mp4 | pending-integration |
| 20 | Device: safe areas, aspect ratios, low graphics, FPS/thermal, touch feel, audio on device | Android APK on real phone, extended play | Device notes/video | unverified-device |

## 34-screen review checklist

Evidence: `Screenshots/screens/screen_XX_<Name>.jpg` +
`Screenshots/contact_sheet_34.jpg` (CaptureAllScreens). Review each for:
branding/palette, sprite panels (not flat color), readable text, no
overlap/cut-off, buttons ≥ touch size, correct data, back path.
Note: edit-mode capture calls Refresh() best-effort; runtime-populated
list rows may appear empty — re-check those screens in Play mode.

| # | Screen | Screenshot | Reviewed |
|---|---|---|---|
| 1 | Splash | screen_01_Splash.jpg | ☐ |
| 2 | Loading | screen_02_Loading.jpg | ☐ |
| 3 | MainMenu | screen_03_MainMenu.jpg | ☐ |
| 4 | NewGame | screen_04_NewGame.jpg | ☐ |
| 5 | Tutorial | screen_05_Tutorial.jpg | ☐ |
| 6 | Hud | screen_06_Hud.jpg | ☐ |
| 7 | Phone | screen_07_Phone.jpg | ☐ |
| 8 | OrderDetails | screen_08_OrderDetails.jpg | ☐ |
| 9 | Pickup | screen_09_Pickup.jpg | ☐ |
| 10 | Handover | screen_10_Handover.jpg | ☐ |
| 11 | Success | screen_11_Success.jpg | ☐ |
| 12 | Failure | screen_12_Failure.jpg | ☐ |
| 13 | CityMap | screen_13_CityMap.jpg | ☐ |
| 14 | Garage | screen_14_Garage.jpg | ☐ |
| 15 | VehicleShop | screen_15_VehicleShop.jpg | ☐ |
| 16 | Upgrades | screen_16_Upgrades.jpg | ☐ |
| 17 | Customization | screen_17_Customization.jpg | ☐ |
| 18 | Profile | screen_18_Profile.jpg | ☐ |
| 19 | Missions | screen_19_Missions.jpg | ☐ |
| 20 | Achievements | screen_20_Achievements.jpg | ☐ |
| 21 | LevelUp | screen_21_LevelUp.jpg | ☐ |
| 22 | DistrictUnlock | screen_22_DistrictUnlock.jpg | ☐ |
| 23 | Headquarters | screen_23_Headquarters.jpg | ☐ |
| 24 | Employees | screen_24_Employees.jpg | ☐ |
| 25 | BusinessUpgrades | screen_25_BusinessUpgrades.jpg | ☐ |
| 26 | DroneManagement | screen_26_DroneManagement.jpg | ☐ |
| 27 | PassiveEarnings | screen_27_PassiveEarnings.jpg | ☐ |
| 28 | Notifications | screen_28_Notifications.jpg | ☐ |
| 29 | Pause | screen_29_Pause.jpg | ☐ |
| 30 | Settings | screen_30_Settings.jpg | ☐ |
| 31 | Help | screen_31_Help.jpg | ☐ |
| 32 | Confirmation | screen_32_Confirmation.jpg | ☐ |
| 33 | SaveRecovery | screen_33_SaveRecovery.jpg | ☐ |
| 34 | Credits | screen_34_Credits.jpg | ☐ |

## Required hooks in other workstreams' files

These are **not** edited here (file ownership); integration must add:

1. **GameBootstrap** (`Assets/Scripts/Core/GameBootstrap.cs`):
   - Splash/MainMenu shown → `cameraRig.SetMenuShowcase(null)`;
     `StartGameplay()` → `cameraRig.SetFollowMode()` (instead of /
     in addition to `SnapToTarget()`); `ReturnToMainMenu()` →
     `cameraRig.SetMenuShowcase(null)`.
   - `OnOrderPickedUp` → `vfx.PlayPickup(PlayerPosition())` (replaces
     `vfx.Play("pickupRing", …)`); `OnOrderCompleted` →
     `vfx.PlayDelivery(PlayerPosition())` (replaces confetti+coins);
     `OnViolationRecorded` → `vfx.PlayViolation(PlayerPosition(),
     record.type, record.fine)` (replaces warning play).
   - Garage/shop music: when Garage/VehicleShop/Headquarters opens →
     `audioManager.SetMusicState("garage")`, back to menu/explore on close.
2. **GarageScreen / VehicleShopScreen**: OnShow →
   `Bootstrap.cameraRig.SetGarageOrbit(null)`; OnHide →
   `SetMenuShowcase(null)` or `SetFollowMode()` per origin screen.
3. **HudController**: distance readout should prefer road distance:
   `Bootstrap.gps.DistanceMeters` (fallback `orders.DistanceToTarget`);
   subscribe `VfxManager.CoinFlyRequested` (animate coins to cash
   counter), `ViolationIconPopRequested` (pop violation icon),
   `UiSparkleRequested` (button sparkle); minimap route polyline from
   `gps.CopyRoutePointsXZ(buffer)` when `gps.RouteVersion` changes.
4. **ScreenPanel.Click / button handlers**: optionally
   `AudioManager.Play("Open"/"Close"/"Back")` on navigation and
   `VfxManager.PlayUiSparkle(screenPos)` on primary buttons.
5. **SceneBuilder**: author a Global URP Volume with profile (validator
   requires it), assign UI sprites (validator ratio/icon checks),
   optionally wire `CameraRig.menuFocus/garageFocus`,
   `GpsGuide.laneNodes` (auto-discovered if empty), an AudioMixer with
   Music/SFX/Vehicle/Environment/Voice groups + exposed volume params,
   and a dashed/emissive route-line material (GPS scrolls its texture
   offset and pulses color via property block either way).
6. **OrderManager** (optional): deadline urgency is auto-read by
   AudioManager from `OrderManager.Instance.Current.timeRemaining`;
   no change required.

## Honest limits

- Edit-mode recording is a scripted pose drive along the GPS polyline
  (no physics, courier animation, traffic or audio). True gameplay
  footage = PlayMode recorder or device capture.
- Procedural audio is original synthesized content; it is not a
  substitute for licensed/recorded tracks if Harry wants those later.
  Cue inventory covers the GDD categories; full-game counts
  (60–100 effects, 6–10 tracks) remain expansion scope.
- Camera/GPS/VFX feel, audio balance, FPS/thermal and touch controls
  are unverified until PlayMode + device playtests.
