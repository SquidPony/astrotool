# PROGRESS (remove when finished)

## Goal
Make AstroTool meet its original brief (Copilot PR #1 "Original prompt": phone-first MAUI Blazor Hybrid app with
desktop build; all planets and moons, stars and deep-sky objects; live sky view + planar solar-system view +
"hold the phone up" window mode; time travel/animation over a range; GPS-based alerts incl. solar/lunar noon,
rise/set; orbit + ecliptic projections with Sun and Moon paths on by default; tap any object for full stats;
scientific accuracy above all). Owner (2026-12-03): old code/UI may be discarded freely; run with it, they steer.
Main user: owner's mother, PhD in archaeoastronomy -> expert depth, deep time, horizon/azimuth work.

## Done (branch feat/make-functional, pushed to origin; no PR)
- Engines: SkyEngine/EventEngine on a vendored, DE441-corrected Astronomy Engine (Vendor/AstronomyEngine/README.md):
  present-day JPL checks pass (bodies < 1', rise/set < 90 s); 3000 BCE-3000 CE worst cases Sun 0.1', Moon 1.1'.
- Time: SkyTime (UT days) everywhere, BCE dates, proleptic Julian/Gregorian, ΔT +- sigma, LMT for historical dates.
- Data: Hipparcos V<6.6 (9,827 stars, 3D space motion), constellation figures tied to stars, Messier.
- Sky view (wwwroot/js/sky.js + Components/Sky/*): dome/horizon/window camera, refraction, daylight, Sun/Moon
  paths, planet tracks, phases, Galilean moons, details sheet, search, layers, time bar/panel (any era, ranges).
- Archaeo: solstice/equinox/cross-quarter/standstill lines, centre declination readout, Sightline panel.
- Solar system view (wwwroot/js/system.js): heliocentric, orbits, tilt, compressed scale, Earth-Moon, Jupiter.
- Events (observer clock, filters, jump to sky), Settings (GPS, sites, manual + tz, night vision, credits).
- UiActions (`AstroTool.actions.run`) for QA/tutorials; app icon; Android APK on the phone (stable debug key).
- 115 tests.

## How to run things
- Windows QA: `pwsh -NoProfile -File scripts/qa/start-app.ps1 -Build` then `scripts/qa/tour-sky.ps1`
  (screenshots in artifacts/qa/tour). Helpers in scripts/qa/cdp.ps1 (Connect-Cdp, Wait-AppReady, Invoke-AppAction).
- APK: `pwsh -NoProfile -File scripts/android/build-apk.ps1 [-Install] [-Device ip:port]` (SDK 10.0.100 + JDK 21,
  android36.1, debug keystore). Don't edit sources while it builds (a build collided with edits once).
- Phone: Wi-Fi adb, `adb mdns services` for the port; StudioKit tools/android-and-adb.md (message other sessions
  before launch/screencap). Not yet launched on the phone by me (it was in use).
- Refit long-term corrections: `python -I scripts/data/fetch_de441_samples.py <dir>` then
  `ASTROTOOL_DE441_DIR=<dir> ASTROTOOL_WRITE_COEFFS=1 dotnet test --filter WriteCoefficients`.

## Next (in order)
1. Lunar standstill scanner (actual monthly extreme declinations, past and future) and heliacal rising calculator.
2. OpenNGC deep-sky catalogue (CC BY-SA approved; keep that file CC BY-SA + credits).
3. Android notifications for event alerts (native AlarmManager or vetted package).
4. Horizon profile import (HeyWhatsThat CSV / manual), compass Sun-sight calibration, measurement log export.
5. Live data (optional): docs/research/live-data-sources.md (written from memory: verify endpoints first).
6. Polish: label collisions in the solar-system view, Moon orbit ring, tutorial layer on UiActions.

## Owner decisions 2026-12-03
- GitHub Actions: both workflows manual-only and disabled on GitHub (`gh workflow enable` to undo).
- Pushing feat/make-functional to origin is OK (no PR, nothing on main). Remote uses SSH.
- CC BY-SA data OK (OpenNGC); keep such files under CC BY-SA with attribution.
- Android SDK platform 36 install needs licence acceptance: not done (owner's call); using installed 36.1.
