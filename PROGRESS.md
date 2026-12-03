# PROGRESS (remove when finished)

## Goal
Make AstroTool meet its original brief (Copilot PR #1 "Original prompt": phone-first MAUI Blazor Hybrid app with
desktop build; all planets and moons, stars and deep-sky objects; live sky view + planar solar-system view +
"hold the phone up" window mode; time travel/animation over a range; GPS-based alerts incl. solar/lunar noon,
rise/set; orbit + ecliptic projections with Sun and Moon paths on by default; tap any object for full stats;
scientific accuracy above all). Owner (2026-12-03): old code/UI may be discarded freely; run with it, they steer.
Main user: owner's mother, PhD in archaeoastronomy -> expert depth, deep time, horizon/azimuth work.

## Done (branch feat/make-functional, pushed to origin; no PR)
- Engines: SkyEngine/EventEngine on Astronomy Engine, JPL-verified (bodies < 1', rise/set < 90 s). 48 tests.
- Data: Hipparcos V<6.6 (9,827 stars, HIP2 astrometry), d3-celestial constellations/bounds, Messier
  (scripts/data/build_sky_data.py; sources in its header).
- Sky view rebuilt (wwwroot/js/sky.js + Components/Sky/*): stereographic camera (dome/horizon/window), refraction,
  daylight sky, constellations, Sun/Moon daily paths, planet tracks, phases, Galilean moons, tap -> details sheet
  (observer time zone), search, layers (persisted), time bar + time sheet (jump to events, range playback).
- Window mode: SensorService on fused OrientationSensor + magnetic declination; button shown when supported.
- Events page (observer tz, filters, jump to sky), Settings (GPS, preset sites, manual + tz, night vision, credits).
- UiActions: goal-based self-navigating actions, `AstroTool.actions.run(name, args)` for QA/tutorials.
- Android: release APK built and installed on the phone 2026-12-03 04:45 (not launched: phone was in use).

## How to run things
- Windows QA: `pwsh -NoProfile -File scripts/qa/start-app.ps1 -Build` then `scripts/qa/tour-sky.ps1`
  (screenshots in artifacts/qa/tour). Helpers in scripts/qa/cdp.ps1 (Connect-Cdp, Wait-AppReady, Invoke-AppAction).
- APK: `pwsh -NoProfile -File scripts/android/build-apk.ps1 [-Install] [-Device ip:port]` (pins SDK 10.0.100 +
  JDK 21, target android36.1; Android TFM is opt-in via -p:EnableAndroidTarget=true).
- Phone: Wi-Fi adb, find port with `adb mdns services`; follow StudioKit tools/android-and-adb.md (message other
  sessions before launch/screencap).

## Next (in order)
1. App icon (default .NET icon now).
2. Solar system view rewrite (Earth+Moon, moons on zoom, time bar), replacing old skymap.js renderSolarSystem.
3. Deep time: DateTime can't do BCE. Introduce an astronomical time type (JD/UT days, proleptic Julian/Gregorian,
   astronomical year numbering), show ΔT and its uncertainty; 3D space-motion star propagation (needs radial
   velocities); check Astronomy Engine precession validity numerically. See docs/research/archaeoastronomy-needs.md.
4. Archaeoastronomy tools: horizon azimuth lines for solstices/equinoxes/cross-quarters and lunar standstills;
   declination from azimuth + horizon altitude; heliacal rising; custom horizon profile.
5. OpenNGC deep-sky catalogue (CC BY-SA approved by owner; keep that file CC BY-SA + credits).
6. Android notifications for event alerts (vet any package; or native AlarmManager).
7. Live data (optional): docs/research/live-data-sources.md (written from memory: verify endpoints first).

## Owner decisions 2026-12-03
- GitHub Actions: both workflows manual-only and disabled on GitHub (`gh workflow enable` to undo).
- Pushing feat/make-functional to origin is OK (no PR, nothing on main). Remote uses SSH.
- CC BY-SA data OK (OpenNGC); keep such files under CC BY-SA with attribution.
- Android SDK platform 36 install needs licence acceptance: not done (owner's call); using installed 36.1.
