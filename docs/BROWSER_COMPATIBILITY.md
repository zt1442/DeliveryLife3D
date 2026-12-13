# Browser Compatibility — v1.1.0 (only what was actually tested)

Date: 2026-12-13. Build: WebGL Brotli, 14.75 MB, custom loading
template, IL2CPP Medium stripping + link.xml, WASM 64 MB initial /
1024 MB max, data caching, decompression fallback.

## Tested

| Browser | Environment | Result |
|---|---|---|
| Firefox 162.0 | Headless, Xvfb, Mesa software WebGL, Selenium/geckodriver 0.36, localhost server with `Content-Encoding: br` + correct MIME for .wasm/.js/.data | **Pass**: loading page → main menu in 6–10 s cold; Play → tutorial → Skip → HUD; order offer banner with Accept/View/Decline; W key drives bicycle (25 km/h shown); joystick drag attempted; page reload returns to menu with no error screen. Screenshots: Screenshots/webgl_v11_*.png. rAF 2.9–4.0 FPS (software rendering only — not a GPU number). |

Notes from the test:
- Headless Firefox without WebGL prefs shows the template's
  "Your browser does not support WebGL" banner correctly (error
  path verified).
- Touch controls (joystick/Gas/Brake) are visible in desktop
  Firefox alongside keyboard control. Brief Phase 7 prefers hiding
  them on desktop; current build shows both (see KNOWN_ISSUES.md).
- Save persistence: reload returned to menu cleanly; cash/XP were
  $0 before and after, so persistence of progress across reload
  was **not** proven by this run. SaveService flushes via
  FS.syncfs (SaveSync.jslib) after every save; needs a
  progress-then-reload test on a real browser profile.
- Console errors: Selenium/geckodriver does not expose browser
  console logs here; no error banner or crash was observed.
  Console-error verification is therefore partial.

## Not tested (do not claim)

- Chrome, Edge, Safari (desktop), Android Chrome, iOS Safari —
  no binaries available in this VM (sandboxed Chromium cannot
  reach localhost; Playwright browser download is policy-blocked).
- Real GPU performance, fullscreen behaviour, browser resize,
  tab-switch/focus-loss in a real browser, audio autoplay after
  first interaction (code defers music to first input; not
  verified audibly), 30-minute stability, memory usage over time,
  HTTPS hosting/CDN caching headers (only localhost tested).

## Hosting requirements (for deployment)

Serve `.unityweb` files with `Content-Encoding: br` and MIME
`application/wasm` (.wasm), `application/javascript` (.js),
`application/octet-stream` (.data); HTTPS required for
IndexedDB save persistence in some browsers.
