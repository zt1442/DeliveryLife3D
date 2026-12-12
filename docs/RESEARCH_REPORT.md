# Research Report — Delivery Life 3D

Source of truth: Harry's GDD v0.2 PDF (original concept pp.2-11 + production supplement p.12+, supplement takes precedence). No external store reference was supplied; no web research was needed because the GDD is a complete specification. Confidence labels:

- OBSERVED (from GDD): landscape offline-first single-player Unity URP, adult courier, bicycle start, delivery loop, traffic compliance fines, exact settlement numbers, vehicle prices/capacities, 34 UI screens, palette, audio mixer groups, architecture modules, save requirements, performance targets (30 FPS low-end, <250 MB), QA acceptance tests, full-game asset quantities are estimates not MVP.
- INFERRED (implementation choices): right-hand traffic, one neighborhood district grid (avenues at ±22/±66), arcade Rigidbody vehicle model, waypoint lane graph instead of NavMesh, procedural synthesized audio (original, no licensing risk), procedural courier animation (no clip assets), legacy uGUI Text (no TMP), deadline formula clamp(distance/6.5*1.6+30, 60, 300)s, XP 50/delivery, level = 1 + XP/500, upgrade cost 200*(level+1), employee economics 90 income / 35 salary per hour capped 8h.
- UNKNOWN / open decisions (GDD): city setting, final courier design, device baseline, monetization, final economy tuning after playtest, staffing/schedule. Defaults chosen above; Harry can change.
