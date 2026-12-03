# Decisions

Newest first. Why a decision was made and when, so later sessions don't re-litigate it.

## 2026-12-03 Replace the hand-rolled ephemeris with Astronomy Engine
- **What:** AstroTool.Core computes Sun/Moon/planet/Galilean-moon positions, rise/set/culmination, moon phases,
  eclipses and seasons with Astronomy Engine (`CosineKitty.AstronomyEngine` 2.1.19, MIT, zero dependencies).
- **Why:** accuracy is the top requirement of the original brief (PR #1 prompt). The old engine (Copilot, 2026-04)
  was simplified VSOP87 "secular elements" + a 15-term lunar series, and its star code was outright wrong
  (e.g. Altair RA 9.72h vs true 19.85h on 2026-12-03: the proper-motion step garbles RA), yet its 88 tests passed.
  Astronomy Engine is validated against JPL Horizons/NOVAS to ~1 arcminute.
- **Checked before adding (standing rule):** OSV query for the NuGet package returned no advisories; the release is
  from 2023-12-14; no transitive dependencies.
- **Stars:** catalog J2000 positions + proper motion, rotated to the observer's horizon with Astronomy Engine's
  precession/nutation matrices (one matrix per frame), refraction applied. Annual aberration (<=20") ignored.
- **Owner latitude (2026-12-03):** all previous code/UI was made by older agents and may be discarded freely.

## 2026-12-03 Automated UI testing via WebView2 DevTools, app runs offscreen
- `scripts/qa/start-app.ps1` launches the Windows build on StudioKit's hidden desktop with
  `--remote-debugging-port`; `scripts/qa/cdp.ps1` drives it (JS eval, screenshots). No app changes needed, and it
  keeps windows off the owner's screen (StudioKit quiet rule).
- Note: Blazor caches JS interop function lookups, so wrapping `window.AstroTool.*` after load does not intercept calls.
