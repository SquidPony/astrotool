# Decisions

Newest first. Why a decision was made and when, so later sessions don't re-litigate it.

## 2026-12-09 Telescope targets: the dark window and the list
- **Dark window:** Sun's centre (geometric) below −12°, i.e. from nautical dusk to nautical dawn; astronomical darkness
  (−18°) never comes in summer at the latitudes of Britain and north, so −12° keeps a usable list all year. If it is
  already dark, from now to dawn; otherwise the next window within 24 h. No −12° night: −6°, then the horizon, each with
  a note; midnight sun: the 6 h around the Sun's lowest point; polar night: 24 h. Sun sampled every 10 min, crossings
  bisected to ~10 s; objects sampled every 10 min plus the window's ends (apparent altitude, refraction on).
- **Equipment filter is an exact match** on the least equipment that shows an object well (eye / binoculars / small
  70-100 mm / larger 150 mm+), not "everything this equipment can reach": with "up to" semantics the largest class
  would be the whole list.
- **Notes only state figures we are sure of** (WDS separations and magnitudes, GCVS ranges and periods, rounded);
  others are left out. Objects missing from the app's catalogues were added from OpenNGC (deep sky) or dropped (stars).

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
- **Star catalogue to V 8.0 (2026-12-08):** 41,057 Hipparcos stars (was 9,827 to V 6.59). The conventional naked-eye
  limit is 6.5, but practised observers at the darkest sites reach 7.6 to 8.0 (Bortle class 1), so the old file could
  not show everything the best eyes see. Rows from `scripts/data/extend_stars.py` (CfA VizieR mirror; CDS was down),
  checked against the old rows: identical positions for all 9,827. Hipparcos is complete to V 7.3 at worst, so the
  last half-magnitude is slightly thin. No names for the added stars.
- **Owner latitude (2026-12-03):** all previous code/UI was made by older agents and may be discarded freely.

## 2026-12-03 Automated UI testing via WebView2 DevTools, app runs offscreen
- `scripts/qa/start-app.ps1` launches the Windows build on StudioKit's hidden desktop with
  `--remote-debugging-port`; `scripts/qa/cdp.ps1` drives it (JS eval, screenshots). No app changes needed, and it
  keeps windows off the owner's screen (StudioKit quiet rule).
- Note: Blazor caches JS interop function lookups, so wrapping `window.AstroTool.*` after load does not intercept calls.

## 2026-12-03: Vendor Astronomy Engine and correct it for deep time
Measured against JPL DE441 (Horizons), Astronomy Engine 2.1.19 drifts far from the present: at 2000 BCE the Moon is
~54' off, the Sun 4.5', Jupiter 21'; at 3000 BCE the Moon ~98'. Precession and nutation are fine (< 0.4').
The Moon's error is mostly a t-squared term (its 1954 lunar theory uses an older tidal acceleration).
For an archaeoastronomy user this matters (lunar standstills, solstice alignments), so we vendored the single MIT
source file (`AstroTool.Core/Vendor/AstronomyEngine`, exact v2.1.19) and patched in empirical corrections to Earth's,
the planets' and the Moon's coordinates, fitted to DE441 at 2,400 random epochs 3000 BCE – 3000 CE and checked on 400
others (results table in the Vendor README; Sun 0.1', Moon 1', Venus 0.13', Saturn 13.5' worst case).
A regular sampling grid was tried first and aliased the periodic errors into the fit: use random epochs.
Alternatives rejected for now: shipping Chebyshev fits of DE441 (tens of MB), porting ELP/MPP02 (large, slower to verify).
Also: time is `SkyTime` (UT days since J2000) everywhere, so BCE dates work; calendars are proleptic Julian/Gregorian
with astronomical year numbering; the observer clock uses the time zone 1900–2200 and local mean time otherwise.
