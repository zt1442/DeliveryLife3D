# UI Reconstruction — v1.1 (wireframes + design system notes)

Scope this milestone: main menu, HUD, delivery result deep-polished;
other 31 screens get font/design-system consistency (no layout
regressions). Full 34-screen redesign remains post-approval scope.

## Design system

- Typography: **Poppins** (SIL OFL 1.1, staged from Google Fonts).
  Regular = body, SemiBold = bold/labels, ExtraBold = display/logo
  (≥56 px). Legacy `Text` with real font weights replaces faux bold.
  TextMeshPro decision: TMP is not in the package manifest; converting
  323 Texts + every screen field type + builder reflection contract
  for SDF crispness was judged higher-risk than dynamic-font Poppins
  at 1920×1080 reference resolution. Revisit if text blur is reported
  on low-DPI displays.
- Palette (unchanged GDD): blue #2478ED, green #24B878, gold #FFC344,
  red #EF5350, navy #192B45, soft white #F4F7FC.
- Components: existing 9-slice sprite system (panels, pills, chips,
  circles, icons) — see UI_POLISH.md inventory.
- Canvas split: static screens canvas + dynamic HUD canvas
  (sortingOrder 10). HUD 0.1 s text refreshes no longer rebuild the
  menu-screen batch.
- Raycast targets: decorative graphics off (builder Optimize pass);
  only buttons/sliders/toggles/inputs/scroll/joystick/touch buttons
  and screen roots receive raycasts.
- Safe area: SafeAreaFitter root per screen (unchanged), responsive
  1920×1080 scaler, match 0.5.

## Wireframes (1920×1080 reference)

### Main menu (cinematic)
```
┌──────────────────────────────────────────────────────────────┐
│ [cash chip] [level chip]              [settings] [help]      │
│                                                              │
│        DELIVERY LIFE 3D (ExtraBold logo, layered)            │
│        tagline                                               │
│   ┌─────────────┐      live-city showcase camera orbits      │
│   │  ▶  PLAY    │      courier + bicycle at spawn            │
│   └─────────────┘      (banner + restaurants backdrop)       │
│   [Garage][Shop][Upgrades][Missions][Achievements]           │
│   [Districts][Business][Drone][Profile][Credits]  icon cards │
│ [utility row]                                    v1.1.0      │
└──────────────────────────────────────────────────────────────┘
```
Menu backdrop is the live 3D city (CameraRig menu showcase orbit),
not a static image. Play is the single prominent primary action.

### HUD (gameplay)
```
┌──────────────────────────────────────────────────────────────┐
│ [cash/level/XP card]        [timer pill]   [minimap+arrow]   │
│ [objective + GPS distance]                 [pause][phone]    │
│                                            [map][alerts]     │
│        GPS ribbon + beacon in world        [camera]          │
│ [offer banner / toasts centre-top]                           │
│ [joystick]        [speed chip] [Interact]  [Gas][Brake]      │
└──────────────────────────────────────────────────────────────┘
```
- Minimap: static builder-drawn map texture, north-up, player-centred
  110 m span, gold player arrow, blue GPS route dots. No minimap
  camera (was re-rendering the city every frame).
- Touch controls (joystick/Gas/Brake) hidden on desktop
  keyboard/mouse; shown on touch devices. Desktop: WASD/arrows drive,
  mouse drag orbits camera, scroll zooms, Space brake, E interact,
  M map, C recenter, Esc pause. Gamepad: left stick + A interact,
  B/LB brake, Y map, X recenter, Start pause.
- Irrelevant controls hidden: interact prompt only near target
  stopped; offer banner only when an offer exists; timer pill warns
  red ≤15 s.

### Delivery result (Success)
```
┌──────────────────────────────────────────────────────────────┐
│              ★ ★ ★  (staggered pop, sunburst)                │
│              Delivery Complete!                              │
│        base + on-time + clean − fines = net (count-up)       │
│        XP gained / level progress                            │
│              [ Continue ]  [ Next Order ]                    │
└──────────────────────────────────────────────────────────────┘
```

## Remaining 31 screens
Same header/card/button/list design system, Poppins throughout,
entrance transitions, safe-area roots. Known pre-existing defects
(SCREEN_REVIEW): menu tagline partly behind roof (backdrop is live
city now), CityMap title overlap, HUD Brake/Reverse labels under
circles, Credits text tight — re-check in v1.1 screenshots.
