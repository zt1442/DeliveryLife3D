# Delivery Life 3D — UI Builder Handlers (docs/UI_HANDLERS.md)

Authoritative wiring spec for the SceneBuilder. Generated from the UI code in
`Assets/Scripts/UI/` and hand-checked; field and handler names are exact.
Namespace `DeliveryLife`, legacy `UnityEngine.UI.Text` everywhere (no TMP).

## Global rules

- One GameObject per screen under the Canvas, each with its screen component
  (table below), a `CanvasGroup`, and a full-screen background Image
  (raycast target) so modal screens block clicks to screens below.
- Every screen component inherits `ScreenPanel` fields the builder MUST set:
  `id` (ScreenId, per table), `group` (its CanvasGroup), `isModal`
  (informational; set true for Confirmation, LevelUp, Success, Failure,
  Pause, PassiveEarnings, SaveRecovery, Pickup, Handover, OrderDetails).
- `UIManager` component (always-active GameObject): field `screens` =
  `List<ScreenPanel>` with all 34 panels. It hides all panels in Awake;
  GameBootstrap drives Splash -> Loading -> MainMenu (or SaveRecovery /
  PassiveEarnings). Base screens (Splash, Loading, MainMenu, Hud) replace
  the stack; others push; `Back()` pops. Hud stays visible (non-
  interactable) under Phone/CityMap/Notifications/Pause/modals.
- Authored buttons: persistent listeners only
  (`UnityEventTools.AddPersistentListener(button.onClick, handler)`),
  calling the public handler methods listed per screen. No runtime
  listeners for authored buttons (list rows are the exception, below).
- Dynamic `Text` fields listed per screen MUST be created and assigned;
  code sets their `.text` in `Refresh()` on every show. Static headings/
  labels not listed are builder's choice (suggested button labels are in
  the handler tables). Null fields are guarded in code, but the screen
  will simply not show that value — assign everything listed.
- UI plays only the `Click` cue (in handlers). Order/violation/success/
  etc. audio+VFX are owned by GameBootstrap on GameEvents — do not add
  sounds to those events in UI.
- An `EventSystem` must exist (buttons, sliders, toggles, joystick,
  TouchButtons). Minimap: orthographic camera over the city rendering to
  a RenderTexture; assign that texture to Hud `minimapImage` and CityMap
  `mapImage`.
- Config lists: assign the 7 VehicleConfig SOs to Garage/VehicleShop/
  Upgrades/LevelUp `vehicleConfigs` (fallback exists via
  VehicleController.vehicles) and the 6 DistrictConfig SOs to CityMap/
  DistrictUnlock/LevelUp `districtConfigs` (no fallback — required).

## Row prefab (list screens)

Phone, CityMap, Garage, VehicleShop, Upgrades, Missions, Achievements and
Notifications instantiate ONE shared authored row prefab at runtime into
their `listRoot` (ScrollRect content with VerticalLayoutGroup +
ContentSizeFitter). Assign the same prefab asset to each screen's
`rowPrefab` field. Required prefab structure (names exact, direct children
of the row root):

```
Row (RectTransform, Image background, LayoutElement preferredHeight ~72)
├─ TitleText     (Text, bold)      — row title
├─ SubtitleText  (Text, smaller)   — detail line (hidden when empty)
├─ ValueText     (Text, right)     — price/status (hidden when empty)
└─ ActionButton  (Button)
   └─ Text       (Text)            — action label set by code
```

Code finds children by name (`TitleText`, `SubtitleText`, `ValueText`,
`ActionButton`), sets texts, hides empty subtitle/value, hides
ActionButton when the row has no action, sets `interactable`, and adds a
runtime onClick listener (allowed for runtime-created rows). Do NOT put
persistent listeners on the prefab's ActionButton.

## Touch controls (TouchControls.cs)

`TouchButton` (Image raycast target on same GameObject; no button
listeners — pointer events are handled in code). Builder fields:
`action` (string, per button), `input` (InputReader), `buttonImage`
(Image; defaults to own Image), `normalColor`, `pressedColor`.
Suggested HUD layout: leftControls = VirtualJoystick; rightControls =
Throttle / Reverse / Brake / Interact TouchButtons (+ optional Horn).
SteerLeft/SteerRight buttons are an alternative to the joystick.

| action | behaviour | suggested label |
|---|---|---|
| `Throttle` | hold: touchThrottle = +1 | ▲ Gas |
| `Reverse` | hold: touchThrottle = -1 | ▼ Reverse |
| `Brake` | hold: touchBrake = true | Brake |
| `SteerLeft` | hold: touchSteer = -1 | ◀ |
| `SteerRight` | hold: touchSteer = +1 | ▶ |
| `Interact` | tap: PressInteract() | Interact |
| `Pause` | tap: PressPause() | II |
| `Map` | tap: PressMap() | Map |
| `Recenter` | tap: PressRecenter() | ◎ |
| `Horn` | tap: AudioManager.Play("Horn") | Horn |
| `Bell` | tap: AudioManager.Play("Bell") | Bell |

`VirtualJoystick`: builder fields `background` (RectTransform with Image
raycast target), `handle` (child RectTransform), `input` (InputReader),
`radius` (80), `deadZone` (0.12), `controlsSteer` (true),
`controlsThrottle` (true). Drag writes touchSteer/touchThrottle; release
zeroes them. If both joystick and steer/throttle TouchButtons exist they
write the same fields (last writer wins) — prefer joystick + Brake/Interact
buttons, or buttons only with `controlsThrottle=false` etc.

## UIManager public API (for builder/bootstrap code)

- `UIManager.Instance`, `Show(ScreenId)`, `Back()`, `ReplaceTop(ScreenId)`,
  `CloseScreen(ScreenId)`, `ShowHud()`, `ShowMainMenu()`, `Current`,
  `CurrentPanel`, `StackDepth`, `Contains(ScreenId)`, `PanelFor(ScreenId)`,
  `NotificationHistory`, `ClearNotifications()`, `PendingLevelUp`,
  `ConsumePendingLevelUp()`, statics `IsBaseScreen`, `IsModalScreen`.
- `UIManager.Confirm(title, body, onConfirm)` and overload with
  confirm/cancel labels + onCancel — shows Confirmation modal; callback
  runs after the modal closes.
- Statics set by UI code (builder does not set):
  `OrderDetailsScreen.SelectedOrder`, `DistrictUnlockScreen.PendingDistrict`,
  `LevelUpScreen.PendingLevel`.

## Screens

### Splash — `SplashScreen` (MenuScreens.cs)

No visible button required; optional full-screen tap target. GameBootstrap auto-advances.

Fields to create + assign (plus inherited `id`=Splash, `group`, `isModal`):

| field | type | label / default |
|---|---|---|
| `titleText` | Text | "Delivery Life 3D" (set by code) |
| `subtitleText` | Text | Ride. Deliver. Build your business. |
| `versionText` | Text | Version 1.0 (set from Application.version) |
| `tapHintText` | Text | Loading your city... |

Handlers (authored buttons -> persistent onClick, unless noted):

| method | button label | wiring |
|---|---|---|
| `OnSplashTapClicked()` | (full-screen tap area / invisible button) | Button.onClick |

### Loading — `LoadingScreen` (MenuScreens.cs)

No buttons. Progress bar is cosmetic, timed to GameBootstrap.loadingSeconds.

Fields to create + assign (plus inherited `id`=Loading, `group`, `isModal`):

| field | type | label / default |
|---|---|---|
| `titleText` | Text | "Delivery Life 3D" (set by code) |
| `statusText` | Text | Loading city, traffic and orders... |
| `progressSlider` | Slider | Slider 0..1, non-interactable, value set by code |
| `progressText` | Text | (dynamic recovered-progress line) |

Handlers: none (no buttons).

### MainMenu — `MainMenuScreen` (MenuScreens.cs)

All buttons are plain authored Buttons with persistent onClick listeners to the handlers below; only playButtonText needs a field (dynamic label).

Fields to create + assign (plus inherited `id`=MainMenu, `group`, `isModal`):

| field | type | label / default |
|---|---|---|
| `titleText` | Text | "Delivery Life 3D" (set by code) |
| `playerNameText` | Text | Courier (dynamic) |
| `cashText` | Text | $0 (dynamic) |
| `levelText` | Text | Level 1 (dynamic) |
| `xpText` | Text | 0 / 500 XP (dynamic) |
| `xpSlider` | Slider | Slider 0..500, non-interactable, value set by code |
| `vehicleText` | Text | Bicycle (dynamic) |
| `reputationText` | Text | Reputation 0 (dynamic) |
| `playButtonText` | Text | Play / Continue (dynamic; child Text of Play button) |

Handlers (authored buttons -> persistent onClick, unless noted):

| method | button label | wiring |
|---|---|---|
| `OnPlayClicked()` | Play (label Text = playButtonText) | Button.onClick |
| `OnNewGameClicked()` | New Game | Button.onClick |
| `OnGarageClicked()` | Garage | Button.onClick |
| `OnVehicleShopClicked()` | Vehicle Shop | Button.onClick |
| `OnUpgradesClicked()` | Upgrades | Button.onClick |
| `OnCustomizationClicked()` | Customize | Button.onClick |
| `OnProfileClicked()` | Profile | Button.onClick |
| `OnMissionsClicked()` | Missions | Button.onClick |
| `OnAchievementsClicked()` | Achievements | Button.onClick |
| `OnHeadquartersClicked()` | Headquarters | Button.onClick |
| `OnCityMapClicked()` | City Map | Button.onClick |
| `OnNotificationsClicked()` | Notifications | Button.onClick |
| `OnSettingsClicked()` | Settings | Button.onClick |
| `OnHelpClicked()` | Help | Button.onClick |
| `OnCreditsClicked()` | Credits | Button.onClick |
| `OnTutorialClicked()` | Tutorial | Button.onClick |

### NewGame — `NewGameScreen` (MenuScreens.cs)

Start asks via Confirmation, then ResetAll + name + Tutorial.

Fields to create + assign (plus inherited `id`=NewGame, `group`, `isModal`):

| field | type | label / default |
|---|---|---|
| `titleText` | Text | "New Game" (set by code) |
| `warningText` | Text | (warning copy set by code) |
| `currentProgressText` | Text | (dynamic current-progress line) |
| `nameInput` | InputField | InputField, placeholder 'Courier name'; pre-filled from save |

Handlers (authored buttons -> persistent onClick, unless noted):

| method | button label | wiring |
|---|---|---|
| `OnStartNewGameClicked()` | Start New Game | Button.onClick |
| `OnContinueClicked()` | Keep My Progress | Button.onClick |
| `OnBackClicked()` | Back | Button.onClick |

### Tutorial — `TutorialScreen` (MenuScreens.cs)

previousButton field required (interactable toggled). Next button label is nextButtonText.

Fields to create + assign (plus inherited `id`=Tutorial, `group`, `isModal`):

| field | type | label / default |
|---|---|---|
| `titleText` | Text | "(page title, set by code)" (set by code) |
| `bodyText` | Text | (body copy set by code) |
| `pageText` | Text | 1 / 6 (dynamic) |
| `nextButtonText` | Text | Next / Start Delivering (dynamic; child Text of Next button) |
| `previousButton` | Button | Button 'Previous'; interactable toggled by code |

Handlers (authored buttons -> persistent onClick, unless noted):

| method | button label | wiring |
|---|---|---|
| `OnNextClicked()` | Next (label Text = nextButtonText) | Button.onClick |
| `OnPreviousClicked()` | Previous (= previousButton) | Button.onClick |
| `OnSkipClicked()` | Skip | Button.onClick |

### Hud — `HudController` (GameplayScreens.cs)

TouchButtons + joystick are separate components (see Touch controls) inside touchControlsRoot/leftControls/rightControls. Pause/Phone/Map/Recenter/Interact are authored Buttons -> handlers below. Offer banner contains Accept/Decline/View buttons. minimapImage.texture = minimap RenderTexture. Assign input + vehicle refs (fallback: GameBootstrap).

Fields to create + assign (plus inherited `id`=Hud, `group`, `isModal`):

| field | type | label / default |
|---|---|---|
| `cashText` | Text | $0 (dynamic) |
| `levelText` | Text | Level 1 (dynamic) |
| `xpText` | Text | 0 / 500 XP (dynamic) |
| `xpSlider` | Slider | Slider 0..500, non-interactable, value set by code |
| `vehicleText` | Text | Bicycle (dynamic) |
| `timerText` | Text | --:-- (dynamic; turns red <=15s) |
| `objectiveText` | Text | Waiting for orders... (dynamic) |
| `distanceText` | Text | (dynamic distance to target; may be empty) |
| `packageText` | Text | No package (dynamic) |
| `speedText` | Text | 0 km/h (dynamic) |
| `speedLimitText` | Text | Limit 30 km/h (dynamic from GameConfig) |
| `minimapImage` | RawImage | RawImage; assign minimap camera RenderTexture |
| `minimapPlayerArrow` | RectTransform | RectTransform arrow centred on minimap; rotated by code |
| `violationToast` | GameObject | GameObject root (bg Image + violationToastText); hidden by code |
| `violationToastText` | Text | (dynamic, e.g. 'Ran a red light  -$20') |
| `notificationToast` | GameObject | GameObject root (bg Image + notificationToastText); hidden by code |
| `notificationToastText` | Text | (dynamic notification message) |
| `interactPrompt` | GameObject | GameObject root (bg Image + interactPromptText); hidden by code |
| `interactPromptText` | Text | Tap Interact to pick up / hand over (dynamic) |
| `offerBanner` | GameObject | GameObject root with offerBannerText + Accept/Decline/View buttons; hidden by code |
| `offerBannerText` | Text | New order: ... (dynamic) |
| `touchControlsRoot` | GameObject | GameObject containing joystick + all TouchButtons |
| `joystick` | VirtualJoystick | VirtualJoystick component (see Touch controls) |
| `leftControls` | RectTransform | RectTransform group (joystick side); swapped when leftHanded |
| `rightControls` | RectTransform | RectTransform group (buttons side); swapped when leftHanded |
| `input` | InputReader | InputReader component reference |
| `vehicle` | VehicleController | VehicleController component reference |

Handlers (authored buttons -> persistent onClick, unless noted):

| method | button label | wiring |
|---|---|---|
| `OnPauseClicked()` | Pause (icon button) | Button.onClick |
| `OnPhoneClicked()` | Phone (icon button) | Button.onClick |
| `OnMapClicked()` | Map (icon button) | Button.onClick |
| `OnNotificationsClicked()` | Notifications | Button.onClick |
| `OnInteractClicked()` | Interact | Button.onClick |
| `OnRecenterClicked()` | Recenter Camera (icon button) | Button.onClick |
| `OnAcceptOfferClicked()` | Accept (in offerBanner) | Button.onClick |
| `OnDeclineOfferClicked()` | Decline (in offerBanner) | Button.onClick |
| `OnViewOfferClicked()` | View (in offerBanner) | Button.onClick |

### Phone — `PhoneScreen` (GameplayScreens.cs)

Rows: active order (action 'Details'), offered order (action 'View'). Row actions are runtime listeners.

Fields to create + assign (plus inherited `id`=Phone, `group`, `isModal`):

| field | type | label / default |
|---|---|---|
| `titleText` | Text | "Orders" (set by code) |
| `cashText` | Text | $0 (dynamic) |
| `statusText` | Text | (dynamic: offer/active guidance) |
| `listRoot` | Transform | Transform with VerticalLayoutGroup inside a ScrollRect content; rows added at runtime |
| `rowPrefab` | GameObject | Row prefab GameObject (see Row prefab structure) |
| `emptyText` | Text | No items (shown only when list is empty) |

Handlers (authored buttons -> persistent onClick, unless noted):

| method | button label | wiring |
|---|---|---|
| `OnRefreshClicked()` | Refresh Orders | Button.onClick |
| `OnNotificationsClicked()` | Notifications | Button.onClick |
| `OnCloseClicked()` | Close | Button.onClick |

### OrderDetails — `OrderDetailsScreen` (GameplayScreens.cs)

accept/decline/cancel Button fields required (shown/hidden by code).

Fields to create + assign (plus inherited `id`=OrderDetails, `group`, `isModal`):

| field | type | label / default |
|---|---|---|
| `titleText` | Text | "Order Details" (set by code) |
| `foodText` | Text | (dynamic food type) |
| `restaurantText` | Text | Pickup: ... (dynamic) |
| `customerText` | Text | Customer: ... (dynamic) |
| `distanceText` | Text | (dynamic distance to target; may be empty) |
| `deadlineText` | Text | Deadline: 1:30 (dynamic) |
| `rewardText` | Text | Base reward: $120 (dynamic) |
| `stateText` | Text | Status: Available (dynamic) |
| `violationsText` | Text | (dynamic fines line; may be multi-line) |
| `hintText` | Text | (dynamic hint line) |
| `acceptButton` | Button | Button 'Accept'; shown/hidden by code |
| `declineButton` | Button | Button 'Decline'; shown/hidden by code |
| `cancelButton` | Button | Button 'Cancel Order'; shown/hidden by code |

Handlers (authored buttons -> persistent onClick, unless noted):

| method | button label | wiring |
|---|---|---|
| `OnAcceptClicked()` | Accept (= acceptButton) | Button.onClick |
| `OnDeclineClicked()` | Decline (= declineButton) | Button.onClick |
| `OnCancelClicked()` | Cancel Order (= cancelButton) | Button.onClick |
| `OnCloseClicked()` | Close | Button.onClick |

### Pickup — `PickupScreen` (GameplayScreens.cs)

confirmButton field required.

Fields to create + assign (plus inherited `id`=Pickup, `group`, `isModal`):

| field | type | label / default |
|---|---|---|
| `titleText` | Text | "Pickup" (set by code) |
| `orderText` | Text | (dynamic order summary) |
| `restaurantText` | Text | Pickup: ... (dynamic) |
| `hintText` | Text | (dynamic hint line) |
| `confirmButton` | Button | Button 'Pick Up Package'; interactable toggled by code |

Handlers (authored buttons -> persistent onClick, unless noted):

| method | button label | wiring |
|---|---|---|
| `OnConfirmPickupClicked()` | Pick Up Package (= confirmButton) | Button.onClick |
| `OnCloseClicked()` | Close | Button.onClick |

### Handover — `HandoverScreen` (GameplayScreens.cs)

confirmButton field required. On success the Success screen shows via event; code removes Handover from stack.

Fields to create + assign (plus inherited `id`=Handover, `group`, `isModal`):

| field | type | label / default |
|---|---|---|
| `titleText` | Text | "Handover" (set by code) |
| `orderText` | Text | (dynamic order summary) |
| `customerText` | Text | Customer: ... (dynamic) |
| `hintText` | Text | (dynamic hint line) |
| `confirmButton` | Button | Button 'Hand Over Package'; interactable toggled by code |

Handlers (authored buttons -> persistent onClick, unless noted):

| method | button label | wiring |
|---|---|---|
| `OnConfirmHandoverClicked()` | Hand Over Package (= confirmButton) | Button.onClick |
| `OnCloseClicked()` | Close | Button.onClick |

### Success — `SuccessScreen` (GameplayScreens.cs)

Settlement from OrderManager.LastSettlement + LastCompletedOrder. Continue routes via LevelUp when a level was gained.

Fields to create + assign (plus inherited `id`=Success, `group`, `isModal`):

| field | type | label / default |
|---|---|---|
| `titleText` | Text | "Delivery Complete!" (set by code) |
| `orderText` | Text | (dynamic order summary) |
| `baseRewardText` | Text | Base reward  +$120 (dynamic) |
| `onTimeBonusText` | Text | On-time bonus  +$25 (dynamic) |
| `cleanBonusText` | Text | Clean delivery bonus  +$20 (dynamic) |
| `finesText` | Text | Lifetime fines: $0 (dynamic) |
| `totalFinesText` | Text | Traffic fines  -$20 (dynamic) |
| `netPayoutText` | Text | You earned $165 (dynamic, emphasise) |
| `xpText` | Text | 0 / 500 XP (dynamic) |
| `cashText` | Text | Cash: $0 (dynamic) |
| `hintText` | Text | (dynamic hint line) |

Handlers (authored buttons -> persistent onClick, unless noted):

| method | button label | wiring |
|---|---|---|
| `OnContinueClicked()` | Continue | Button.onClick |
| `OnOrdersClicked()` | View Orders | Button.onClick |

### Failure — `FailureScreen` (GameplayScreens.cs)

From OrderManager.LastFailedOrder (+ LastSettlement, always $0).

Fields to create + assign (plus inherited `id`=Failure, `group`, `isModal`):

| field | type | label / default |
|---|---|---|
| `titleText` | Text | "Delivery Failed" (set by code) |
| `orderText` | Text | (dynamic order summary) |
| `reasonText` | Text | (dynamic failure reason) |
| `finesText` | Text | (itemized fines, one per line) |
| `payoutText` | Text | Payout per job: $150 (dynamic) |
| `xpText` | Text | 0 / 500 XP (dynamic) |
| `hintText` | Text | (dynamic hint line) |

Handlers (authored buttons -> persistent onClick, unless noted):

| method | button label | wiring |
|---|---|---|
| `OnContinueClicked()` | Continue | Button.onClick |
| `OnOrdersClicked()` | View Orders | Button.onClick |

### CityMap — `CityMapScreen` (GameplayScreens.cs)

mapImage.texture = minimap RenderTexture. District rows: action 'Unlock' (locked) / 'View' (unlocked); Unlock sets static DistrictUnlockScreen.PendingDistrict and opens DistrictUnlock. Assign districtConfigs (6 SOs).

Fields to create + assign (plus inherited `id`=CityMap, `group`, `isModal`):

| field | type | label / default |
|---|---|---|
| `titleText` | Text | "City Map" (set by code) |
| `mapImage` | RawImage | RawImage; assign same minimap RenderTexture (large) |
| `playerPositionText` | Text | You are at (x, z) (dynamic) |
| `objectiveText` | Text | Waiting for orders... (dynamic) |
| `listRoot` | Transform | Transform with VerticalLayoutGroup inside a ScrollRect content; rows added at runtime |
| `rowPrefab` | GameObject | Row prefab GameObject (see Row prefab structure) |
| `emptyText` | Text | No items (shown only when list is empty) |
| `districtConfigs` | List<DistrictConfig> | List<DistrictConfig>: assign all 6 district SOs |

Handlers (authored buttons -> persistent onClick, unless noted):

| method | button label | wiring |
|---|---|---|
| `OnCloseClicked()` | Close | Button.onClick |

### Garage — `GarageScreen` (ShopScreens.cs)

Rows: owned vehicles only, action 'Select' / 'Selected' (disabled). Assign vehicleConfigs (7 SOs) or rely on VehicleController.vehicles fallback.

Fields to create + assign (plus inherited `id`=Garage, `group`, `isModal`):

| field | type | label / default |
|---|---|---|
| `titleText` | Text | "Garage" (set by code) |
| `cashText` | Text | $0 (dynamic) |
| `selectedVehicleText` | Text | Current: Bicycle (dynamic) |
| `listRoot` | Transform | Transform with VerticalLayoutGroup inside a ScrollRect content; rows added at runtime |
| `rowPrefab` | GameObject | Row prefab GameObject (see Row prefab structure) |
| `emptyText` | Text | No items (shown only when list is empty) |
| `vehicleConfigs` | List<VehicleConfig> | List<VehicleConfig>: assign all 7 vehicle SOs (fallback: VehicleController.vehicles) |

Handlers (authored buttons -> persistent onClick, unless noted):

| method | button label | wiring |
|---|---|---|
| `OnVehicleShopClicked()` | Vehicle Shop | Button.onClick |
| `OnUpgradesClicked()` | Upgrades | Button.onClick |
| `OnCustomizationClicked()` | Customize | Button.onClick |
| `OnBackClicked()` | Back | Button.onClick |

### VehicleShop — `VehicleShopScreen` (ShopScreens.cs)

Rows: all vehicles, action 'Buy' / 'Owned' / 'Level N' (disabled when owned, level-locked or unaffordable). Buy asks via Confirmation, then selects the vehicle. Assign vehicleConfigs.

Fields to create + assign (plus inherited `id`=VehicleShop, `group`, `isModal`):

| field | type | label / default |
|---|---|---|
| `titleText` | Text | "Vehicle Shop" (set by code) |
| `cashText` | Text | $0 (dynamic) |
| `levelText` | Text | Level 1 (dynamic) |
| `listRoot` | Transform | Transform with VerticalLayoutGroup inside a ScrollRect content; rows added at runtime |
| `rowPrefab` | GameObject | Row prefab GameObject (see Row prefab structure) |
| `emptyText` | Text | No items (shown only when list is empty) |
| `vehicleConfigs` | List<VehicleConfig> | List<VehicleConfig>: assign all 7 vehicle SOs (fallback: VehicleController.vehicles) |

Handlers (authored buttons -> persistent onClick, unless noted):

| method | button label | wiring |
|---|---|---|
| `OnGarageClicked()` | Garage | Button.onClick |
| `OnBackClicked()` | Back | Button.onClick |

### Upgrades — `UpgradesScreen` (ShopScreens.cs)

Rows: 5 stats (handling/braking/energy/storage/durability), action 'Upgrade' / 'MAX'. Previous/Next cycle owned vehicles. Assign vehicleConfigs.

Fields to create + assign (plus inherited `id`=Upgrades, `group`, `isModal`):

| field | type | label / default |
|---|---|---|
| `titleText` | Text | "Upgrades" (set by code) |
| `cashText` | Text | $0 (dynamic) |
| `vehicleText` | Text | Bicycle (dynamic) |
| `listRoot` | Transform | Transform with VerticalLayoutGroup inside a ScrollRect content; rows added at runtime |
| `rowPrefab` | GameObject | Row prefab GameObject (see Row prefab structure) |
| `emptyText` | Text | No items (shown only when list is empty) |
| `vehicleConfigs` | List<VehicleConfig> | List<VehicleConfig>: assign all 7 vehicle SOs (fallback: VehicleController.vehicles) |

Handlers (authored buttons -> persistent onClick, unless noted):

| method | button label | wiring |
|---|---|---|
| `OnPreviousVehicleClicked()` | < Previous Vehicle | Button.onClick |
| `OnNextVehicleClicked()` | Next Vehicle > | Button.onClick |
| `OnGarageClicked()` | Garage | Button.onClick |
| `OnBackClicked()` | Back | Button.onClick |

### Customization — `CustomizationScreen` (ShopScreens.cs)

previewImage colour = selected paint. Choices save to SaveData outfit/helmet/bag/paint (free).

Fields to create + assign (plus inherited `id`=Customization, `group`, `isModal`):

| field | type | label / default |
|---|---|---|
| `titleText` | Text | "Customization" (set by code) |
| `cashText` | Text | $0 (dynamic) |
| `outfitText` | Text | Outfit: Default (dynamic) |
| `helmetText` | Text | Helmet: None (dynamic) |
| `bagText` | Text | Delivery bag: Red (dynamic) |
| `paintText` | Text | Vehicle paint: Blue (dynamic) |
| `previewImage` | Image | Image; colour set by code to selected paint |
| `hintText` | Text | (dynamic hint line) |

Handlers (authored buttons -> persistent onClick, unless noted):

| method | button label | wiring |
|---|---|---|
| `OnCycleOutfitClicked()` | Change Outfit | Button.onClick |
| `OnCycleHelmetClicked()` | Change Helmet | Button.onClick |
| `OnCycleBagClicked()` | Change Bag | Button.onClick |
| `OnCyclePaintClicked()` | Change Paint | Button.onClick |
| `OnGarageClicked()` | Garage | Button.onClick |
| `OnBackClicked()` | Back | Button.onClick |

### Profile — `ProfileScreen` (ShopScreens.cs)

nameInput + Save Name edits SaveData.playerName.

Fields to create + assign (plus inherited `id`=Profile, `group`, `isModal`):

| field | type | label / default |
|---|---|---|
| `titleText` | Text | "Profile" (set by code) |
| `nameText` | Text | Courier (dynamic) |
| `nameInput` | InputField | InputField, placeholder 'Courier name'; pre-filled from save |
| `levelText` | Text | Level 1 (dynamic) |
| `xpText` | Text | 0 / 500 XP (dynamic) |
| `xpSlider` | Slider | Slider 0..500, non-interactable, value set by code |
| `cashText` | Text | $0 (dynamic) |
| `reputationText` | Text | Reputation 0 (dynamic) |
| `deliveriesText` | Text | Deliveries: 0 (dynamic) |
| `cleanText` | Text | Clean deliveries: 0 (dynamic) |
| `earningsText` | Text | Lifetime earnings: $0 (dynamic) |
| `finesText` | Text | Lifetime fines: $0 (dynamic) |
| `bestTimeText` | Text | Best delivery: -- (dynamic) |
| `vehicleText` | Text | Bicycle (dynamic) |
| `districtText` | Text | Districts unlocked: 0 (dynamic) |

Handlers (authored buttons -> persistent onClick, unless noted):

| method | button label | wiring |
|---|---|---|
| `OnSaveNameClicked()` | Save Name | Button.onClick |
| `OnMissionsClicked()` | Missions | Button.onClick |
| `OnAchievementsClicked()` | Achievements | Button.onClick |
| `OnCustomizationClicked()` | Customize | Button.onClick |
| `OnBackClicked()` | Back | Button.onClick |

### Missions — `MissionsScreen` (ShopScreens.cs)

Rows from AchievementService.Missions, action 'Reward' / 'Done' (disabled). CheckAll() runs on show.

Fields to create + assign (plus inherited `id`=Missions, `group`, `isModal`):

| field | type | label / default |
|---|---|---|
| `titleText` | Text | "Missions" (set by code) |
| `summaryText` | Text | 0 / 7 complete (dynamic) |
| `listRoot` | Transform | Transform with VerticalLayoutGroup inside a ScrollRect content; rows added at runtime |
| `rowPrefab` | GameObject | Row prefab GameObject (see Row prefab structure) |
| `emptyText` | Text | No items (shown only when list is empty) |

Handlers (authored buttons -> persistent onClick, unless noted):

| method | button label | wiring |
|---|---|---|
| `OnAchievementsClicked()` | Achievements | Button.onClick |
| `OnBackClicked()` | Back | Button.onClick |

### Achievements — `AchievementsScreen` (ShopScreens.cs)

Rows from AchievementService.Definitions, action 'Reward' / 'Done' (disabled). CheckAll() runs on show.

Fields to create + assign (plus inherited `id`=Achievements, `group`, `isModal`):

| field | type | label / default |
|---|---|---|
| `titleText` | Text | "Achievements" (set by code) |
| `summaryText` | Text | 0 / 7 complete (dynamic) |
| `listRoot` | Transform | Transform with VerticalLayoutGroup inside a ScrollRect content; rows added at runtime |
| `rowPrefab` | GameObject | Row prefab GameObject (see Row prefab structure) |
| `emptyText` | Text | No items (shown only when list is empty) |

Handlers (authored buttons -> persistent onClick, unless noted):

| method | button label | wiring |
|---|---|---|
| `OnMissionsClicked()` | Missions | Button.onClick |
| `OnBackClicked()` | Back | Button.onClick |

### LevelUp — `LevelUpScreen` (ShopScreens.cs)

Level from static LevelUpScreen.PendingLevel (set by Success/Failure Continue from UIManager.PendingLevelUp). Assign vehicleConfigs + districtConfigs to list new unlocks.

Fields to create + assign (plus inherited `id`=LevelUp, `group`, `isModal`):

| field | type | label / default |
|---|---|---|
| `titleText` | Text | "Level Up!" (set by code) |
| `levelText` | Text | Level 1 (dynamic) |
| `unlocksText` | Text | (dynamic unlock lines; multi-line) |
| `xpText` | Text | 0 / 500 XP (dynamic) |
| `vehicleConfigs` | List<VehicleConfig> | List<VehicleConfig>: assign all 7 vehicle SOs (fallback: VehicleController.vehicles) |
| `districtConfigs` | List<DistrictConfig> | List<DistrictConfig>: assign all 6 district SOs |

Handlers (authored buttons -> persistent onClick, unless noted):

| method | button label | wiring |
|---|---|---|
| `OnContinueClicked()` | Continue | Button.onClick |
| `OnVehicleShopClicked()` | Vehicle Shop | Button.onClick |
| `OnCityMapClicked()` | City Map | Button.onClick |

### DistrictUnlock — `DistrictUnlockScreen` (ShopScreens.cs)

District from static DistrictUnlockScreen.PendingDistrict (set by CityMap rows), fallback first locked in districtConfigs. Assign districtConfigs (6 SOs). unlockButton field required.

Fields to create + assign (plus inherited `id`=DistrictUnlock, `group`, `isModal`):

| field | type | label / default |
|---|---|---|
| `titleText` | Text | "Unlock District" (set by code) |
| `districtNameText` | Text | (dynamic district name) |
| `descriptionText` | Text | (dynamic description) |
| `costText` | Text | Cost: $0 (dynamic) |
| `requiredLevelText` | Text | Requires level 1 (dynamic) |
| `cashText` | Text | Cash: $0 (dynamic) |
| `statusText` | Text | (dynamic: locked/ready guidance) |
| `unlockButton` | Button | Button 'Unlock District'; interactable toggled by code |
| `districtConfigs` | List<DistrictConfig> | List<DistrictConfig>: assign all 6 district SOs |

Handlers (authored buttons -> persistent onClick, unless noted):

| method | button label | wiring |
|---|---|---|
| `OnUnlockClicked()` | Unlock District (= unlockButton) | Button.onClick |
| `OnCityMapClicked()` | City Map | Button.onClick |
| `OnBackClicked()` | Back | Button.onClick |

### Headquarters — `HeadquartersScreen` (BusinessScreens.cs)

Collect button gathers passive income accrued since boot.

Fields to create + assign (plus inherited `id`=Headquarters, `group`, `isModal`):

| field | type | label / default |
|---|---|---|
| `titleText` | Text | "Headquarters" (set by code) |
| `businessLevelText` | Text | Business level 0 (dynamic) |
| `employeesText` | Text | Employees: 0 / 2 (dynamic) |
| `incomeText` | Text | (dynamic income line) |
| `cashText` | Text | $0 (dynamic) |
| `passiveText` | Text | (dynamic passive-income line) |
| `droneStatusText` | Text | Drone: not owned (dynamic) |

Handlers (authored buttons -> persistent onClick, unless noted):

| method | button label | wiring |
|---|---|---|
| `OnEmployeesClicked()` | Employees | Button.onClick |
| `OnBusinessUpgradesClicked()` | Business Upgrades | Button.onClick |
| `OnDroneClicked()` | Drone Management | Button.onClick |
| `OnCollectPassiveClicked()` | Collect Passive Income | Button.onClick |
| `OnBackClicked()` | Back | Button.onClick |

### Employees — `EmployeesScreen` (BusinessScreens.cs)

hireButton field required (interactable toggled).

Fields to create + assign (plus inherited `id`=Employees, `group`, `isModal`):

| field | type | label / default |
|---|---|---|
| `titleText` | Text | "Employees" (set by code) |
| `employeesText` | Text | Employees: 0 / 2 (dynamic) |
| `capText` | Text | Team capacity: 2 (dynamic) |
| `hireCostText` | Text | Hire cost: $2,000 (dynamic) |
| `payrollText` | Text | Salary: $35 / employee / hour (dynamic) |
| `incomeText` | Text | (dynamic income line) |
| `netText` | Text | Net profit: $0 / hour (dynamic) |
| `cashText` | Text | $0 (dynamic) |
| `hireButton` | Button | Button 'Hire Employee'; interactable toggled by code |

Handlers (authored buttons -> persistent onClick, unless noted):

| method | button label | wiring |
|---|---|---|
| `OnHireClicked()` | Hire Employee (= hireButton) | Button.onClick |
| `OnBusinessUpgradesClicked()` | Business Upgrades | Button.onClick |
| `OnBackClicked()` | Back | Button.onClick |

### BusinessUpgrades — `BusinessUpgradesScreen` (BusinessScreens.cs)

upgradeButton field required. Note: EconomyService.BusinessUpgradeCost = 5000*businessLevel, so level 0->1 costs $0 as implemented in Economy.

Fields to create + assign (plus inherited `id`=BusinessUpgrades, `group`, `isModal`):

| field | type | label / default |
|---|---|---|
| `titleText` | Text | "Business Upgrades" (set by code) |
| `levelText` | Text | Level 1 (dynamic) |
| `nextLevelText` | Text | Next level: 1 (dynamic) |
| `costText` | Text | Cost: $0 (dynamic) |
| `capText` | Text | Team capacity: 2 (dynamic) |
| `nextCapText` | Text | Capacity after upgrade: 4 (dynamic) |
| `cashText` | Text | $0 (dynamic) |
| `upgradeButton` | Button | Button 'Upgrade Business'; interactable toggled by code |

Handlers (authored buttons -> persistent onClick, unless noted):

| method | button label | wiring |
|---|---|---|
| `OnUpgradeClicked()` | Upgrade Business (= upgradeButton) | Button.onClick |
| `OnEmployeesClicked()` | Employees | Button.onClick |
| `OnBackClicked()` | Back | Button.onClick |

### DroneManagement — `DroneManagementScreen` (BusinessScreens.cs)

dispatchButton field required. Refreshes 4x/sec while visible (battery/timer).

Fields to create + assign (plus inherited `id`=DroneManagement, `group`, `isModal`):

| field | type | label / default |
|---|---|---|
| `titleText` | Text | "Drone Management" (set by code) |
| `statusText` | Text | Drone: ready - battery 100% (dynamic) |
| `batteryText` | Text | Battery: 100% (dynamic) |
| `batterySlider` | Slider | Slider 0..100, non-interactable, value set by code |
| `timeText` | Text | (dynamic drone timer line) |
| `payoutText` | Text | Payout per job: $150 (dynamic) |
| `dispatchButton` | Button | Button 'Dispatch Drone'; interactable toggled by code |

Handlers (authored buttons -> persistent onClick, unless noted):

| method | button label | wiring |
|---|---|---|
| `OnDispatchClicked()` | Dispatch Drone (= dispatchButton) | Button.onClick |
| `OnVehicleShopClicked()` | Vehicle Shop | Button.onClick |
| `OnBackClicked()` | Back | Button.onClick |

### PassiveEarnings — `PassiveEarningsScreen` (BusinessScreens.cs)

Boot amount already collected by GameBootstrap (PendingPassiveIncome) and displayed; Collect gathers anything since. Continue -> MainMenu from boot, Back when opened from Headquarters.

Fields to create + assign (plus inherited `id`=PassiveEarnings, `group`, `isModal`):

| field | type | label / default |
|---|---|---|
| `titleText` | Text | "While You Were Away" (set by code) |
| `amountText` | Text | Your team earned $0 (dynamic, emphasise) |
| `employeesText` | Text | Employees: 0 / 2 (dynamic) |
| `rateText` | Text | Profit rate: $0 / hour (dynamic) |
| `hintText` | Text | (dynamic hint line) |

Handlers (authored buttons -> persistent onClick, unless noted):

| method | button label | wiring |
|---|---|---|
| `OnCollectClicked()` | Collect | Button.onClick |
| `OnContinueClicked()` | Continue | Button.onClick |
| `OnHeadquartersClicked()` | Headquarters | Button.onClick |

### Notifications — `NotificationsScreen` (GameplayScreens.cs)

Rows newest-first from UIManager.NotificationHistory (max 30), display-only (no action button).

Fields to create + assign (plus inherited `id`=Notifications, `group`, `isModal`):

| field | type | label / default |
|---|---|---|
| `titleText` | Text | "Notifications" (set by code) |
| `listRoot` | Transform | Transform with VerticalLayoutGroup inside a ScrollRect content; rows added at runtime |
| `rowPrefab` | GameObject | Row prefab GameObject (see Row prefab structure) |
| `emptyText` | Text | No items (shown only when list is empty) |

Handlers (authored buttons -> persistent onClick, unless noted):

| method | button label | wiring |
|---|---|---|
| `OnClearClicked()` | Clear All | Button.onClick |
| `OnCloseClicked()` | Close | Button.onClick |

### Pause — `PauseScreen` (GameplayScreens.cs)

Resume uses GameBootstrap.ResumeGame() (unpause + Back). Settings/Help push over Pause; Back returns to Pause still paused.

Fields to create + assign (plus inherited `id`=Pause, `group`, `isModal`):

| field | type | label / default |
|---|---|---|
| `titleText` | Text | "Paused" (set by code) |
| `cashText` | Text | $0 (dynamic) |
| `levelText` | Text | Level 1 (dynamic) |
| `objectiveText` | Text | Waiting for orders... (dynamic) |

Handlers (authored buttons -> persistent onClick, unless noted):

| method | button label | wiring |
|---|---|---|
| `OnResumeClicked()` | Resume | Button.onClick |
| `OnSettingsClicked()` | Settings | Button.onClick |
| `OnHelpClicked()` | Help | Button.onClick |
| `OnSaveClicked()` | Save Game | Button.onClick |
| `OnCancelOrderClicked()` | Cancel Order | Button.onClick |
| `OnMainMenuClicked()` | Main Menu | Button.onClick |
| `OnQuitClicked()` | Quit | Button.onClick |

### Settings — `SettingsScreen` (SystemScreens.cs)

Wire every Slider/Toggle onValueChanged as a persistent listener with the DYNAMIC value (not a fixed constant) to the matching On*Changed handler. Ranges: volumes 0..1, steering 0.3..2 (code also sets min/max on show). Quality button cycles Low/Medium/High via GameBootstrap.SetQuality. Changes apply + save immediately.

Fields to create + assign (plus inherited `id`=Settings, `group`, `isModal`):

| field | type | label / default |
|---|---|---|
| `musicSlider` | Slider | Slider 0..1; wire onValueChanged -> OnMusicVolumeChanged (dynamic float) |
| `musicValueText` | Text | 80% (dynamic) |
| `sfxSlider` | Slider | Slider 0..1; wire onValueChanged -> OnSfxVolumeChanged (dynamic float) |
| `sfxValueText` | Text | 80% (dynamic) |
| `vehicleSlider` | Slider | Slider 0..1; wire onValueChanged -> OnVehicleVolumeChanged (dynamic float) |
| `vehicleValueText` | Text | 80% (dynamic) |
| `environmentSlider` | Slider | Slider 0..1; wire onValueChanged -> OnEnvironmentVolumeChanged (dynamic float) |
| `environmentValueText` | Text | 80% (dynamic) |
| `voiceSlider` | Slider | Slider 0..1; wire onValueChanged -> OnVoiceVolumeChanged (dynamic float) |
| `voiceValueText` | Text | 80% (dynamic) |
| `steeringSlider` | Slider | Slider 0.3..2; wire onValueChanged -> OnSteeringSensitivityChanged (dynamic float) |
| `steeringValueText` | Text | 1.0x (dynamic) |
| `vibrationToggle` | Toggle | Toggle 'Vibration'; wire onValueChanged -> OnVibrationChanged (dynamic bool) |
| `reducedMotionToggle` | Toggle | Toggle 'Reduced Motion'; wire onValueChanged -> OnReducedMotionChanged (dynamic bool) |
| `leftHandedToggle` | Toggle | Toggle 'Left-Handed Controls'; wire onValueChanged -> OnLeftHandedChanged (dynamic bool) |
| `titleText` | Text | "Settings" (set by code) |
| `qualityText` | Text | Graphics: Medium (dynamic; child Text of quality button or label beside it) |
| `hintText` | Text | (dynamic hint line) |

Handlers (authored buttons -> persistent onClick, unless noted):

| method | button label | wiring |
|---|---|---|
| `OnMusicVolumeChanged(float value)` | Music slider (= musicSlider) | Slider.onValueChanged, dynamic float |
| `OnSfxVolumeChanged(float value)` | Sound FX slider (= sfxSlider) | Slider.onValueChanged, dynamic float |
| `OnVehicleVolumeChanged(float value)` | Vehicle slider (= vehicleSlider) | Slider.onValueChanged, dynamic float |
| `OnEnvironmentVolumeChanged(float value)` | Environment slider (= environmentSlider) | Slider.onValueChanged, dynamic float |
| `OnVoiceVolumeChanged(float value)` | Voice slider (= voiceSlider) | Slider.onValueChanged, dynamic float |
| `OnSteeringSensitivityChanged(float value)` | Steering Sensitivity slider (= steeringSlider) | Slider.onValueChanged, dynamic float |
| `OnVibrationChanged(bool value)` | Vibration toggle (= vibrationToggle) | Toggle.onValueChanged, dynamic bool |
| `OnReducedMotionChanged(bool value)` | Reduced Motion toggle (= reducedMotionToggle) | Toggle.onValueChanged, dynamic bool |
| `OnLeftHandedChanged(bool value)` | Left-Handed Controls toggle (= leftHandedToggle) | Toggle.onValueChanged, dynamic bool |
| `OnCycleQualityClicked()` | Graphics Quality (label Text = qualityText) | Button.onClick |
| `OnResetSaveClicked()` | Reset Save | Button.onClick |
| `OnBackClicked()` | Back | Button.onClick |

### Help — `HelpScreen` (MenuScreens.cs)

Static copy set by code.

Fields to create + assign (plus inherited `id`=Help, `group`, `isModal`):

| field | type | label / default |
|---|---|---|
| `titleText` | Text | "Help" (set by code) |
| `bodyText` | Text | (body copy set by code) |
| `controlsText` | Text | (controls copy set by code) |

Handlers (authored buttons -> persistent onClick, unless noted):

| method | button label | wiring |
|---|---|---|
| `OnTutorialClicked()` | Tutorial | Button.onClick |
| `OnBackClicked()` | Back | Button.onClick |

### Confirmation — `ConfirmationScreen` (SystemScreens.cs)

Content/callbacks set only via UIManager.Confirm(title, body, onConfirm). Modal. Confirm/cancel label Texts are fields.

Fields to create + assign (plus inherited `id`=Confirmation, `group`, `isModal`):

| field | type | label / default |
|---|---|---|
| `titleText` | Text | "Are you sure?" (set by code) |
| `bodyText` | Text | (body copy set by code) |
| `confirmButtonText` | Text | Confirm (dynamic; child Text of Confirm button) |
| `cancelButtonText` | Text | Cancel (dynamic; child Text of Cancel button) |

Handlers (authored buttons -> persistent onClick, unless noted):

| method | button label | wiring |
|---|---|---|
| `OnConfirmClicked()` | Confirm (label Text = confirmButtonText) | Button.onClick |
| `OnCancelClicked()` | Cancel (label Text = cancelButtonText) | Button.onClick |

### SaveRecovery — `SaveRecoveryScreen` (SystemScreens.cs)

Shown by GameBootstrap when SaveService.RecoveredFromBackup. Continue -> PassiveEarnings if pending, else MainMenu.

Fields to create + assign (plus inherited `id`=SaveRecovery, `group`, `isModal`):

| field | type | label / default |
|---|---|---|
| `titleText` | Text | "Save Recovered" (set by code) |
| `bodyText` | Text | (body copy set by code) |
| `progressText` | Text | (dynamic recovered-progress line) |

Handlers (authored buttons -> persistent onClick, unless noted):

| method | button label | wiring |
|---|---|---|
| `OnContinueClicked()` | Continue | Button.onClick |
| `OnResetSaveClicked()` | Start Fresh | Button.onClick |

### Credits — `CreditsScreen` (MenuScreens.cs)

Static copy set by code.

Fields to create + assign (plus inherited `id`=Credits, `group`, `isModal`):

| field | type | label / default |
|---|---|---|
| `titleText` | Text | "Credits" (set by code) |
| `bodyText` | Text | (body copy set by code) |
| `versionText` | Text | Version 1.0 (set from Application.version) |

Handlers (authored buttons -> persistent onClick, unless noted):

| method | button label | wiring |
|---|---|---|
| `OnBackClicked()` | Back | Button.onClick |

## Builder checklist

- [ ] 34 panels, ids unique and matching the tables; all in UIManager.screens.
- [ ] Every listed field assigned; row prefab assigned on all 8 list screens.
- [ ] vehicleConfigs (7) + districtConfigs (6) assigned as noted above.
- [ ] Minimap RenderTexture on Hud.minimapImage + CityMap.mapImage;
      minimap camera follows player, Minimap layer culling.
- [ ] Hud input/vehicle refs; TouchButton actions + joystick refs set;
      EventSystem present.
- [ ] Settings sliders/toggles wired with dynamic values.
- [ ] No persistent listeners on row prefab ActionButton.
- [ ] Panels start in any active state (UIManager hides all in Awake);
      UIManager GameObject itself stays active.
