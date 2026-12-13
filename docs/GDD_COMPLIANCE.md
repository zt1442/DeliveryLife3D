# GDD v0.2 Compliance — v1.1.0 vertical slice

Date: 2026-12-13. Basis: Phase 1 audit (AUDIT_BASELINE.md §3)
re-checked against the v1.1 build and the RealDrag delivery-loop
test (accept → GPS road route → pickup → reroute → handover →
Success screen, net payout 165, cash increased).

## Implemented and verified this milestone

- Order lifecycle receive → accept → navigate (A* road-graph GPS,
  route ribbon/beacon, recalculation after pickup) → collect →
  navigate → deliver → itemized settlement (base + on-time +
  clean − fines) → upgrade path preserved
- Legal deadlines: deadline ≥ 60 s verified in test (60–62 s on
  sampled orders); deadlines account for travel time
- 7 vehicles with per-vehicle handling configs and GDD prices
  (bicycle free … drone 60,000; validator-checked)
- Traffic signals (16 intersections), NPC cars/pedestrians
  (Kenney Mini animated pedestrians, pooled)
- Violations/fines, economy, upgrades, business/employees
  simulation, drone dispatch, achievements, missions
- 34 UI screens, Poppins typography (GDD-specified), design
  system consistency; menu/HUD/result deep-polished
- Save: versioned JSON + backup/migration; WebGL FS.syncfs flush
  after save (reload persistence of progress not yet proven —
  see BROWSER_COMPATIBILITY.md)
- Tutorial, accessibility settings, adaptive quality presets

## Gaps carried from audit (not in this milestone's scope)

| GDD item | Status |
|---|---|
| 6 districts geometry | Configs/unlock UI only; 1 polished neighborhood built (milestone scope) |
| Character selection | Name entry only; one courier |
| Mount/dismount, walk mode | Always seated; no mount code |
| Customer/restaurant worker characters | Pedestrian reuse only |
| Multi-order capacity | Config displayed; single active order enforced |
| Customization visual swap | Paint/bag colour only |
| Drone management | Dispatch simulation; flyable drone exists |
| Business/employees | Simulation; no visible HQ interior |
| Audio mixer groups / music tracks | 62 procedural cues, no mixer asset, no recorded tracks |
| Animation clips/blend trees/IK (courier) | Procedural pedalling; pedestrians now have idle/walk clips |
| Language setting | Absent |
| Weather, day/night | Absent (GDD expansion scope) |
| iOS build | Absent (brief: WebGL primary, Android retained) |
| Full-game content targets (60–100 SFX, 80–120 icons, 25–40 clips) | Below: 62 cues, 47 icons, 2 pedestrian clips |

Expansion beyond the neighborhood (districts, vehicles polish,
business systems) is gated on Harry's approval of this milestone,
per the reconstruction brief.
