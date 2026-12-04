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
- Data: Hipparcos V<6.6 (9,827 stars, 3D space motion), constellation figures tied to stars, OpenNGC deep sky
  (2,375 objects, CC BY-SA 4.0) + Messier.
- Sky view (wwwroot/js/sky.js + Components/Sky/*): dome/horizon/window camera, refraction, daylight, Sun/Moon
  paths, planet tracks, phases, Galilean moons, details sheet, search, layers, time bar/panel (any era, ranges),
  measured skylines (horizon profiles per site).
- Archaeo: solstice/equinox/cross-quarter/standstill lines, centre declination readout, Sightline panel, Tools page
  (lunar extremes/standstills, heliacal rising/setting, epoch facts, field log with CSV), window-mode Record and
  Sun-sight compass calibration.
- Solar system view (wwwroot/js/system.js). Events + Android notifications (alerts). Settings. Icon.
- UiActions (`AstroTool.actions.run`) for QA/tutorials. 120 tests. APK on the phone (installed, not launched by me).

## How to run things
- Windows QA: `pwsh -NoProfile -File scripts/qa/start-app.ps1 -Build` then `scripts/qa/tour-sky.ps1`
  (screenshots in artifacts/qa/tour). Helpers in scripts/qa/cdp.ps1 (Connect-Cdp, Wait-AppReady, Invoke-AppAction).
- APK: `pwsh -NoProfile -File scripts/android/build-apk.ps1 [-Install] [-Device ip:port]` (SDK 10.0.100 + JDK 21,
  android36.1, debug keystore). Don't edit sources while it builds (a build collided with edits once).
- Phone: Wi-Fi adb, `adb mdns services` for the port; StudioKit tools/android-and-adb.md (message other sessions
  before launch/screencap). Not yet launched on the phone by me (it was in use).
- Refit long-term corrections: `python -I scripts/data/fetch_de441_samples.py <dir>` then
  `ASTROTOOL_DE441_DIR=<dir> ASTROTOOL_WRITE_COEFFS=1 dotnet test --filter WriteCoefficients`.

## In flight (2026-12-03 evening, PR SquidPony/astrotool#12 open)
Worker batch in agent worktrees (branches off 1a8c612), to be reviewed and merged `--no-ff` into feat/make-functional,
then full tests + QA + push (pushing this branch is approved):
- Fable: sky view visual pass (sky.js) | solar system view (system.js, SolarSystemView, SystemScene) | guided tours on
  UiActions (new Components/Tour, TourService).
- Opus: ΔT model choice SMH 2016 + Android boot receiver | Schaefer heliacal visibility option.
- Sonnet: verify docs/research/live-data-sources.md endpoints.
If the session died: `git worktree list` shows the worker branches; merge what's committed, re-spawn the rest.

## Next (in order)
1. On-device check by the owner (window mode, notifications, GPS) - can't be exercised on the desktop.
2. Boot receiver to restore alarms after a reboot; heliacal model with extinction (Schaefer) as an option.
3. ΔT model choice (Astronomy.SetDeltaTFunction exists; add Stephenson-Morrison-Hohenkerk 2016 + UI).
4. Live data (optional): docs/research/live-data-sources.md (written from memory: verify endpoints first).
5. Polish: solar-system label collisions, Moon orbit ring, tutorial layer on UiActions, star RVs for space motion.

## Owner decisions 2026-12-03
- GitHub Actions: both workflows manual-only and disabled on GitHub (`gh workflow enable` to undo).
- Pushing feat/make-functional to origin is OK (no PR, nothing on main). Remote uses SSH.
- CC BY-SA data OK (OpenNGC); keep such files under CC BY-SA with attribution.
- Android SDK platform 36 install needs licence acceptance: not done (owner's call); using installed 36.1.
