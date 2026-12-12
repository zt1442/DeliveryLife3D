# Delivery Life 3D — Code Contracts (all agents follow exactly)

Namespace: `DeliveryLife` for all runtime scripts. Editor scripts namespace `DeliveryLife.EditorTools`.
Unity 6000.0.85f2, URP 17.0.4, uGUI (UnityEngine.UI), TextMeshPro NOT used (legacy Text to avoid TMP package setup), Input: legacy `UnityEngine.Input` + touch (InputSystem package present but legacy active in copied settings — verify activeInputHandler; use legacy only).
No runtime scene/prefab authoring: SceneBuilder (Editor) authors scene/prefabs/materials/SOs/UI. Runtime instantiates authored prefabs via pools only.
Persistent UI listeners only (UnityEventTools in builder). No lambda listeners added at runtime for authored buttons; runtime-created list rows may add listeners in code (they are not serialized).

## Core (Scripts/Core)
- `enum VehicleType { Bicycle, EBike, Scooter, Motorcycle, Car, Van, Drone }`
- `enum ViolationType { RedLight, Speeding, WrongWay, Sidewalk, Collision, IllegalParking }`
- `enum OrderState { Available, Accepted, TravelingToPickup, Collected, TravelingToCustomer, Completed, Failed, Cancelled }`
- `enum FoodType { Pizza, Burger, HotDog, Coffee, Groceries, Parcel }`
- `static class GameEvents` with events:
  `Action<Order> OrderOffered, OrderAccepted, OrderPickedUp, OrderCompleted, OrderFailed;`
  `Action<ViolationRecord> ViolationRecorded;`
  `Action<int> CashChanged; Action<int,int> XpChanged;` (xp, level)
  `Action<string> Notification;`
  `Action<float> TimerTick;` (seconds remaining)
  `Action<VehicleType> VehicleChanged;`
  `Action<bool> PausedChanged;`
  Raise methods `RaiseX(...)` for each. Null-safe.
- `class GameConfig : ScriptableObject` fields: baseReward=120, onTimeBonus=25, cleanBonus=20, fines per ViolationType (int redLightFine=20, speedingFine=15, wrongWayFine=25, sidewalkFine=15, collisionFine=30, parkingFine=10), xpPerDelivery=50, speedLimitKmh=30, deadlineBuffer=1.6f, pickupSeconds=2f, passiveIncomeCapHours=8, employeeIncomePerHour=90, employeeSalaryPerHour=35.
  Method `int FineFor(ViolationType)`.
- `class VehicleConfig : ScriptableObject`: VehicleType type; string displayName; int price; int requiredLevel; float maxSpeed (m/s), acceleration, brakeForce, turnSpeed (deg/s), capacity (orders); float energyCapacity; Color paintColor.
- `class DistrictConfig : ScriptableObject`: string districtId, displayName; int requiredLevel, unlockCost; bool unlockedByDefault.
- `static class Palette`: Color Primary #2478ED, Success #24B878, Gold #FFC344, Warning #EF5350, Navy #192B45, SoftWhite #F4F7FC. `static Color Hex(string)`.

## Data (Scripts/Data)
- `[Serializable] class SaveData`: int version=2; string playerName="Courier"; int cash, xp, level=1, reputation; List<string> ownedVehicles (VehicleType names, default ["Bicycle"]), unlockedDistricts (["neighborhood"]), settledMissionIds, achievements, completedMissions; string selectedVehicle="Bicycle"; Dictionary not serializable — use `List<UpgradeEntry> upgrades` where `[Serializable] class UpgradeEntry{public string vehicle; public string stat; public int level;}`; int employees; int businessLevel; string outfit="Default", helmet="None", bag="Red", paint="Blue"; bool tutorialDone; float musicVolume=0.8f, sfxVolume=0.8f, vehicleVolume=0.8f, environmentVolume=0.8f, voiceVolume=0.8f; bool vibration=true, reducedMotion=false, leftHanded=false; int graphicsQuality=1; float steeringSensitivity=1f; long lastSavedUnix; int totalDeliveries, totalEarnings, totalFines, cleanDeliveries; float bestDeliverySeconds.
- `class SaveService : MonoBehaviour`: `SaveData Data {get;}`; `void Load()` (atomic file + .bak fallback, migration v1->v2, sets `bool RecoveredFromBackup`), `void Save()` (write tmp, replace, keep bak), `void ResetAll()`. Path Application.persistentDataPath/save.json. Singleton `static SaveService Instance`.
- `static class SettlementCalculator`: `static SettlementResult Calculate(GameConfig cfg, IReadOnlyList<ViolationRecord> violations, bool onTime, bool failed)`; `[Serializable] class SettlementResult { int baseReward, onTimeBonus, cleanBonus, totalFines, netPayout, xp; List<ViolationRecord> fines; }` Rules: failed => all zero. Else base+ (onTime?25:0)+(violations.Count==0?20:0)-sum fines, floor 0. XP = cfg.xpPerDelivery if success else 0.
- `[Serializable] class ViolationRecord { ViolationType type; int fine; float time; }` (in Violations or Data — put in Data).

## Economy (Scripts/Economy)
- `class EconomyService : MonoBehaviour` singleton Instance; refs serialized: GameConfig config; SaveService save;
  `bool TrySpend(int amount)`, `void AddCash(int)`, `void AddXp(int)` (level = 1 + xp/500, raises events, level-up notification), `bool OwnsVehicle(VehicleType)`, `bool TryBuyVehicle(VehicleConfig)`, `int UpgradeLevel(VehicleType,string stat)`, `int UpgradeCost(VehicleType,string)` (200*(lvl+1), max 5), `bool TryBuyUpgrade(VehicleType,string)`, `SettlementResult SettleOrder(Order order, bool onTime, bool failed)` — anti-duplicate via settledMissionIds; adds cash/xp/reputation/stats, saves. `int CollectPassiveIncome()` capped, employees*(income-salary)*hours capped 8h, uses lastSavedUnix. `bool TryHireEmployee()` cost 2000, cap by businessLevel (2+2*level). `bool TryUpgradeBusiness()` cost 5000*businessLevel. `bool TryUnlockDistrict(DistrictConfig)`.

## Orders (Scripts/Orders)
- `class Order` (plain): string id; FoodType food; string restaurantName, customerName; Transform pickupPoint, dropoffPoint; float distanceMeters, deadlineSeconds, timeRemaining; OrderState state; int baseReward; List<ViolationRecord> violations (ref to tracker list snapshot at settle).
- `class DeliveryPoint : MonoBehaviour`: string pointName; bool isRestaurant; Transform interactPoint (self if null).
- `class OrderManager : MonoBehaviour` singleton; serialized: GameConfig config; List<DeliveryPoint> restaurants, customers; ViolationTracker violations; EconomyService economy; float offerInterval=6f;
  `Order Current {get;}` `Order Offered {get;}` `bool HasActiveOrder`
  `void GenerateOffer()` (random restaurant/customer distinct, distance, deadline = clamp(distance/6.5f*buffer+30, 60, 300)), `void AcceptOffer()`, `void DeclineOffer()`, `void CancelCurrent()`, `bool TryPickup()` (within 4m of pickup, stopped speed<0.5 via PlayerVehicle ref), `bool TryHandover()`, Update timer when active & not paused; expiry => fail settle 0, events. Paused via `bool Paused` set by GameBootstrap/UI (Time.timeScale also 0).
  Needs player position/speed: serialized Transform player; VehicleController playerVehicle (may be null in harness — guard).
  `Transform CurrentTarget` property for GPS (pickup or dropoff or null).

## Violations (Scripts/Violations)
- `class ViolationTracker : MonoBehaviour`: serialized GameConfig config; `List<ViolationRecord> CurrentOrderViolations`; `void BeginOrder()`, `void Record(ViolationType)` dedup: same type cooldown 5s (except Collision 3s), raises event+notification, only records while order active (`bool Tracking` set by OrderManager; if not tracking, still show notification but don't add? Spec: fines itemized per mission — record only when Tracking). `void Clear()`.
- Zone components: `StopLineZone` (TrafficLightController light; TrafficLightController.Phase watchedPhase... simpler: `TrafficLightController light; int approachIndex;` OnTriggerExit player => if light phase for approach is Red and player speed>1 => Record(RedLight)), `SidewalkZone` (OnTriggerStay player speed>2 for >1.5s => Sidewalk), `ParkingZone` (illegal parking: player stopped inside >4s while order active and not near target => IllegalParking once per entry), `SpeedMonitor` on player (speed>limit sustained 2s => Speeding; wrong-way: dot(velocity, laneDirection)<-0.7 sustained 2s where laneDirection set by LaneZone triggers), `LaneZone` (Vector3 direction; OnTriggerStay sets SpeedMonitor.currentLaneDirection), `CollisionReporter` on player (OnCollisionEnter impact>3 => Collision).
  Player identification: tag "Player" on player root; zones check CompareTag + GetComponentInParent.

## Player (Scripts/Player)
- `class VehicleController : MonoBehaviour`: serialized List<VehicleConfig> vehicles; Transform visualRoot (child swapped? — builder authors 7 vehicle visual children under VisualRoot named by type; controller toggles active); Rigidbody rb; float SpeedKmh, SpeedMs; bool IsStopped; input fields set by InputReader: `float throttleInput, steerInput; bool brakeInput;`
  `void SetVehicle(VehicleType)` applies config stats + visual + upgrade multipliers via EconomyService (handling/braking/storage/durability/energy: handling=turn, braking=brake, energy=maxSpeed cap still subject to limit note). Arcade: Rigidbody velocity steering bicycle-model simplified; max reverse 3 m/s; wheel spin via tagged child transforms list `List<Transform> wheels` (builder fills for current? wheels per visual — find children named Wheel* under active visual at SetVehicle).
  Drone: if Drone selected, hover height 6m, ignores ground (rb useGravity false, y locked) — simple.
- `class InputReader : MonoBehaviour`: reads legacy Input axes (Horizontal/Vertical, Space brake, E interact, Esc/P pause, M map, C recenter) + touch state set by UI buttons: public fields `float touchSteer, touchThrottle; bool touchBrake;` and `bool InteractPressed` (consume pattern `bool ConsumeInteract()`), `bool PausePressed`, etc. Writes into VehicleController each frame; steeringSensitivity from save.
- `class CameraRig : MonoBehaviour`: serialized Transform target; Vector3 offset (0,14,-13) elevated; smoothing damp; `void Recenter()`; manual orbit with Q/E? use right-mouse drag; zoom wheel clamp; reducedMotion disables shake; `void Shake(float)`.
- `class CourierAnimator : MonoBehaviour`: procedural bob/lean/pedal leg swing via child transforms (builder authors simple rig: Body, Head, ArmL/R, LegL/R pivots); states Idle/Ride/Pickup/Handover/Celebrate set by `void Play(string state)` timed; blink via eyelid scale. No Animator clips required (document as procedural; expansion: clips).
- `class GpsGuide : MonoBehaviour`: serialized Transform player; OrderManager orders; Transform arrow (3D arrow above player pointing to target), LineRenderer routeLine (simple straight + ground-projected points every 10m), destination marker beam prefab instance toggled. Update 10Hz not per-frame alloc.

## Traffic (Scripts/Traffic)
- `class TrafficLightController : MonoBehaviour`: enum Phase { NorthSouthGreen, NorthSouthAmber, AllRed1, EastWestGreen, EastWestAmber, AllRed2 } cycle timings green 8, amber 2, allred 1. `bool IsRedForApproach(int approach)` approach 0=NS,1=EW. Serialized lamp renderers lists nsLamps, ewLamps (each 3 renderers R/A/G order) + materials on/off colors set via MaterialPropertyBlock (no material clones). Pedestrian phase flag `bool PedestriansCanCrossNS/EW`.
- `class LaneNode : MonoBehaviour`: List<LaneNode> next; bool isStopLine; TrafficLightController light; int approachIndex; float speedLimit=8f.
- `class NpcCar : MonoBehaviour`: follows LaneNode graph, steering, stop at red stop-line nodes, spacing via raycast/spherecast ahead (non-alloc), yield to pedestrian ahead, recover if blocked >6s (reverse nudge / teleport to node). Poolable: `void Activate(LaneNode start)`, `void Deactivate()`. Simplified distant AI: if >90m from player, update at 5Hz.
- `class Pedestrian : MonoBehaviour`: walks sidewalk waypoint loop (List<Transform> route assigned by TrafficManager from authored sidewalk nodes), crosses at crossings when light allows (optional check), bob animation, poolable.
- `class TrafficManager : MonoBehaviour`: serialized prefabs npcCarPrefab, pedestrianPrefab; List<LaneNode> spawnNodes; List<Transform> sidewalkRoutes (parents whose children are waypoints); int maxCars=10, maxPeds=14 (quality-scaled); pools; spawn/despawn by distance from player; `void ApplyQuality(int q)`.
- `class ObjectPool<T> where T : Component` in Core: constructor(prefab, parent, prewarm), Get(), Release(T). No alloc after warm.

## Audio (Scripts/Audio)
- `class AudioManager : MonoBehaviour` singleton; AudioMixer serialized (builder creates mixer asset with groups Music/SFX/Vehicle/Environment/Voice — if mixer creation via editor API is hard, builder creates AudioSources with volume fields and manager sets volumes directly; document). Procedural clips synthesized once in Awake (sine/noise envelopes): Click, Order, Accept, Pickup, Success, Fail, Violation, Cash, LevelUp, Horn, Bell, EngineLoop, MusicLoop (chord arpeggio), AmbienceLoop. Pooled one-shot sources (8). `void Play(string cue)`, `void SetVolumes(SaveData)`, music state `void SetMusicState(string)` menu/explore/delivery crossfade by volume. Engine pitch by player speed (serialized VehicleController).

## VFX (Scripts/VFX)
- `class VfxManager : MonoBehaviour`: pooled ParticleSystem prefabs serialized (confetti, coins, warning, dust, sparkle, pickupRing); `void Play(string name, Vector3 pos)`; respects reducedMotion (skip confetti). Builder authors particle prefabs.

## Business (Scripts/Business)
- `class BusinessService : MonoBehaviour`: wraps EconomyService hire/upgrade/passive; drone dispatch simulation: `bool TryDispatchDrone()` if owns Drone, timer 60s => +150 cash, battery state; notifications. Achievements/missions definitions static list + check on stats: `class AchievementService : MonoBehaviour` checks totalDeliveries/clean/earnings thresholds, grants cash once, saves.

## UI (Scripts/UI)
- `enum ScreenId { Splash, Loading, MainMenu, NewGame, Tutorial, Hud, Phone, OrderDetails, Pickup, Handover, Success, Failure, CityMap, Garage, VehicleShop, Upgrades, Customization, Profile, Missions, Achievements, LevelUp, DistrictUnlock, Headquarters, Employees, BusinessUpgrades, DroneManagement, PassiveEarnings, Notifications, Pause, Settings, Help, Confirmation, SaveRecovery, Credits }` (34)
- `class UIManager : MonoBehaviour` singleton; serialized List<ScreenPanel> screens; `void Show(ScreenId)`, `void Back()`, stack; modal blocks input (CanvasGroup interactable). Hud is overlay shown with gameplay.
- `class ScreenPanel : MonoBehaviour`: ScreenId id; CanvasGroup group; virtual OnShow/OnHide. Subclasses per screen group in files: MenuScreens.cs, GameplayScreens.cs, ShopScreens.cs, BusinessScreens.cs, SystemScreens.cs. Each refreshes dynamic text from services on show; buttons authored by builder with persistent listeners calling public methods on these components (builder wires via UnityEventTools.AddPersistentListener with method refs — so button handler methods must be public void no-arg or int/string arg).
  IMPORTANT builder wiring: give every handler a unique public method name; builder finds by name via reflection? No — builder code references methods directly, so UI agent must publish handler list in docs/UI_HANDLERS.md.
- `class HudController : MonoBehaviour`: cash/xp/timer/objective/speed/package/violation toast/minimap (RawImage + RenderTexture from minimap camera authored in scene; player arrow), touch controls (joystick area + buttons writing InputReader fields; runtime listeners OK for press/release via EventTrigger? Use custom `TouchButton : MonoBehaviour, IPointerDownHandler, IPointerUpHandler` with public string action; joystick `VirtualJoystick : MonoBehaviour, IDragHandler...` output Vector2).
- Minimap: orthographic camera above city following player, culling mask Minimap layer; builder authors.

## Bootstrap (Scripts/Core)
- `class GameBootstrap : MonoBehaviour`: serialized refs to all services; Awake order: save.Load, economy init, apply settings/quality/volumes, vehicle select, traffic start, UI show Splash->Loading->MainMenu (or SaveRecovery if RecoveredFromBackup), passive income check => PassiveEarnings screen if >0. Pause handling `void SetPaused(bool)` timeScale + events + order timer. Quality apply: shadows/LOD bias/pixel lights per Low/Med/High; targetFrameRate 30/60.
- `class PerformanceMonitor : MonoBehaviour`: rolling FPS, auto quality drop if <24fps sustained (optional toggle), no alloc (reuse StringBuilder only when HUD debug on).

## Editor (Assets/Editor)
- `SceneBuilder.BuildAll()` menu + batchmode: creates materials (shared palette), prefabs (buildings variants, houses, restaurants, shops, trees, props, signals, NPC cars 4 colors, pedestrian, courier+7 vehicle visuals, packages, markers, VFX), ScriptableObjects (GameConfig, 7 VehicleConfigs GDD prices, 6 DistrictConfigs), AudioMixer if feasible, city scene `Assets/Scenes/Game.unity`: grid roads (4 vertical,4 horizontal avenues), sidewalks, intersections with signals+stop lines+crossings, blocks with buildings, 2 restaurants + garage + HQ + park, delivery points (2 restaurants, 10 customers), lane graph nodes (right-hand traffic loops), sidewalk routes, zones (sidewalk/parking/lane), player, camera rig, minimap cam, lights (directional + hemisphere ambient), UI Canvas with all 34 screens + HUD (authored, persistent listeners), services root with wired refs. Static flags on city, LODGroup on buildings/trees, occlusion culling bake attempt (guard try/catch), NavMesh not required (waypoints).
  City scale: avenues at x,z ∈ {-66,-22,22,66}, road width 10, sidewalk 3 each side, blocks between; ground 190x190; district bounds walls/hedges. Buildings heights 8-26.
- `SceneValidator.Validate()` batchmode: checks scene exists, services wired, 34 screens, delivery points >=12, signals >=8, lane nodes connected, configs prices match GDD, palette, no missing scripts; logs PASS/FAIL counts, exit code via EditorApplication.Exit in batchmode.
- `QAHarness.Run()` batchmode: pure-logic tests (settlement legal 165, red light 125 exactly one fine dedup, expiry 0, floor 0, purchase insufficient funds, anti-duplicate settle, passive cap, save roundtrip+migration, deadline generation bounds, signal phase mutual exclusion) using temporary SaveData/config instances; logs results.
- `ScreenshotTool.Capture()` renders Game view cameras to Screenshots/*.jpg (menu, city, HUD) — only runnable with license.

## Docs
README.md, docs/RESEARCH_REPORT.md, docs/DESIGN.md (requirement→status table), docs/ARCHITECTURE.md, docs/UI_HANDLERS.md, project.json (gameflow-ish gates: design approved by Harry GDD, implementation approved 2026-12-12, release null).

## Quality rules
- No per-frame allocations in hot paths (cache, non-alloc physics, reuse lists). No FindObjectOfType in Update. No LINQ in Update.
- All serialized fields public or [SerializeField] private with builder setting via SerializedObject or public fields — USE PUBLIC FIELDS for builder-wired refs (simpler, consistent with Foosball style).
- Guard nulls for harness/headless logic tests.
