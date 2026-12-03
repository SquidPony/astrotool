# PROGRESS (remove when finished)

## Goal
Make AstroTool meet its original brief (Copilot PR #1 "Original prompt": phone-first MAUI Blazor Hybrid app with
desktop build; all planets and moons, stars and deep-sky objects; live sky view + planar solar-system view +
"hold the phone up" window mode; time travel/animation over a range; GPS-based alerts incl. solar/lunar noon,
rise/set; orbit + ecliptic projections with Sun and Moon paths on by default; tap any object for full stats;
scientific accuracy above all). Owner (2026-12-03): old code/UI by older agents may be discarded freely; run with it,
they steer. Android phone over Wi-Fi adb when there's an APK; app icon wanted; asset library usable.

## Done (branch feat/make-functional, off origin/main e4af894)
- e117550 AppLog (errors no longer swallowed) + scripts/qa (offscreen launch with WebView2 DevTools, CDP driver).
- 31ef9e5 SkyEngine on Astronomy Engine; JPL Horizons fixtures: all bodies within 1', Io-Jupiter offset within 3".
- d7340ee EventEngine (rise/set/culmination, twilight, phases, apsides, eclipses, seasons, planet configurations);
  rise/transit/set within 90 s of JPL.
- 2985945 AstronomyService rewired onto the new engines, old engine deleted. Sky view now correct (verified by
  screenshot 2026-12-03 06:55 UTC, NYC). 33 tests pass.

## QA harness
`pwsh -NoProfile -File scripts/qa/start-app.ps1 -Build` (hidden desktop, DevTools port 9333), then
`. scripts/qa/cdp.ps1; Connect-Cdp; Invoke-CdpEval '...'; Save-CdpShot x.png`. App log: %TEMP%\AstroTool.log.
Blazor caches JS interop lookups: wrapping window.AstroTool.* after load won't intercept calls.

## Next: UI rebuild (old UI is disposable)
1. Sky view: sky-chart orientation (E left with N up; current draws mirrored), cardinal labels (clipped now),
   pan/zoom, constellation lines, ecliptic + Sun/Moon daily paths on by default, twilight sky colour, tap -> full
   stats sheet, Galilean moons when zoomed, render loop in JS (requestAnimationFrame) with C# pushing data on change.
2. Solar system view: add Earth (+Moon), moons on zoom, labels that don't collide.
3. Time: date/time picker, animate over a start-end range at chosen speed, jump to event.
4. Events/alerts: show times in the observer's time zone (currently device zone), per-category alert toggles
   (SkyEvent.AlertKey) persisted, Android local notifications (vet any package per standing rules).
5. Settings: persist location (Preferences), GPS at startup, wire limiting magnitude; drop Counter/Weather pages.
6. Window mode: MAUI OrientationSensor (absolute heading) instead of integrated gyro; mouse-drag stand-in on desktop.
7. In-app action layer for QA + future tutorials: goal-based, idempotent actions (e.g. selectBody('Mars') navigates
   to the sky view itself first), exposed to JS for CDP tours. Owner idea 2026-12-03: tutorial must not hard-lock if
   the user wanders off.

## Data (research 2026-12-03, licences to verify before bundling)
- Stars: Yale BSC 5 (VizieR V/50, ~9,100 stars to V 6.5) + Hipparcos for parallax; read the V/50 ReadMe licence.
  HYG is CC BY-SA (avoid). Names: IAU WGSN list (CC BY). Lines/boundaries: d3-celestial (BSD-3).
- Deep sky: d3-celestial messier/dsos (BSD) preferred; OpenNGC is CC BY-SA (avoid unless owner OKs).
- Moons beyond Galilean: port IMCCE TASS 1.7 (Saturn), GUST86 (Uranus), ESAPHO/ESADEI (Mars), Triton; Stellarium
  ports are GPL (don't copy). JPL Horizons API can serve any of ~460 moons online (cache, light use).

## Then
Android: fix csproj Android SDK path (defaults to a macOS path), add location permissions to the manifest, build APK,
install over Wi-Fi adb following C:\code\StudioKit\working-with-eben\tools\android-and-adb.md (shared phone protocol).
App icon: draw it (SVG/ImageMagick/Blender); asset library has CC0 Kenney planet sprites and space UI icons, no
sun/moon/telescope glyphs.

## Owner decisions 2026-12-03
- GitHub Actions: both workflows made manual-only (workflow_dispatch) and disabled on GitHub (`gh workflow enable` to undo).
  Mac/iOS jobs were already removed in May. Mac builds: owner's MacBook Air when back, or a manual-only macOS job.
- Pushing feat/make-functional to origin as a backup is OK (no PR, nothing on main).
- Data licence: CC BY-SA catalogues are OK (owner, 2026-12-03): use OpenNGC for deep sky; keep such data files under
  CC BY-SA with attribution (an in-app credits screen).
- Main user: owner's mother, PhD in archaeoastronomy. Priorities: deep-time accuracy, rise/set azimuths, horizon
  declinations, lunar standstills, heliacal risings, calendars. Live data sources are an optional extra.
  Research reports: docs/research/live-data-sources.md, docs/research/archaeoastronomy-needs.md (background agents).
