# UI Polish — Design System (Polished Vertical Slice, Workstream A)

Professional UI/UX redesign replacing prototype rectangles. Architecture
unchanged: authored Canvas hierarchy via `SceneBuilder.Ui.cs`, persistent
listeners only, no runtime-generated UI hierarchy (runtime sprite/tint swaps
use builder-authored references). No new packages: legacy `Text` (no TMP in
manifest) with Outline/Shadow layering for logo/title treatment.

Palette (GDD v0.2): blue `#2478ED`, green `#24B878`, gold `#FFC344`,
red `#EF5350`, navy `#192B45`, soft white `#F4F7FC`. Rounded cartoon forms,
vertical gradient + top gloss + soft drop shadow baked into sprites,
icon + text everywhere, `SafeAreaFitter` root on every screen.

## Sprites — `Assets/UI/Sprites/` (100 PNGs, ~1.5 MB)

Generated with PIL at 4x supersampling by
`Assets/UI/Tools/generate_sprites.py.txt`
(`python3 generate_sprites.py.txt` regenerates PNGs **and** `.meta` files).
Each `.meta` sets Sprite import (`textureType: 8`, single sprite, mipmaps
off, max 512) and the 9-slice border below. `SceneBuilder.Ui.LoadSprite`
loads via `AssetDatabase.LoadAssetAtPath<Sprite>`; a missing sprite logs one
warning and falls back to a tinted plain Image — the build never breaks.

| Group | Sprites | Size | 9-slice border (L,B,R,T) |
|---|---|---|---|
| Panels | `panel_white/navy/blue/green/gold/red/slate`, `panel_navy_translucent` | 256² | 64,64,64,64 |
| Cards | `card_white`, `card_soft` | 256×160 | 56,56,56,56 |
| Pill buttons | `pill_blue/green/gold/red/navy/white/slate` | 256×128 | 72,56,72,56 |
| Chips | `chip_navy/white/blue/gold/green/red`, `chip_navy_translucent` | 256×96 | 48,40,48,40 |
| Bars | `bar_track`, `bar_track_dark`, `bar_fill_green/blue/gold/red/white` (white = tintable) | 256×64 | 32,28,32,28 |
| Circular buttons | `circle_blue/green/gold/red/navy/white`, `circle_navy_translucent` | 192² | — (Simple) |
| Joystick | `joystick_base` 256², `joystick_knob` 192² | | — |
| Controls | `toggle_track_on/off` 160×96 (44,40,44,40), `toggle_knob`/`slider_handle` 96², `checkbox_on/off` 96² (30s), `input_field` 256×96 (40,36,40,36) | | |
| Frames/decor | `minimap_frame` 256² (48s, transparent centre), `logo_emblem` 256², `glow_soft` 256², `sunburst` 512², `skyline` 1024×256, `backdrop_gradient` 512² | | |
| Icons (47) | `icon_play pause check x arrow_right arrow_up chevron_left/up/down star coin clock pin gear profile phone garage car bike package trophy home sound vibration map bell target horn brake cash bolt shield flag lock wrench chart users building drone gift list help refresh exit save heart warning` | 128² | — white glyphs, tint via `Image.color` |

## Runtime motion — `Assets/Scripts/UI/UiAnim.cs` (new)

- `UiMotion.ReducedMotion` reads `SaveData.reducedMotion` (Settings toggle);
  every animation below collapses to instant/fade-only when on.
- `PressScaleButton` — authored on every Button, toggle and HUD touch
  button; 0.92 press scale, spring back.
- `SafeAreaFitter` — keeps each screen's `SafeArea` root inside
  `Screen.safeArea`, re-applies on resize/rotation.
- `UiIdleBob` (emblem, PLAY pulse, bike showcase, stars), `UiSlowSpin`
  (success/level-up sunburst).
- Screen transitions in `ScreenPanel.SetVisible`/`PlayEntrance`: fade +
  slide + scale (modal 0.92→1, others 0.97→1) with staggered
  `entranceItems`, unscaled time, transforms restored on hide.
- HUD feedback: cash counter ticks toward target + chip pop on increase,
  timer pill turns red (`chip_red` swap) and pulses ≤15 s, toasts/offer
  banner slide+fade in, joystick knob springs back and scales while held.
- Success: stars pop staggered (1 base +1 on-time +1 clean), net payout
  counts up. Package condition bar is **derived** (no condition field in
  the order model): 100 − 15×violations while carrying, green/gold/red.

## Screen construction

`SceneBuilder.Ui.cs` keeps the reflection contract (public fields +
`On*Clicked`/`On*Changed` handlers, persistent listeners) and adds:
header band with icon badge + title, gold accent, content rows as icon
cards, pill buttons with icons (green primary / gold economy / blue
secondary / slate back-close-cancel / red reset), styled sliders
(track/fill/handle sprites), pill toggles (track sprite swap + knob slide
in `SettingsScreen.ApplyToggleVisuals`), framed scroll lists with authored
scrollbar, row prefab as icon card. `*ButtonText` fields now point at the
matching button's label Text (Confirmation/Tutorial/MainMenu).

Custom builders: **MainMenu** (backdrop gradient+skyline, emblem + layered
logo, courier showcase frame, big green PLAY pill, 10 icon cards, cash/
level/player chips, settings/help circles, utility row, version footer)
and **HUD** (status card, timer pill, objective card + GPS chip, framed
minimap + circular pause/phone/map/alerts/camera, speedometer chip,
styled toasts/banner, sprite joystick + circular gas/brake/reverse/horn,
interact pill). Splash/Loading get emblem + logo over the backdrop.

**Live-city hooks for other workstreams:** `MainMenuScreen.backdropRoot`
(disable when the city camera frames the menu) and
`MainMenuScreen.courierShowcaseRoot` (align the 3D courier to this rect;
authored bike icon/vehicle/XP readouts sit inside it).

## Per-screen polish level

| Level | Screens |
|---|---|
| Deep (custom layout) | MainMenu, Hud, Splash, Loading |
| Deep (styled + decor/anim) | Success (sunburst, stars, count-up), Failure (red header, reason card), Phone (navy panel, green header), OrderDetails, Pickup, Handover, Pause (navy panel), Settings (icon slider rows, pill toggles), Garage (list cards), LevelUp + PassiveEarnings (sunburst) |
| Consistent reskin | NewGame, Tutorial, CityMap, VehicleShop, Upgrades, Customization, Profile, Missions, Achievements, DistrictUnlock, Headquarters, Employees, BusinessUpgrades, DroneManagement, Notifications, Help, Confirmation, SaveRecovery, Credits |

All 34 screens share the header/card/button/list design system, safe-area
root and entrance transition.

## Field-contract notes (for integration compile)

- No existing serialized field renamed/removed. New builder-assigned fields:
  `ScreenPanel.panelRoot`, `ScreenPanel.entranceItems`,
  `MainMenuScreen.versionText/backdropRoot/courierShowcaseRoot`,
  `SuccessScreen.star1/star2/star3`,
  `SettingsScreen.toggleOnSprite/toggleOffSprite`,
  `HudController.packageConditionSlider/packageConditionFill/timerPillImage/
  timerPillNormalSprite/timerPillWarningSprite/cashChip`.
  Reflection pass skips base-class fields (`SkipField`) and handles `Sprite`
  fields explicitly; `star*` Images are authored in the Success branch.
- Sprite `.meta` files are hand-authored (Unity 6 TextureImporter format);
  first Editor import must confirm they parse and borders stick — if Unity
  rewrites them, re-check `spriteBorder` values against the table above.
- Verified without Editor: brace/paren balance on all UI files, every
  literal sprite/icon name referenced exists on disk, every direct builder
  field assignment has a matching declaration. **Not** visually verified —
  screenshots pending the integration pass (panel proportions, text fit in
  cards, header title offset, menu card grid vs showcase overlap at
  non-16:9 aspects are the main things to eyeball).
