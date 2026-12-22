# PROGRESS (remove when finished)

## Goal
Make AstroTool meet its original brief (Copilot PR #1 "Original prompt": phone-first MAUI Blazor Hybrid app with
desktop build; all planets and moons, stars and deep-sky objects; live sky view + planar solar-system view +
"hold the phone up" window mode; time travel/animation over a range; GPS-based alerts incl. solar/lunar noon,
rise/set; orbit + ecliptic projections with Sun and Moon paths on by default; tap any object for full stats;
scientific accuracy above all). Owner (2026-12-03): old code/UI may be discarded freely; run with it, they steer.
Main user: owner's mother, PhD in archaeoastronomy -> expert depth, deep time, horizon/azimuth work.

## >>> HANDOFF (2026-12-21, paused by the owner to restart in a fresh session) -- read this first
State: branch feat/make-functional at the commit that adds this section (after 97acabe, W42 merged). Working tree
clean. 1720 Core tests pass; Windows + Android build. Version 1.30.0 (APK built at artifacts/android, NOT on the phone:
phone was off Wi-Fi). Phone has 1.29.0. Not pushed (272+ commits ahead of origin); no release since v1.20.1.
Owner asked for a MEASURED pace (1-2 workers at a time) on 2026-12-18; keep to it.

Resumed 2026-12-21 in a fresh session. Running: W43 measurements (its worktree; merge or drop is decided after them,
then a careful review of the migration) and W44 Chinese calendar (branch w44-chinese, .claude/worktrees/w44-chinese).
Phone unreachable again at the restart (no ping).

Unfinished: W43 field-log scale (branch w43-logscale, worktree .claude/worktrees/w43-logscale, commits a91065a + WIP
132f9f8). It moved the field log from Preferences to its own file (FileValueStore + one-time migration + backup
routing) BEFORE writing the measurements the brief asked for (docs/research/fieldlog-scale-2026-12-21.md missing).
Unreviewed. Next: write/measure first, review the migration carefully (her real data), then build + test, then merge,
or drop the branch if the numbers don't justify moving storage.

Next queue: .planning/next-queue.md, section "2026-12-18 evening refill": left are 8 Chinese calendar, 9 Easter /
Passover computus, 10 W43 (above), 11 IGRF-14 (blocked: owner OK to download from NOAA), 12 cloud forecast (default off).
Refill with a read-only scout when it runs low. Older open owner questions are logged with defaults in DECISIONS.md.

How this round worked (reuse):
- Worker per item in a hand-made worktree: git worktree add -q -b <branch> .claude/worktrees/<name> HEAD; brief the
  agent to work only there, commit, build Windows (+ Android if Android files), run AstroTool.Core.Tests, log
  DECISIONS.md / TESTS-DEFERRED.md, never launch the app (Windows app writes the owner's real data).
- Merge: git merge --no-ff <branch>; DECISIONS/TESTS-DEFERRED add/add conflicts -> python scripts/dev/union-merge.py
  DECISIONS.md TESTS-DEFERRED.md && git add them; then build + test, commit.
- Windows build: dotnet build AstroTool/AstroTool.csproj -f net10.0-windows10.0.19041.0
- Android build: dotnet exec "C:/Program Files/dotnet/sdk/10.0.100/dotnet.dll" build AstroTool/AstroTool.csproj
  -f net10.0-android36.1 -p:EnableAndroidTarget=true "-p:JavaSdkDirectory=C:/Program Files/Android/Android Studio/jbr"
- Version + APK: powershell -File scripts/version.ps1 bump-minor; powershell -File scripts/android/build-apk.ps1
- Phone: StudioKit phone-connect.ps1; if it fails but 192.168.0.132 pings, scan TCP 30000-49999 for the open
  wireless-debugging port, adb connect, install at once (port changes when the phone sleeps). Wrap installs with
  StudioKit phone-log.ps1 start/done. adb = %LOCALAPPDATA%/Android/Sdk/platform-tools/adb.exe.
- Release (standing permission once tested): waits on the owner's phone checks in TESTS-DEFERRED.md Tier 3; the camera
  return test (photo survives Home + icon/widget) matters most.

Merged this round (2026-12-18..21): W26-W42 -- backup rules, deposit bundle, share view + review3 fixes, comfort
settings, meteor showers, where-visible by eye, on-target cue, qibla presets, sweep-traced skyline, rise azimuth year,
orientation statistics, passage illumination, Venus cycle, persistence audit, landmark dates, performance budget.
Reviews: docs/research/review-2026-12-18.md, review2-..., review3-... (all fixed). Audits: persistence-audit-2026-12-21,
perf-budget-2026-12-21.

## Done (branch feat/make-functional, pushed to origin; no PR)
- Engines: SkyEngine/EventEngine on a vendored, DE441-corrected Astronomy Engine (Vendor/AstronomyEngine/README.md):
  present-day JPL checks pass (bodies < 1', rise/set < 90 s); since 2026-12-09 corrected from 9501 BCE to 3000 CE
  (5000-3000 BCE worst cases: Sun 0.12', Moon 0.63', Jupiter and Saturn 1.4') on Vondrák 2011 precession.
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
- UiActions (`AstroTool.actions.run`) for QA/tutorials. 160+ tests. APK on the phone: build of 31af7a9 (both batches)
  installed 2026-12-04 07:59, not launched by me. Paused here at the owner's request; next is their on-phone check.

## Live sky (2026-12-07, owner request: "AR viewfinder", flat table chart, camera + horizon match)
- Sky page: 📱 turns on the live sky; a labelled bar above the time bar picks Auto / Hold up / Flat / Camera.
  Settings has a "Live sky: point the phone" card (mode, Open live sky = /sky?live=1, corrections, reset).
- Flat = all-sky chart mirrored to be seen from above, top of screen = where the phone's top edge points
  (SensorService.TopAzimuth). Auto switches by tilt (back camera below -65°, back above -50°).
- Camera (Android): back camera in a <video> behind a transparent canvas; gnomonic projection at the lens
  scale (Camera2 focal length + sensor size, CameraSupport.cs); pinch fine-tunes the scale (camera.scale).
  Skyline outline = the saved horizon profile (or level line). Match horizon: freeze outline, user moves the phone
  to line up, then heading/tilt/roll corrections are saved (heading only when a real skyline exists).
- Built for Android and Windows; build of 587e7c7 installed on the phone 2026-12-07 11:12 (not launched by me);
  waiting on the owner's on-phone try (sensors and camera can't be tested on the PC).
- Flat has two poses: on a table (screen up, mirrored, seen from above) and held overhead (screen down, ordinary
  chart seen from below). Auto: window for most of the sky; chart when flat on a table or within ~18° of the zenith.
- Owner question 8: the table chart is the mirror of a chart held overhead (east on the right when the top
  points north), so each object lies in its real direction. Keep it?

## Bottom tabs under Android's navigation bar (fixed 2026-12-07)
- Android 15+ / MAUI 10 pages are edge to edge by default; MainPage now sets SafeAreaEdges = Container (bars and
  notch padded, keyboard left to the web view). Owner confirmed it works.

## Time systems card (2026-12-08, owner request)
Tools page, top card "Time here, several ways" (also linked from the sky's Time panel): zone clock, UT; sundial
(apparent solar) time with noon = Sun on the meridian, mean time, equation of time, solar noon and when the Sun is
highest, sunrise/sunset; local and Greenwich sidereal (apparent, mean); TT, JD, MJD; seasonal hours with Roman hora and
vigilia, Babylonian and Italian hours, Indian ghatika/pala, Mesopotamian US/beru, Chinese shichen and ke, French decimal.
Engine: AstroTool.Core/Sky/TimeSystems.cs, tests against Meeus 12.a and 28.b. Not yet seen on screen (quiet mode).

## Terrain horizon with the site's own height (fixed 2026-12-08)
Owner: works with the DEM ground, not with "use site height". Cause: a site height even 10 m below the DEM put the eye
under the modelled ground, so the nearest ground became the skyline (10-40 degrees all round). Fix: nearby DEM is
shifted by (site height - DEM ground), fully to 1 km, fading out by 3 km (`GroundBlendM`); a warning shows when the gap
is over 15 m. Also: Android GPS heights are ellipsoidal; Android 14+ now converts them to sea level (AltitudeConverter).
Installed on the phone for the owner to retry.

## Telescope targets
Both parts merged into feat/make-functional (bc6e3ca photo, b482202 list) and on the phone as 1.8.0 (normal build,
no -Measure; installed 2026-12-09, launches). Not seen working in the app yet: checks in TESTS-DEFERRED.md. Not a
release until those are done. Star name fixes found on the way: eta Aql, theta1 Ori C, epsilon Boo (stars.csv +
build_sky_data.py corrections).
### Survey photo on tap (subagent, 2026-12-09)
- Licence checked first (DECISIONS.md 2026-12-09): DSS2 colour via CDS hips2fits, CC BY-NC-SA 4.0, credit under the image.
- Done: `AstroTool.Core/Sky/SurveyImages.cs` (hips2fits URL, JPEG/size checks, hashed cache names, 50 MB LRU
  eviction that only deletes its own `survey-<hex>.jpg/.tmp` files), `Services/SurveyService.cs` (DI singleton),
  ObjectSheet "Survey photo" button for stars/deep sky (800 px, fov = 1.6 × major axis, 10′-3°; stars 12′).
  52 unit tests pass (`SurveyImageTests`, fake HTTP handler). Windows build OK. In-app checks: TESTS-DEFERRED.md.

## Speed work: measuring on the owner's phone (started 2026-12-09, owner request)
**The owner's phone has a MEASURING build (1.7.2, `build-apk.ps1 -Measure`).** Release builds must be made WITHOUT
-Measure. Settings › Record performance writes, every 10 s while the sky view is open, to logcat tag AstroToolPerf:
draw time p50/p95/max, frame rate while moving, slow/janky frames, time per draw phase (sky, lines, deep, stars,
bodies, ground, labels), stars drawn, fov, match/live/camera; .NET frame build/send times, GC and heap; and once:
device line and start-up marks (mauiBuilt, skyPageRendered, skyInit, catalogBuild/Send, firstFrame, first full sky).
Read with `adb -s <ip:port> shell cat /sdcard/Android/data/com.squidpony.astrotool/files/perf.log` (1.7.2+; the phone's logcat keeps only 64 KB, minutes: the owner's first session on 1.7.1 was lost that way). A locked phone pauses the web view: nothing is written.
First reading: cold start `am start -W` WaitTime 3.0 s on the S24 Ultra (phone locked, no sky numbers yet).
First run (2026-12-09 01:07-01:10, S24 Ultra, 411x755 CSS px at dpr 3.5, match on):
- Drawing is cheap: p50 2.4-8 ms, p95 <= 9.6, max 13.3 with ~2,750 stars (stars 1.4-3 ms, lines 1-2, sky 0.3-0.7).
  Panning 58 fps. Headroom ~5x at 60 fps.
- Live sky 21-23 fps although a draw takes 8 ms: capped by Home.OnAttitude (Task.Delay(30) + interop per reading),
  and every reading also calls back OnSkyView, which re-renders Home. Fix: smooth in JS, fewer round trips.
- Frame push from .NET: build p50 6-10 ms (p95 to 30), SEND p50 30-40 ms (max 260) per update, 1/s (10/s fast time).
  Biggest measured cost: probably resending unchanged skyline profile, paths, archaeo lines. Fix: send only changes.
- Start-up unreliable (process started while the phone dozed): catalogBuild 2.7 s, catalogSend 1.4 s, firstFrame
  0.9 s; am start WaitTime 3.0-3.2 s. Clean cold starts, screen on (3 runs, 01:13): activity shown 0.36-0.37 s;
  mauiBuilt 0.10 s, sky page 0.57 s, catalogBuild 0.18 s, catalogSend 0.24 s, firstFrame 0.07 s, sky drawn ~1.1 s
  after process start. Catalogue = 0.42 s of 1.1 s: the main start-up target (x4-5 on a slow phone ~ 2 s).
  Still view, wide field: draw p50 8-11 ms (lines 2-3, stars 3-4) when idle-ish (clock steps lower). Returning to the app with a warm
  process: first full sky 0.44 s after the page loads. Fixes 2026-12-09 (1.7.3, compiled, NOT yet on the phone: it dropped off Wi-Fi adb):
- Sky updates leave out unchanged parts (`SceneFrame.Same`; Home keeps the last full frame `_sent`), every 5 s at
  real time. Live sky: no 30 ms wait; sky.js eases the view to each reading every display frame (`S.att`, 60 ms).
- Catalogue (Fable subagent, merged d092505): naked-eye stars (V < 6.6) as bytes before the first frame; deep-sky
  list and fainter stars on a background thread after the first paint (`SendCatalogRest`, `afterNextPaint`).
  Windows estimate: critical path ~80 ms -> ~8 ms. Watch `catalogBuild/Send` and `catalogRest*` in perf.log.
1.7.3 on the phone (01:47). Cold starts, screen on, 3 runs: first frame at 0.78-0.88 s after process start (was
1.08-1.10): catalogBuild 37 ms (was 180), catalogSend 29-135 ms (was 240); rest (31,230) built in ~100 ms off the UI
thread and sent in ~30 ms, complete at ~1.03-1.12 s.
Owner session 2026-12-09 18:10 (~35 s, live sky, Match my sky, wide view, landscape then portrait): live sky
110-120 fps (was ~22), draw p50 2.5 ms / p95 3.4 / max 10, almost no janky frames; frameBuild ~1 ms once cached;
frameSend 3-11 ms after the first (60 ms at start; was 30-40 p50). Start-up that run was slower (firstFrame at
1.26 s; mauiBuilt 185 ms, page 984 ms): one run, after a reboot / other installs, not yet a pattern.
Not yet seen: manual pan/zoom without live sky (expect same draw times). Next build to the phone can drop -Measure.
Next: telescope targets A (showpieces list) and B (photo on tap), both opt-in.

## Match my sky, fainter stars, fade sliders (1.7.0, 2026-12-08, owner request)
Layers › "Match my sky · fade names and lines" opens a low strip above the time bar (the sky stays in view):
- "Show only what my sky shows" + slider "faintest star overhead" (1.0 to 8.0, with Bortle wording). Stars, planets and
  deep-sky markers below that limit are not drawn; the sky stays black (owner: no grey wash). Extinction by altitude
  (Schaefer, sent with each frame as `extinction`) dims stars low down. No zoom-dependent thinning in this mode.
- Slider "binoculars or telescope" (+0 to 4 mag): what that adds is drawn as small blue rings.
- Sliders "names and lines" and "skyline" opacity (`inkAlpha`, `terrainAlpha`), always available.
- Catalogue extended to V 8.0 (see DECISIONS.md). Settings › "Faintest stars on the chart" now goes to 8.0 and only
  applies when match is off.
Not tested (owner: no tests until Fri 2026-12-11 except safety ones): see TESTS-DEFERRED.md. Compile check passed.
Release 1.7.0 is NOT published: the standing release permission needs tests first. Publish after the list is done.
Possible later: Tycho-2 to V 10 for real binocular depth; sky glow rising toward the horizon; a Milky Way layer.

## Android release 1.6.0 (published 2026-12-08)
GitHub release v1.6.0 (tag on 651209f, feat/make-functional), asset `AstroTool.apk`, release notes = install steps
for the owner's mother. Link to send: https://github.com/SquidPony/astrotool/releases/latest/download/AstroTool.apk
(verified: same SHA-256 as the build). Version comes from version.txt; signing key is
~/.android/astrotool-signing.keystore (same cert as the phone's copy; owner should back it up off this PC).
Owner: standing OK to publish a release for any new version that passed the tests and safety checks. Keep the asset
name AstroTool.apk and mark it latest. 1.6.0 is installed on the owner's phone.

## Owner decisions 2026-12-07
- Daylight and twilight, constellation lines and constellation names: off by default (applied once to saved
  options via sky.defaults.v2). Layers (☰) turns any of them back on.
- Standing permission to install the APK whenever wireless adb reaches the phone; port changes, use mdns each time.

## How to run things
- Windows QA: `pwsh -NoProfile -File scripts/qa/start-app.ps1 -Build` then `scripts/qa/tour-sky.ps1`
  (screenshots in artifacts/qa/tour). Helpers in scripts/qa/cdp.ps1 (Connect-Cdp, Wait-AppReady, Invoke-AppAction).
- APK: `pwsh -NoProfile -File scripts/android/build-apk.ps1 [-Install] [-Device ip:port]` (SDK 10.0.100 + JDK 21,
  android36.1, debug keystore). Don't edit sources while it builds (a build collided with edits once).
- Phone: Wi-Fi adb, `adb mdns services` for the port; StudioKit tools/android-and-adb.md (message other sessions
  before launch/screencap). Not yet launched on the phone by me (it was in use).
- Refit long-term corrections: `python -I scripts/data/fetch_de441_samples.py <dir>` (about 160 Horizons requests,
  20 min) then `ASTROTOOL_DE441_DIR=<dir> ASTROTOOL_WRITE_COEFFS=1 dotnet test AstroTool.Core.Tests --filter
  WriteCoefficients`; `--filter ReportCheckSet` with `--logger "console;verbosity=detailed"` prints the accuracy by era.

## Evening batch 2026-12-03 (merged into feat/make-functional; PR SquidPony/astrotool#12)
- Fable: sky look (gradient, B-V star colours, skyline silhouette + azimuth scale, label priorities; projection maths
  unchanged, checked) | solar system (labels with leaders, Moon/Galilean orbits, scale bar, ♈ J2000 + of-date axes,
  apsides/nodes, zoom at pointer) | guided tours (/tours, 4 case-study tours, entry card in Settings).
- Opus: ΔT model choice, SMH 2016/2020 default (Espenak-Meeus selectable), boot receiver | Schaefer physical heliacal
  option (arcus visionis stays default; validation in docs/research/heliacal-visibility.md).
- Sonnet: docs/research/live-data-sources.md verified against real endpoints.
- Pluto deep-time crawl cached (was ~1.5 s per call before year 0). QA: one WebView2 profile per checkout.
- QA scripts: look-sky.ps1, tour-system.ps1, tour-guides.ps1 [-Phone].

## Second batch (2026-12-03/04, all merged)
- MERGED: Fable layout/label polish (scripts/qa/look-pages.ps1); Opus ecliptic + equator of date (Vondrak 2011,
  Precession.cs; the equator was J2000, ~24° off at 2500 BCE) and frame benchmark (deep time = present after Pluto fix);
  Pluto crawl now runs in the background (SkyEngine.DeferSlowPluto). 205 tests.
- MERGED: Opus horizon profile from DEM tiles (Settings > Compute from terrain; docs/research/terrain-horizon.md:
  HeyWhatsThat RMS 0.011°, Newgrange vs Ray 1989 within 0.03°). 228 tests.
- Worker worktrees are kept under .claude/worktrees (their artifacts/qa hold before/after shots);
  remove with `git worktree remove --force --force <path>` when no longer wanted.

## Telescope targets (showpieces, 2026-12-09)
- Opt-in: Settings › Display › "Telescope targets list" (SkyOptions.Targets, off by default) adds a "Telescope targets ›"
  chip to the sky view's Search; it opens Panel.Targets in Home.razor: tonight's dark window, filters by equipment
  (exact) and kind, rows best first (name, kind, altitude now, highest altitude and its time); objects that stay below
  10° in the dark sit behind "Show the N that stay below 10°". Tapping a row = Select(id, center: true).
- Data: AstroTool.Core/Data/showpieces.csv, 221 rows: 110 Messier + 65 other deep sky (south included, LMC/SMC) +
  28 double + 18 variable stars, each with equipment and an observing note (WDS / GCVS figures). 8 OpenNGC rows with no
  magnitude (NGC 281, 1851, 2359, 2362, 2808, 3201, 6541, 6723) added to deepsky.csv. Not in stars.csv, so dropped:
  ξ UMa, R Leo, R Lep, η Car (the Carina Nebula entry covers it).
- Core: Sky/Showpieces.cs (load, FindDarkWindow, Tonight; 10-min sampling off the UI thread), StarProjector.Altitude,
  "Observing" section in ObjectDescriber for stars and deep sky (ObjectSheet.razor untouched).
- Built (Windows app, Core tests project); nothing run (owner's rule): tests listed in TESTS-DEFERRED.md.
- Found, not fixed (catalogue names from d3-celestial): stars.csv calls η Aql (HIP 97804) "Tarazed" (that is γ Aql)
  and θ1 Ori C (HIP 26221) "Becklin's Star"; ε Boo's Hipparcos spectral type reads "A0".

## Owner questions (defaults applied, all reversible)
1. ΔT default: SMH 2016/2020 (matches JPL at 2000 BCE to 103 s; Espenak-Meeus 578 s off). Keep?
2. Heliacal: arcus visionis default; Schaefer runs 1.5-3° high for Venus/Mercury. Default observer 36 y, Snellen 1.0:
   set your mother's values?
3. Sun/Moon drawn at true angular size (small at wide fields). Ground near-black by day. OK?
4. Solar system: one-finger drag turns/tilts (not pans); Galilean moons hidden until true scale shows them.
5. Tours entry: Settings card only (a nav tab or first-run prompt would be more discoverable).
6. Terrain: Fine far detail by default (~25 MB per 50 km site), refraction k=0.13, eye height 1.6 m.
7. Keep Bootstrap (overridden) rather than removing it; RA/Dec-of-date grid not added yet.
9. Star radial velocities come from the Pulkovo compilation (CDS VizieR III/252), whose ReadMe states no licence
   (as with I/311 and V/50, already used): bundled with a citation in Settings. OK? (DECISIONS.md 2026-12-10.)
   Round 5: the same position covers Gaia DR3 (I/355), Brandt 2021 (J/ApJS/254/42) and FK5 (I/149A), used for the
   proper motions of 135 binary stars.
   Opus round 8: also the GCVS 5.1 (B/gcvs; variable-star column, Mira maxima; CDS rights page 404) and the Sixth
   Orbit Catalog (USNO/GSU, orbits of Castor and Porrima; only derived proper motions in the repo). Both credited.
10. ΔT before 755 CE has a measured term added (0.42 s x centuries before 755, squared; +97 s at 763 BCE) so that it
    goes with the app's DE441 Moon; without it the eclipse tool's ΔT limits sit 40-100 s above Stephenson's.
    Keep it? (DECISIONS.md 2026-12-10 "ΔT lunar-ephemeris term refitted on 41 records"; round 5 had 0.53 from six epochs.)
12. (Opus round 8) Mira variables are drawn at their GCVS maximum, the brightest recorded (Mira 2.0, R Leo 4.4),
    not a typical maximum (about 1 mag fainter) or Hipparcos's mean (2-5 mag fainter). The sheet says so. Keep it,
    or use the Bright Star Catalogue's value? (DECISIONS.md "Mira variables drawn at their maximum".)
13. (Opus round 9) Chinese eclipse records: Song-dynasty sources count zǐ from 0:00 (Sôma et al. 2004), so the card
    ticks "Song count" by itself for eclipses of 960–1279. Keep the automatic tick, or leave it to the user?
14. (Opus round 9) Crescent rule "F": the app uses Fotheringham's own rough formula on ARCV at the best time; his
    tabulated curve on the Moon's altitude at sunset is up to ~1–2° stricter. Keep (display only), or switch to the table?
15. (Opus round 9) Planet stations are in ecliptic longitude (the Babylonian sense); almanacs give them in right
    ascension (Venus 2025: 2 days apart). Offer an RA option for comparison with almanacs? Default: no, note only.

7. Keep Bootstrap (overridden) rather than removing it; RA/Dec-of-date grid: added 2026-12-10 (observing aids).

## Next (in order)
1. On-device check by the owner (window mode, notifications, GPS, tours at phone size) - not testable on desktop.
2. RA/Dec-of-date grid option. (Engine precession -> Vondrák: done 2026-12-09, see the section at the end.)
3. Sesame/hips2fits (verified, CORS-open) for object details and survey cut-outs; retest SIMBAD/VizieR from the phone.
4. SkyScene.Bodies cost at ancient epochs (re-measure after the Pluto cache); sky labels avoid the header line and the
   right-hand button column; alignment-line labels on narrow screens.
5. Polish: (star RVs for space motion: done 2026-12-10); Settings horizon textarea placeholder shows a literal "&#10;".
## Owner decisions 2026-12-03
- GitHub Actions: both workflows manual-only and disabled on GitHub (`gh workflow enable` to undo).
- Pushing feat/make-functional to origin is OK (no PR, nothing on main). Remote uses SSH.
- CC BY-SA data OK (OpenNGC); keep such files under CC BY-SA with attribution.
- Android SDK platform 36 install needs licence acceptance: not done (owner's call); using installed 36.1.

## Fable round 2 (2026-12-09 evening, after the owner's manual reset)
Three Fable agents in worktrees, in parallel: (1) Vondrák 2011 precession in the engine + Moon refit, (2) Milky Way
layer (licence gate first), (3) expert audit of the archaeo tools -> docs/ARCHAEO-AUDIT.md. If a session resumes with
these unmerged: check `git worktree list` for their branches and merge what finished.

## Milky Way layer (subagent, 2026-12-09; merged a1aa9d8, pushed)
Done: data + licence (DECISIONS "Milky Way layer"), `scripts/data/build_milkyway.py`, `wwwroot/data/milkyway.bin`,
painter in `sky.js` (`drawMilkyWay`, perf phase "milkyway"), `SkyOptions.MilkyWay` + Layers toggle, credit in
Settings. Both compile checks pass. Not seen in the app (owner's rule): checks are in TESTS-DEFERRED "Milky Way layer".
Next: run the deferred checks after the reset.

## Archaeo audit (Fable subagent, 2026-12-09; merged)
Done. Findings, numbers and proposals: `docs/ARCHAEO-AUDIT.md`. Decisions: DECISIONS.md 2026-12-09. Tests owed:
TESTS-DEFERRED.md "Archaeo audit fixes". Compile checks pass (Windows app, Core.Tests); no tests run, app not launched.
- Fixed: Tools Epoch "rises az" (was geometric: up to 1.4° off at 58° N); arcus visionis taken with the star on the
  horizon (was 1° up); refraction consistent below 0° altitude; Sightline shows Sun/Moon declinations by limb, lunar
  targets at their geocentric value, pressure/temperature, extinction-angle flag for stars; lunar extremes use each
  night's parallax; cross-quarter and "megalithic equinox" by time on the Tools page; conventions written into the
  labels; CSV gains Moon-centre declination, pressure and temperature columns (appended, old rows still load).
- Proposed only (owner/main session to decide): default arcus visionis for fainter stars, ±Δ standstill band lines,
  limb choice for the sky-view labels, site-height pressure in the engine, refraction below −1° in the vendored engine,
  a tooltip for the sky view's centre δ readout (Home.razor was another agent's file).

## Vondrák precession in the engine + corrections to 9501 BCE (Fable agent, 2026-12-09, merged)
Numbers and method:
AstroTool.Core/Vendor/AstronomyEngine/README.md; reasons: DECISIONS.md 2026-12-09; open checks: TESTS-DEFERRED.md.
- Engine precession, mean obliquity and sidereal time now come from Sky/Precession.cs (Vondrák 2011). Equal to IAU
  2006 to < 0.001" for 1900-2100; star places of date move 0.5' at 3000 BCE, 3.6' at 5000 BCE.
- Found on the way: outside the old fitted span (3000 BCE - 3000 CE) the planet corrections ran away. Around 5000 BCE
  the app showed Jupiter up to 126°, Saturn 173°, Uranus 124°, Neptune 71° from DE441, Moon 2.8°, Venus 1°; the
  breakdown began within decades of 3000 BCE. Fixed: corrections refitted in five 2,500-year segments from 9501 BCE
  with more lunar and planetary terms, Moon fitted to its geometric position, Earth-Sun distance corrected.
- Existing tests: all pass except the known stale catalogue count. PlutoDeepTimeTests reference values regenerated
  (Pluto's integration follows the corrected giant planets). No tolerances changed.
- Not solved: Pluto (0.7° off at 1000 BCE, 1.4° at 3000 BCE; never corrected). Before 9501 BCE Jupiter and Saturn are
  degrees off and the Moon about 1°: the app could say so when the date is outside 9501 BCE - 3000 CE.
- Done after merge: refraction below −1° true altitude in the vendored engine (Refraction.Normal) and sky.js now follows the
  inverse of Bennett like Archaeo (joined at −1°; was held at Sæmundsson's −1° value, 13′ low at −2°). Next: a warning
  for dates outside 9501 BCE – 3000 CE. 1.9.0 = all of Fable round 2, on the phone.

## Fable round 3 (2026-12-10, owner: "Yes, start the next Fable round")
Three Fable agents in worktrees, in parallel: (1) Pluto corrected against DE441 to 9501 BCE, (2) a warning when the
date is outside 9501 BCE - 3000 CE (plus ΔT uncertainty), (3) Tycho-2 stars to about V 10. If a session resumes
with these unmerged: `git worktree list`, merge what finished (--no-ff, keep both sides of PROGRESS/DECISIONS/
TESTS-DEFERRED conflicts), rerun the compile checks.
Merged 2026-12-10: date-range notice (058d59a), Pluto Chebyshev fit (0b66a5f; date notice's Pluto caveat set to null),
Tycho-2 (e4df33d). 1.10.0 built and on the phone (cold start ok). Follow-up agent running: restore ~31 naked-eye stars
missing from stars.csv (ξ UMa, ξ Sco, γ¹ Vel...), Hipparcos licence credit, deep-sky marking cap at limit 10.
Open: Huber 2006 ΔT-σ constants were written from memory (DECISIONS 2026-12-10) - check against the paper.
Bright-star follow-up merged (38 stars added, all old hip ids kept; deep-sky marks capped at limit+4, max 12);
1.10.1 on the phone (cold start ok), pushed. Still missing vs BSC: 7 Miras + T CrB (Hipparcos lists them faint).
Next: deferred tests after the Fri 2026-12-11 reset, then a release of 1.10.x.

## Date-range warning (Fable round 3)
Done 2026-12-10 in worktree branch `worktree-agent-affed6b4ee30f5e33` (not merged, not run; both compile checks pass).
- Core: `Sky/DateReliability.cs` (span 9501 BCE – 3000 CE, Ok / Caution / Outside, message, detail, ΔT σ as sky
  rotation and Moon motion); `DeltaT.CautiousSigmaSeconds` = larger of the model's σ and Huber's 2006 extrapolation
  error (2.3 h at 3000 BCE, 7 h at 5000 BCE). Caution when σ > 15 min (from about 1300 BCE back, 2600 CE on).
- UI: a few words after the rate in the time bar (sky + solar system); `Components/Sky/DateNotice.razor` in the Time
  panel, on Tools and on Events. Home.razor, sky.js and the engine are untouched.
- Pluto's sentence is one string: set `DateReliability.PlutoCaveat` to null once Pluto is corrected.
- Open: Huber's constants were checked only against the abstract's figure (DECISIONS.md 2026-12-10). The Sightline
  panel has no notice of its own. Tests and on-screen checks: TESTS-DEFERRED.md, same heading.

## Pluto deep-time correction (Fable round 3, 2026-12-10, branch worktree-agent-a55e7aee203210f46)
- Done: Pluto inside 9551 BCE – 4050 CE comes from a Chebyshev series fitted to DE441 (barycentric, 16 terms per
  century and coordinate; `Vendor/AstronomyEngine/PlutoFit.cs` + generated `PlutoFit.Coefficients.cs`, 48 KB;
  `scripts/data/build_pluto_fit.py` fetches and fits). Beyond that span the integrator starts from the series' ends.
- Numbers (heliocentric, against DE441 at 2,000 unseen instants): 0.001′ RMS, 0.004′ worst in every era
  (was 46′ RMS / 89′ worst for 5001–3001 BCE, 2.5′ / 4.9′ for 1–1000 CE). Beyond: 9990–9551 BCE 1.8′ worst,
  4050–5000 CE 2.2′ worst. Speed per call: HelioVector 14–15 → 10–11 µs, GeoVector 42–48 → 32–36 µs, first call at
  9400 BCE 470 → 3 ms. Both compile checks pass.
- PlutoDeepTimeTests: reference values are now DE441 (intentional change), ready-check and edge tests moved to the
  new span. Nothing run. Checks to make are in TESTS-DEFERRED.md, same section name.
- Left: run the deferred checks after 2026-12-11; merge (--no-ff). Details: DECISIONS.md 2026-12-10, vendored README.

## Tycho-2 faint stars (Fable round 3)
Branch `worktree-agent-a05950b606c5bd3a2` (worktree `.claude/worktrees/agent-a05950b606c5bd3a2`), on top of bdb9853.
Done 2026-12-10; compiled (both checks), not run in the app, not on the phone. Details and reasons: DECISIONS.md.
- Licence gate passed: Tycho-2 (Høg et al. 2000, CDS I/259) is CC BY-NC 3.0 IGO, credit ESA. The app must stay free
  and without ads while it ships the file. Raw tables (58 MB) are not in the repo.
- `scripts/data/build_tycho.py` -> `AstroTool/wwwroot/data/tycho2.bin`: 314,330 stars of V 4.9 to 10.0 that are not
  in stars.csv, 3.30 MB (2.87 MB deflated), tiles = the 9,537 GSC regions, 10 bytes a star, proper motions kept.
- `sky.js`: fetched the first time the limit passes V 6.6 (never at default settings or start-up); tiles in view
  only; wide fields keep the brightest ~6,000; atlas zoom limit now reaches 10 (at a 12° field); both star loops
  skip stars outside the view cone (limit 8 at a 20° field: 13.5 -> 1.8 ms of script time on the desktop).
- Tap gives `tyc:R-N-C`; the view hands the record to .NET (`FaintStars`), sheet + survey photo + search by TYC name.
- Settings: "Faintest stars on the chart" to 10 (default 6.5 unchanged), Tycho-2 credit paragraph.
- Tests: none written or run (owner's rule to 2026-12-11); list in TESTS-DEFERRED.md under the same heading.
- For the owner: (1) stars.csv itself lacks about 31 naked-eye stars (ξ UMa, ξ Sco, γ¹ Vel, Acrux's companion...):
  Hipparcos has no single-star entry for them; 26 now appear from the Tycho file once a view goes past V 6.6, 5 are
  still missing; fixing the main list needs an id scheme for stars with no HIP number. (2) The Hipparcos credit in
  Settings does not name its licence (same CC BY-NC 3.0 IGO). (3) Atlas mode shows deep-sky objects to limit + 4,
  so a zoomed view at limit 10 marks objects to magnitude 14: cap it if it looks crowded.
- Next: merge, then the deferred checks, first of all a look on the phone (perf.log: `faint`, `faintMax`).

## Missing bright stars restored (Fable subagent, 2026-12-10, branch worktree-agent-a1250f6953c322a20)
- Done, compiled (Windows app + tests project), not run. DECISIONS.md "Missing bright stars restored" has the cause,
  the rules, the list of all 38 stars and the Bright Star Catalogue comparison.
- Cause: stars.csv = Hipparcos magnitudes joined to I/311 astrometry; entries with no astrometric solution, stars
  Hipparcos never observed and wide companions under one HIP number fell through. Fixed in
  `scripts/data/star_fallbacks.py` (Tycho-2 astrometry; V/type from I/239 or the Bright Star Catalogue), called by
  `build_sky_data.py`, `extend_stars.py` and `build_tycho.py`.
- stars.csv 41,057 -> 41,095 rows (9,827 -> 9,859 brighter than 6.6): ξ UMa, ξ Sco, γ¹ Vel, Mizar B, η Car, the
  star beside Acrux, p Eri B ... Stars with no HIP number have ids from 1e9 up (packed TYC name): `CatalogStar.HasHip`.
- tycho2.bin rebuilt: 314,300 stars; nothing brighter than V 6.6 left in it, nothing in both files.
- Settings: Hipparcos credit names its licence (CC BY-NC 3.0 IGO). Atlas: deep-sky marks to star limit + 4, at most 12.
- Still open: seven Miras and T CrB that the Bright Star Catalogue lists at maximum (R Leo, R Cas ...) are not in
  the main list (Hipparcos V 9 to 10.6); ten of the new stars show as "TYC …" for want of an HD number;
  η Car is listed at 6.21 (it is about 4.5 now).
- Tests: none written or run; list in TESTS-DEFERRED.md under the same heading.

## Fable round 4 (2026-12-10, owner: "please keep working")
Owner's 1.10.1 session (perf log 07:48): 114-118 fps live and normal, wide field only (faint stars never loaded).
The 3 h of 2-fps redraws in the log were the app left open on the charger (stay-awake-while-plugged-in on).
Three Fable agents in worktrees: (A) radial velocities + rigorous space motion for deep-time star places,
(B) sky.js observing aids: binocular/eyepiece circles, moonlight sky brightness, RA/Dec-of-date grid, idle redraw
throttle, (C) historical eclipse tool with ΔT constraints (Tools page). Resume: `git worktree list`, merge finished ones.
All three merged 2026-12-10 (493bbd6 RVs, b142acf observing aids, 18478ae eclipses); 1.11.0 built (576c510), both
compile checks pass. NOT yet on the phone: adb couldn't reach it at 08:55 (no device, no mdns) - install when it's back.
Agent notes to follow up: 61 Cyg (9′) and maybe Sirius/Procyon (~1′) still use orbital-motion-polluted Hipparcos
proper motions; Pulkovo RV licence: CDS rules page unread (CDS down); eclipse tool: Stephenson ΔT limits for 136/709
BCE quoted from memory, `DeltaT_EspenakMeeus` lacks the Canon's lunar correction (~95 s at 763 BCE); moonlight is ON
by default (owner question); grid lines not culled to the view (2-3.5 ms/frame with a grid on).
Fable round 5 merged 2026-12-10: source check (ΔT extrapolation σ now per NASA/Huber M=2500, -500; SMH 2016 S10
eclipse limits cited; α Cen confirmed; Hipparcos/Tycho-2 CC BY-NC confirmed; Pulkovo terms still open = Q9) and
binary motions (135 rows; Sirius, Procyon, 70 Oph, 61 Cyg...), ΔT + 0.53 s·c² before 755 CE so ΔT goes with the DE441
Moon (Q10, default on; `DeltaT.PublishedSeconds` keeps the authors' value), grid culling (1.7 -> 0.23 ms at 110°).
1.11.1 = 1fa55ee. Phone still unreachable at last try: install 1.11.1 when it's back.

## Fable round 6 (2026-12-10, merged)
- DE441 corrections now 9999 BCE - 9999 CE (Horizons serves nothing earlier; earlier needs the 1.5 GB kernel = Q11).
  Worst: Moon 2.6′, Jupiter 4.8′ (9999-9501 BCE edge), Pluto 0.004′. 42f45ae.
- ΔT lunar term refit on 41 SMH 2016 records: 0.42 s/cy² (was 0.53), end 755 CE; RMS 16 s per record. Eclipse tool:
  record constraints (total/partial/rose eclipsed/timed contacts, intersected), path sketch, "Sky ›" visits a typed
  site for the session only (amber label; main session added the same warning to Sightline). 34b3ada.
- 1.12.0 built from this. Install when the phone is reachable (it wasn't at 08:55 and 09:45).

## Radial velocities and space motion (Fable round 4)
Branch `worktree-agent-a302dd8b627195eb2` (on feat/make-functional 1918738). Done, compiled, nothing run in the app.
- `stars.csv`: last column `rv_kms` for 23,431 of 41,095 stars (4,998 of 5,001 at V < 6): Pulkovo compilation
  (Gontcharov 2006, VizieR III/252), Bright Star Catalogue where Pulkovo has none. Script
  `scripts/data/add_radial_velocities.py <dir>` (run last; downloads III/252/table8.dat.gz and V/50/catalog.gz).
- α Cen A and B now move with their centre of mass (Kervella et al. 2016): they were drifting 28′ apart by 3000 BCE.
- `CatalogStar.RadialVelocityKms` → `PositionAt` / `StarProjector.Project(CatalogStar)` / `Altitude(..., rv)`; all
  consumers use it (list in DECISIONS.md 2026-12-10). Details sheet shows "Radial velocity". Settings credit added.
- Effect at 3000 BCE: α Cen 24′ (+ the centre-of-mass fix), Sirius 1.2′, Altair 1.4′, Arcturus 27″, Procyon 30″,
  61 Cyg 38′; Canopus and the Pleiades under 0.2″. Model = Hipparcos §1.5.5; within 3″ of SOFA iauStarpm at
  10,000 BCE (`python -I -X utf8 scripts/data/check_space_motion.py` prints the table).
- Open: owner question 9 (Pulkovo ReadMe has no licence line; shipped on citation like I/311 and V/50). Not done:
  long-term proper motions for Sirius/Procyon (FK6) and a centre of mass for 61 Cyg (DECISIONS.md).
- Tests to write: TESTS-DEFERRED.md, same heading.

## Sky view observing aids (Fable round 4, 2026-12-10, branch worktree-agent-a56a0c25898dfc17d)
Compiled (Windows target + tests project); nothing run except a Node timing of sky.js. Checks: TESTS-DEFERRED.md.
- **Field of view.** Settings › "Instruments: field of view" lists instruments (binoculars: true field; telescope +
  eyepiece: apparent field ÷ (scope focal ÷ eyepiece focal); camera: sensor and focal length, optional turn) with
  add/remove; two examples are seeded. Layers › "Field of view" picks one (or Off) and "on the selected object".
  Model `AstroTool.Core/Sky/Instrument.cs`; saved in `SkyOptions` (`Fov`, `FovPick`, `FovOnSelected`,
  `Instruments`); the renderer gets read-only `FovW/FovH/FovRot/FovName`. sky.js `drawFov`, perf phase `fov`.
- **Moonlight** (Layers › Moonlight, on by default). sky.js `updateMoonlight`/`moonLoss`: Krisciunas & Schaefer 1991
  in a 33 × 65 table over (altitude, distance from the Moon), rebuilt when the Moon moves 0.1° or the sky's own
  limit changes. Stars (both lists), deep-sky marks and planets in Match my sky, the Milky Way's floor and a blue
  tint of the sky texture read it. The frame's extinction table has a 92nd entry: zenith extinction.
- **RA/Dec grid of date**: Layers › Grid › "RA / Dec (equinox of date, <epoch>)", violet; J2000 stays blue. Frame
  carries `precession` (Vondrák matrix, mean of date) and `epochYear`. Both grids now have hour and degree labels;
  the degree label nearest the centre names the equinox.
- **Idle redraw**: `idleInterval()` in sky.js: the time the sky takes to cross half a device pixel, 33 ms to 5 s.
  Wide fields are now drawn when .NET sends a frame (every 5 s at real time) instead of twice a second.
- Sky labels clear of the header and button column: already there (commit 0bf2e73, `refreshUiRects`); the new
  field-of-view text obeys it too. Nothing more done.
- Frame cost (Node, do-nothing canvas, 411 × 755, default settings, no Moon): unchanged within noise (0.9 ms still,
  1.1 ms panning, before and after, on a busy machine); a full Moon up costs nothing measurable more.
- Owner questions (defaults applied): moonlight on by default (it thins the stars near full Moon; Layers turns it
  off); camera frame level with the horizon, not with the celestial pole (a "turn" angle per camera).
- Left: a one-tap way to cycle instruments in the sky view; field stop instead of apparent field; nutation in the
  grid of date (17″, not drawn); grid lines are not culled to the view (2 ms of script per frame with a grid on, as
  before).

## Historical eclipse tool (Fable round 4, 2026-12-10, branch worktree-agent-a3ab5532ccbb94ae9)
- Done, compiled (Windows app + tests project), not run in the app. DECISIONS.md "Historical eclipse tool" has the
  method, the sign of the ΔT shift and the validation tables (known eclipses, NASA Canon, JPL Horizons).
- `AstroTool.Core/Sky/HistoricalEclipses.cs`: `Find(site, from, to, solar, lunar, progress, cancel)` lists eclipses with
  local circumstances at ΔT − 2σ … + 2σ, the ΔT ranges that make a solar eclipse central at the site, and a one-line
  summary. ΔT + δ = the site turned west by 0.0041781°/s × δ (exact in this engine).
- `DeltaT.ShiftOnThisThread(seconds)`: thread-static ΔT offset for "what if" runs; used to check the above, not by the app.
- `Components/Pages/HistoricalEclipsesCard.razor` on the Tools page (after the heliacal card): place (site or typed
  lat/lon/height), years with BCE/CE, Solar/Lunar/Both, "Seen here only", "Penumbral"; background search with
  progress and Cancel, 500 years at most; tap a row for the tables; "Sky ›" jumps the clock to the maximum.
- Speed on the PC: about 2 s per century of both kinds. Phone not measured.
- Open: checks in TESTS-DEFERRED.md under the same heading (nothing run in the app); Stephenson's published limits
  for 136 BCE and 709 BCE are quoted from memory in DECISIONS.md and want a look at the book; partial-eclipse and
  timed-contact limits, a path map and the site's skyline are not done.

## Source check (Fable round 5)
Done 2026-12-10 in worktree branch `worktree-agent-ae386c9d777a88a40` (based on feat/make-functional ba541a1; not
merged, nothing run, both compile checks pass). Details: DECISIONS.md "Source check of from-memory values".
- Huber ΔT extrapolation: N₀ = 1750 was wrong. Now as Espenak & Meeus print it (M = 2500 yr, past counted from
  −500): `DeltaT.ExtrapolationSigmaSeconds`; caution starts about 1130 BCE / 2650 CE. Closes the "Open: Huber"
  notes above. Only that method, its doc comment and two strings in `DateReliability.cs` changed.
- Stephenson limits: 1997 book not available; DECISIONS now quotes SMH 2016's supplement (136, 181, 709 BCE).
- α Cen (Kervella 2016), Hipparcos/Tycho-2 licence (ESA): confirmed, no change.
- Pulkovo/CDS terms: read from the Internet Archive (CDS still down): free for scientific use with citation,
  silent on redistribution. Owner question 9 stays open; data untouched.
- Deferred tests: TESTS-DEFERRED.md "Source check of from-memory values".

## Binary motions, ΔT lunar correction, grid culling (Fable round 5, 2026-12-10, branch worktree-agent-af4639bebf1ce0b89)
Compiled (Windows target + tests project); nothing run except numeric scripts and a Node timing. Checks: TESTS-DEFERRED.md.
Decisions and numbers: DECISIONS.md, three entries dated 2026-12-10 "(Fable round 5)".
- **Binary stars**: `scripts/data/apply_binary_motions.py <dir with hgca.tsv>` (run last, after add_radial_velocities.py)
  rewrote 135 proper motions in stars.csv; list in `scripts/data/binary_motions.csv`. Sirius 2.2′ and Procyon 1.2′ at
  3000 BCE, 70 Oph 15.6′, 61 Cyg A/B 5′ (pair stays together), η Cas and ξ Boo 3.5′, 36 Oph 1.5′, 127 more by the
  Hipparcos–Gaia rule (1.0–4.2′). Settings credits extended. α Cen untouched.
- **ΔT**: `DeltaT.Seconds` adds `LunarEphemerisCorrection` = 0.53 s × (centuries before 755 CE)², both models:
  +122 s at 763 BCE, +207 s at 1223 BCE, +747 s at 3000 BCE. It accounts for the 38–122 s by which the eclipse
  tool's ΔT limits sat above SMH's table S10. `PublishedSeconds` keeps the authors' values. astronomy.cs not touched.
- **Grid**: culled and cached in sky.js; RA/Dec grid 1.7 → 0.23 ms per draw at 110°, 0.1 ms at 60°, less below.
  Bench kept outside the repo: scratchpad `r5/scripts/gridbench.js` (same harness as round 4's bench.js).
- Owner questions: 9 (catalogue licences, now also Gaia DR3 / Brandt 2021 / FK5), 10 (keep the measured ΔT term?).
- Left: refit the ΔT term on all of S10/S11; Castor, γ Vir; stars fainter than 6.5; RA/Dec grid while the clock
  runs fast (1.4 ms); tests pinned to ancient UT dates need a rerun and some re-pinning (listed).

## DE441 fit extended (Fable round 6)
Done 2026-12-10 in worktree branch `worktree-agent-aeeda8b7b97142052` (on feat/make-functional 45e42a8; not merged,
no test run, both compile checks pass). Details: DECISIONS.md "DE441 corrections and Pluto series extended";
tables in `AstroTool.Core/Vendor/AstronomyEngine/README.md`; checks in TESTS-DEFERRED.md under the same heading.
- JPL Horizons serves DE441 only for 9999 BCE Mar 21 – 9999 CE Dec 30 (DE441 itself: 13,200 BCE – 17,191 CE). The
  corrections and the Pluto series now cover all of that (T = −119.977 … +79.998), which is also all the date fields
  accept. Before 10,000 BCE needs the DE441 kernel file (1.5 GB) and a reader: owner question below.
- `LongTermFit`: nine segments (two of 1,500 years before 8001 BCE), 8,600 fit instants, 1,310 check instants.
  Worst cases: 9999–9501 BCE Moon 2.4′, Jupiter 4.8′, Saturn 3.1′; 9501–7001 BCE Moon 2.6′, Jupiter 3.0′;
  3000–9999 CE Moon ≤ 0.4′, Jupiter and Saturn ≤ 1.5′; 6501 BCE – 3000 CE as before.
- Pluto: 200 pieces, 0.004′ worst everywhere. Source data +115 KB (313 KB + 70 KB). Speed unchanged.
- `DateReliability`: range 9999 BCE – 9999 CE, ten-era accuracy table; Settings text; eclipse card year limit.
- ΔT back to 9999 BCE looked at only (127.6 h ± 28.6 h; finite and smooth); `DeltaT.cs` not touched.
- Fit data and the console harness: scratchpad `de441x/`, `plutox/`, `fitx/` (outside the repo; can be refetched
  with the two scripts in about 15 minutes).
- Owner question 11: download the DE441 kernel (`de441_part-1.bsp`, about 1.5 GB, from ssd.jpl.nasa.gov) to carry the
  fit back to 13,200 BCE for Upper Palaeolithic work? Default: no, until asked; the date fields would also need
  five-digit years.

## ΔT refit and eclipse extras (Fable round 6, 2026-12-10, branch worktree-agent-acfaa5e61eb33f405)
Based on feat/make-functional 45e42a8. Compiled (Windows target + tests project); nothing run in the app, no tests
written or run. Checks: TESTS-DEFERRED.md, same heading. Reasons and tables: DECISIONS.md, two entries "(Fable round 6)".
- **Refit (done).** 41 solar records of SMH 2016 tables S10/S11 (709 BCE – 1575 CE; 14 at sites printed in their
  supplement, 27 at well-known sites accepted where the window reproduces), 75 limits, run through the engine.
  `DeltaT.LunarCorrectionSecondsPerCentury2` 0.53 → **0.42**; end year stays 755; form unchanged. After it our
  limits agree with SMH's to 0 s in the mean, 16 s RMS per record (11 s for the printed sites); after 800 CE the
  offset is 0 ± 13 s with no term. `PublishedSeconds` and the sigma functions untouched.
- **Sky › at the typed place (done).** `LocationService.VisitAsGuest` / `ReturnHome` / `IsGuest`: a session visit,
  nothing saved. Sky view: amber button "Viewing from … · ↩ own site" in place of the place label (Home.razor: one
  inject, one small block).
- **ΔT from records (done).** `AstroTool.Core/Sky/HistoricalEclipses.Records.cs`: `Constrain(eclipse, record)` →
  ΔT ranges for total / annular / not complete / magnitude ≥ or ≤ / rose or set eclipsed / a timed contact
  (after sunrise, before sunset, after sunset, before sunrise, sundial; hours, minutes or UŠ on the card), solar and
  lunar; `Intersect` combines statements, each of which may have its own place. Card: "What a record says" under an
  opened eclipse.
- **Path sketch (done).** `HistoricalEclipses.CentralPath` + an SVG on the card: grid, place, the band at nominal ΔT
  and dashed at ± σ. No map data.
- **Speed (PC):** statement 4–125 ms, path 22 ms; both off the UI thread, the statement sweep with progress and
  Cancel. Phone not measured.
- **Left:** seasonal hours, Chinese time units, altitude-timed records and lunar magnitude at rising/setting (S14)
  as statements; a measured skyline or observer height for rising/setting records (SMH use the walls of Babylon);
  sites for the 12 S10/S11 records that could not be placed (Stephenson 1997 has them); the timed tables S1–S9
  need the records' own times, which the supplement does not print; the typed place has no time zone of its own.
  Harness and downloads: session scratchpad `work/refit`, `work/check`, `work/fit*.py`, `dl/` (not in the repo).

## Fable round 7 (2026-12-10): Babylonian / lunar-calendar tools
Two Fable agents: (A) new-crescent visibility (Yallop, Odeh, Schaefer physical) + month starts + Babylonian Lunar Six,
(B) Normal Star passages and Moon/planet conjunctions and occultations in cubits/fingers (Astronomical Diaries style).
Each puts its card in its own component; ToolsPage gets one line each. 1.12.0 APK built, phone still not on adb.
Both round-7 Fable agents hit the Fable limit (resets Fri 2026-12-11 15:00 PT) part-way. Saved work:
- crescent/Lunar Six: branch worktree-agent-a157bf2ecf1a1dd65 (core 2eb7536 + card 12c8fee; docs/validation missing)
- Normal Stars: branch worktree-agent-affb4b2fbc3292b57 (table+engine 7df2f27, card ac3392d; ToolsPage line,
  build, docs, validation missing; uncommitted doc edits in its worktree)
Finishing both on Opus subagents (owner chose Opus at the previous limit).
Both finished on Opus and merged (f9fafc1 crescent/Lunar Six: ME dating fixed, Yallop/Odeh verified from the papers;
3d22195 Normal Stars: stationary-point search fixed, Jones/Gonzalez checks). 1.13.0 = a8920c6, APK building.
Next: install on the phone when adb sees it; deferred tests after the Fri 2026-12-11 reset; then a 1.13.x release.


## Lunar crescent and Lunar Six (Fable round 7, branch worktree-agent-a157bf2ecf1a1dd65)
Based on feat/make-functional 326af2b. No tests written or run, app not launched (rule until 2026-12-11); checks go to
TESTS-DEFERRED.md under the same heading; physics checked with a console harness in the session scratchpad (`lc/`).
- Goal: Tools card "Lunar crescent and Lunar Six": first/last crescent per lunation (Yallop q, Odeh V, Schaefer
  physical, lag rules, Maunder/Indian/Bruin), month starts (optional Babylonian month names), Lunar Six of a month.
- Sources fetched and read (scratchpad `lc/dl`): Yallop NAO TN 69; Odeh 2004; Sachs–Hunger Diaries introduction
  (Lunar Six definitions, month names); Brack-Bernsen & Hunger 2002 (TU 11, 10 UŠ rule); Brack-Bernsen (Brill chapter).
- **Done:** core `AstroTool.Core/Sky/LunarCrescent.cs` (`Find`, `MonthStarts`, `LunarSix`); card
  `AstroTool/Components/Pages/LunarCrescentCard.razor` + one ToolsPage line (after the lunar extremes card); DECISIONS
  entry "Lunar crescent visibility, month starts and the Lunar Six (Fable round 7)"; checks in TESTS-DEFERRED. Both
  compile checks pass (Windows target, tests project). Not merged into feat/make-functional.
- **Harness results:** Yallop TN 69 Table 4, 8 rows: q within 0.001. Huber GN 10767: days exact, ± 0.2 UŠ. VAT 4956 (568/567 BCE): Nisannu 1 on 22 April,
  every recorded day number reproduced, na within 0.2–0.9 UŠ, NA 2.7–2.8 UŠ above the record. Schaefer (crescent's
  whole light as one source) sits at q ≈ −0.1, about a magnitude generous. PC: 6–22 ms per lunation.
- **Finished on Opus after the Fable limit:** reviewed the diff (no network calls, no file operations, nothing odd);
  fixed the day of ME (now the day beginning at its sunset, as the Diaries and Huber; was a day early); constants of
  Yallop and Odeh checked against the fetched papers (DECISIONS); Lunar Six checked against Huber's computed month
  GN 10767 (all days exact, values within 0.2 UŠ with upper limbs).
- **Left:** horizon dip; real Babylonian intercalations; a line-source threshold for the crescent; more of Huber's or
  Huber–Steele's computed tables; everything in the app unseen (no launch allowed); merge into feat/make-functional.


## Normal Stars and close approaches (Fable round 7, branch worktree-agent-affb4b2fbc3292b57)
Fable agent stopped at its limit; finished on Opus 2026-12-10. Not merged yet.
- Done: `AstroTool.Core/Sky/NormalStars.cs` (37 entries: Sachs & Hunger's 32 default, Jones's 28 core, all 37;
  HIP ids checked against stars.csv; cubit presets 2.3°/24 default, 2°/24, 2½°/30, 2½°/24, custom),
  `Sky/CloseApproaches.cs` (longitude / right ascension / least separation; topocentric; occultation contacts;
  night views; ΔT ± σ variants), `Components/Pages/NormalStarsCard.razor` on the Tools page after Historical
  eclipses (off-thread search with progress/cancel, phone table, detail, "Sky ›" with a session visit).
  Opus review: fixed the planet turning-point search (signed extreme instead of |difference|), corrected the
  Jones/Bremner comparison instant and several validation notes in DECISIONS; validation rerun (same results).
  Windows target and tests project compile; Android target not compiled.
- Validation (DECISIONS 2026-12-10 entry): Gray's Cancer/Scorpius star places within 0.05°; Jones's −270 Mars/Spica
  to 0.013°; all six Gonzalez star occultations and five of six planet ones reproduced at Babylon; −123 Saturn
  misses by 0.8′ (Gonzalez's discordant cluster); −226 θ Leo and −84 ρ Leo only partly fit.
- Left: the checks logged in TESTS-DEFERRED ("Normal Stars and close approaches") after 2026-12-11; Android
  build; phone speed; merge into feat/make-functional; Babylonian calendar dates on rows (needs the lunar-calendar
  agent's month starts); stations / first-last visibilities vs Normal Stars.

## Opus round 8 (2026-12-10, owner: "Continue."; Fable at its limit until Fri 15:00 PT)
1.13.0 installed on the phone 2026-12-10 (cold start OK). Three Opus agents in worktrees:
(A) Babylonian calendar (Parker–Dubberstein intercalations) on Normal Stars / Lunar Six rows, horizon dip,
planetary Greek-letter phenomena card; (B) eclipse record statements: local solar time for typed places, seasonal
hours, Chinese ke/shi/geng, altitude-timed, lunar magnitude at rising/setting, skyline/height; (C) Castor and γ Vir
centre-of-mass motions, Mira-type variables missing vs BSC, nutation in the grid of date.
All three merged 2026-12-10 (d2117c8 eclipse statements, 1d95089 stars, 9a90fdb Babylonian calendar); both
compile checks pass; pushed. Nothing run in the app. Next: version bump and APK when wanted; deferred tests after
the Fri 2026-12-11 reset.

## Eclipse record statements (Opus round 8, branch worktree-agent-ace873dab6a4229aa)
Based on feat/make-functional 58ea404. Compiled (Windows target + tests project); nothing run in the app, no tests
written or run. Checks: TESTS-DEFERRED.md, same heading. Method, sources and numbers: DECISIONS.md, top entry.
- **Done.** Typed place clock (local mean / sundial / typed UTC offset; ids LMT, LAT, UTC+hh:mm in
  `ObserverLocation.TimeZoneId`, kept by the Sky › visit). Record statements: mean time, after moonrise / before
  moonset, seasonal day and night hours, Chinese kè / shí (chū, zhèng) / gēng, Sun or Moon altitude (degrees, cubits,
  fingers), magnitude at rising/setting for Sun and Moon (fraction, fingers/digits, fēn). Horizon per statement:
  flat, skyline altitude or eye height (dip), and limb. Card UI for all of it.
- **Checks (console, scratchpad `ecl8/h`):** SMH 2016 S4 Almagest timings reproduced to −59…+55 s (RMS 46 s, 7
  records); S13 with SMH's walls convention RMS 57 s (flat 122 s); S12 solar best flat.
- **Left:** Chinese definitions (kè counts by dynasty, chū/zhèng kè, dusk 2.5 kè) and the twelfth/fēn magnitude
  units are from memory: check Stephenson 1997 ch. 9 or similar. S14 records' own magnitudes are not in the
  supplement, so magnitude at rising/setting is unchecked against published values. Star-altitude or
  star-culmination timings (S2) not offered. −720 Mar 19 (−225 s) unexplained. Phone speed of seasonal statements.

## Castor, γ Vir, Miras (Opus round 8)
Branch `worktree-agent-aa0b9629af49398d7`. Both compile checks pass; nothing run in the app. Decisions and numbers:
DECISIONS.md "Castor and Porrima on their centre of mass" and "Mira variables drawn at their maximum".
Done:
- Castor and Porrima move with their centre of mass (`apply_binary_motions.py`), from Sixth Orbit Catalog orbits
  (Torres et al. 2022; Scardia et al. 2007) and places decades apart (FK5 + Hipparcos; Hipparcos + Gaia DR3).
  Shift at 3000 BCE: Castor 4.2′, Porrima 5.7′ (10,000 BCE: 10.2′, 13.5′). Both are Normal Stars.
- 128 Mira variables drawn at their GCVS maximum (Mira 2.0, χ Cyg 3.3, R Leo 4.4 ...); every Mira of the Bright
  Star Catalogue now in stars.csv (41,205 rows; tycho2.bin 314,246). New `var` column from the GCVS for 3,422 stars:
  sheet row "Variable star", GCVS names in DisplayName and search. New last pipeline step `add_variable_stars.py`.
- Settings credits: GCVS, Sixth Orbit Catalog. Owner questions 9 (extended) and 12 (new).
Left:
- Nutation in the RA/Dec grid of date: not done. SceneFrame sends only the mean precession matrix (`PrecessionOfDate`);
  nutation exists in the Core only inside the vendored engine and `TimeSystems` (sidereal time). Adding it means a
  new frame field and a decision against the 2026-12-10 one that the grid of date should be the mean grid (what
  catalogues use). 17″ at most: under a pixel at any field where the grid is drawn.
- T CrB stays at Hipparcos's 10.08 (tycho2.bin); η Car still at the BSC's 6.21.
- The star sheets of the 128 Miras should be looked at on the phone (TESTS-DEFERRED).

## Babylonian calendar and planetary phenomena (Opus round 8)
Branch worktree-agent-a65c144b3b4ea3771 (from feat/make-functional 58ea404). No tests or launches (rule until
2026-12-11); checks in TESTS-DEFERRED.md under the same heading; console harness in the session scratchpad `bab/`.
Both compile checks pass (Windows target, tests project). Not merged. DECISIONS entry of the same name has the numbers.
- Done: `Sky/BabylonianCalendar.cs` (crescent months at Babylon, numbered by Parker-Dubberstein's intercalations via
  van Gent's converter table, 19-year cycle after 499 BCE, kings to SE 160; cycle carried on after 76 CE, estimated
  before 626 BCE, both marked). Labels match P&D for all 8,670 months; day 1 the same in 93.6 % (Schoch rule).
- Done: Babylonian date column on Normal Stars rows (checkbox) and on the Lunar Six; the crescent card's month names
  now come from the calendar. Lunar Six eye height (dip 1.76' sqrt h), default 0 m (SMH 2016 use no height).
- Done: `Sky/PlanetPhenomena.cs` + `PlanetPhenomenaCard.razor` (after Normal Stars): Gamma Phi Theta Psi Omega / Xi Omega Gamma
  Sigma, stations, oppositions, conjunctions; arcus visionis (Ptolemy, default) or the physical model; Babylonian dates.
- Left: the deferred checks; Android compile; merge; month-level check of planet records (Diary months); Jupiter/Mars
  records; a Theta threshold of its own; zodiac sign per phenomenon; a sourced height for the walls of Babylon.
- Owner questions (defaults applied): calendar rule Schoch (matches P&D best) rather than the card's Yallop; Lunar Six
  eye height 0 m; planet rule arcus visionis (closer to the Saturn records) rather than the physical model.
1.14.0 (92c6fd6) built and installed on the phone 2026-12-10, cold start OK. Then GHSA-rqwp-67g9-2w53 (published
2026-12-10, ASP.NET Core DoS) flagged transitive Microsoft.Extensions.Validation 10.0.0 (via WebView.Maui →
Components.Forms); pinned 10.0.16 in AstroTool.csproj (OSV clean); Windows build clean, no vulnerable packages left.
The installed 1.14.0 APK predates the pin (no server in the app, so no practical exposure); next APK carries it.


## Zodiac and Goal-Year texts (Opus round 9)
Branch feat/babylonian-zodiac-goalyear (from feat/make-functional 92c6fd6), worktree agent-af634a04d4ab62d42. Both
compile checks pass; nothing run in the app. Numbers and sources: DECISIONS.md, top entry. Checks: TESTS-DEFERRED.md.
- Done: `Sky/BabylonianZodiac.cs` (Britton 2010 default, Huber 1958 option; Spica at −100 within 0.1′ of the
  published places). Zodiac column on planet phenomena and Normal Star rows, in the Normal Stars list and detail.
- Done: `Sky/GoalYear.cs` + Goal-Year mode on the planet phenomena card: for a goal year (SE), each section's source
  year with Babylonian dates, the date carried forward (months + the texts' or Gray's shift, month-shift flag), the
  computed goal-year events and Δ; Normal Star passages optional. Modal shifts reproduce Gray 2009 table 6.1 within a day
  (passages within 2).
- Done: ΔT ± σ column for planet phenomena (day change of each visibility under ΔT ∓ σ).
- Left: Moon sections of a Goal-Year text (Lunar Six Y − 18, sums Y − 19, eclipses) are only named; a check against a
  real Goal-Year text (ADART VI) row by row; "beginning/end of a sign"; ΔT ± σ in Goal-Year mode; Android compile;
  merge; the deferred checks.
- Owner questions (defaults applied): zodiac origin Britton 2010 (Huber/Gray–Steele 0.12° less); no System A/B switch
  (sources read give one zodiac, A/B differ in equinox norm); Goal-Year date shift "as the texts" with the first value
  where texts differ (Saturn −6 not −5, Mars 47 y +12 not +4).


## Source check 2 (Opus round 9, branch worktree-agent-a7cbee92e72d2f8da)
From feat/make-functional 92c6fd6. Second look-up of values written from memory; table in DECISIONS.md "Source check 2
(Opus round 9)". Downloads in the session scratchpad `src9/dl`. No tests or launches (rule until 2026-12-11).
Done:
- Chinese time units against Suishu ch. 19, Stephenson 2007 (JAHH 10, 211) and Sôma, Kawabata & Tanikawa 2004 (PASJ
  56, 887): kè counts by period, dusk/dawn 2.5 kè, watches confirmed; "n kè" now the middle of the n-th kè (was its
  start: 7.2 min); Song sources count zǐ from 0:00 (new "Song count", set from the eclipse's year: 1 h).
- Lag ≥ 48 min "Babylonian rule" (Fatoohi 1998: Bruin's misattribution), Fotheringham's formula (his own rough
  form), dip 1.76′ √h (Bowditch), Babylon's coordinates (SMH 2016), the 2.2° cubit (Fatoohi & Stephenson 1998),
  P&D's Schoch rule, binary masses, Vondrák coefficients (ERFA), Phaseis 12°/15°: sourced; text and comments only.
- 2024–25 almanac check: oppositions within 3 min of NAOJ; stations are in longitude, almanacs give RA (3.5 h to
  2.6 d apart). Finding and exact correction for the Babylonian agent in DECISIONS (PlanetPhenomena not touched).
- Both compile checks pass.
Left: still unverified (no copy reachable): Schaefer & Liller 1990, the 2025/2015 standstill values, VAT 4956 (m)
values, Meeus eq. 49.1 constants (counting only). Deferred checks: TESTS-DEFERRED "Source check 2 (Opus round 9)".
Owner questions 13–15.

## Round 9 merged (2026-12-10)
69abbc0 zodiac + Goal-Year, c048686 source check 2, ac45538 follow-ups (2.2° cubit preset, stations-in-RA note).
Both compile checks pass; pushed. Android target last compiled with 1.14.0 (before round 9).
Opus round 10 next: (A) Goal-Year Moon sections; (B) sky view: nutation in the grid of date, one-tap instrument
cycling, field stop.

## Sky view: true-of-date grid, instrument cycling, field stop (Opus round 10)
Branch worktree-agent-ae9407df9d5ef2e99. Compiled only; checks in TESTS-DEFERRED.md, reasons in DECISIONS.md.
Done:
- Grid of date on the true equator and equinox (engine nutation, IAU 2000B 5 terms), at every date.
- ◎ button in the sky view's button column cycles off → instruments → off (Home.razor `NextInstrument`).
- Field stop for eyepieces (`Instrument.FieldStopMm`, Settings › Instruments "Field from"); old settings load
  unchanged (console check of the JSON only).
Left: nothing of the three. Not done: a mean-of-date grid beside the true one (would be a second matrix per frame);
editing a saved instrument in place.

## Goal-Year Moon sections (Opus round 10)
Branch worktree-agent-a89982526193e6527 (from feat/make-functional 46fe9e0). No tests or launches (rule until
2026-12-11); console harness in the session scratchpad `gym10/`.
- Sources read: Steele 2007 (Aestimatio 4); Brack-Bernsen & Hunger 2002 (TU 11) section V; Brack-Bernsen & Hunger
  2008 (SCIAMVS 9, BM 42282+42294): the six rules and the corrected cases; Brack-Bernsen, "Prediction of Days and
  Pattern" (AfO 52): days stay, +1 for a corrected rule, −1 when NAN needs the addition; Brack-Bernsen 1999 (Swerdlow
  ed., scanned): LBAT 1285, goal year SE 194, whole lunar section transcribed (table 1).
- Done: core `Sky/GoalYear.Moon.cs` (Lunar Six of the months 223 before the goal year's, the six sums before them,
  the Goal-Year rules with their corrected cases and days, eclipses with fingers and the Saros prediction); Goal-Year
  mode of the planet card: Moon chip, sums / Lunar Six / eclipse tables, off the UI thread with progress and Cancel.
  DECISIONS entry (top), TESTS-DEFERRED section of the same name. Both compile checks pass.
- Done: LBAT 1285 compared row by row (DECISIONS): sums within ±2 UŠ, 12/13 day-1s, days mostly agree; found that
  round 7 had checked the text against the wrong month (XII₂ SE 175, not I SE 176).
- Left: KUR correction threshold (ours, 10 UŠ); the Babylonian Saros scheme itself; ADART VI beyond LBAT 1285; typing
  a text's own values into the card; the deferred checks; Android compile; merge.
- Owner questions (defaults applied): KUR threshold 10 UŠ (12 fits our months as well); Moon computed at the card's
  place (Babylon by default) with upper limbs and no dip, as the Lunar crescent card.

## Round 10 merged (2026-12-10)
fd59edb sky view (true-of-date grid, ◎ instrument cycling, field stop); Goal-Year Moon sections merged after it.
Both compile checks pass; pushed. Android target not compiled since 1.14.0. Next: 1.15.0 APK (carries the
Validation pin) and install; deferred tests after the Fri 2026-12-11 reset.
1.15.0 (27eaff7) built (Android compiles; no NU1903) and installed on the phone 2026-12-10, cold start OK.

## Opus round 11 (2026-12-10)
(A) Curvigrams: declination statistics for saved / pasted orientations (Ruggles, skyscapeR method, Monte Carlo
significance, target lines at epoch). (B) Babylonian Saros scheme (Steele 2000 / Britton) with actual eclipses
marked; "compare with a text" entry on Goal-Year mode. Next: merge both, compile checks, push.

## Curvigrams (Opus round 11)
Branch worktree-agent-a80b76eaadb15e3ea. Declination curvigram of saved and pasted orientations with a random-azimuth
Monte Carlo test, target lines at an epoch, text table. Core: `AstroTool.Core/Sky/Curvigram.cs`; card:
`AstroTool/Components/Pages/CurvigramCard.razor` (one line on the Tools page). Method notes: DECISIONS.md.
- Done: Core (kernels with σ propagated through refraction + declination by Gauss–Hermite; random-azimuth Monte
  Carlo with pooled envelope, global and cluster p as skyscapeR 2.0.0; z-scores as 0.2.2; fixed seed; target lines;
  list parser; table text). Card with saved/pasted inputs, epoch, limb, lunar and star lines, test off the UI thread
  with progress and Cancel, SVG plot, copyable table. Console checks: RugglesRSC reproduces skyscapeR 0.2.2's peaks
  (−30.03° 10.7σ vs −30.11° 10.34σ; −17.01° 1.11σ vs −17.00° 1.09σ); null size 5.5 %. Both compile checks pass.
- Left: in-app checks (TESTS-DEFERRED.md "Curvigrams (Opus round 11)"); owner questions: ± as 1σ; skyline as the
  default null horizon; a built-in RSC example. Not done: skyscapeR's modelTest (specified nulls), exact transformed
  (skewed) densities, a declination histogram.

## Saros scheme and text comparison (Opus round 11)
Branch worktree-agent-a5e3ab872903f29b1 (from feat/make-functional 278ad51). No tests or launches (rule until 2026-12-11);
console harness in the session scratchpad `saros11/harness`.
Both compile checks pass; not merged. Numbers and sources: DECISIONS.md, top entry. Checks: TESTS-DEFERRED.md, same heading.
- Done: core `Sky/HistoricalEclipses.Saros.cs` (SarosScheme: 8-7-8-7-8 layout; phases Early (Steele 2000 / Brack-Bernsen &
  Steele 2005, row 1 = −746 Feb 6), Saros Canon (Steele table 3), c. −250 revision (inferred), your own; solar 4
  possibilities before the lunar). Historical eclipses card, mode "Babylonian Saros scheme": years (300 at most), lunar /
  solar / both, possibilities with Babylonian dates, eclipse, seen at Babylon, fingers, onset in UŠ; eclipses on no
  possibility in amber. 491 years of lunar possibilities 5.9 s on a PC.
- Done: validation. BB&S 2005 table 1: 910/912 cells in the printed column and row, 901 same date (the rest are 6 slips in
  the table and 5 full moons at midnight). Steele's unpredicted eclipses reproduced (−339, −321, −285, −281; none seen missed
  before −339). Saros Canon: 37/38 of table 3.
- Done: `Sky/GoalYear.Compare.cs` + "Compare with a text" under the Goal-Year mode (`GoalYearTextCompare.razor`): Lunar Six,
  sums, phenomena, passages (cubit select), eclipses typed one per line; text − computed per row and stats. LBAT 1285 lines
  reproduce the round-10 numbers; computed lines round-trip to Δ 0.
- Left: Steele's c. −200 and c. −110 revisions (his table 2 is an image; not read); the c. −250 phase is inferred; solar
  layout before −250; Huber & De Meis 2004 check; Normal Stars / Lunar crescent cards have no compare box (the Goal-Year one
  takes Lunar Six and passages of any month); deferred checks; Android compile; merge.
- Owner questions (defaults applied): (a) c. −250 phase row 31 (row 1 = −262 Jan 26) rather than row 16 (−255 Mar 8), both
  miss nothing; (b) solar row 1 at the new moon before lunar row 35, also applied before −250; (c) Saros mode always at
  Babylon (the card's place is ignored there).

## Round 11 merged (2026-12-10)
65bf574 curvigrams, f3dab73 Saros scheme + text comparison. Both compile checks pass; pushed. Android not compiled
since 1.15.0. Next: a 1.16.0 APK; deferred tests after the Fri 2026-12-11 reset.
1.16.0 (d0a00b7) built and installed on the phone 2026-12-10, cold start OK.

## Opus round 12 (2026-12-10)
(A) Zenith/nadir passages, Šprajc horizon-calendar dates, gnomon/shadow tool (new card). (B) MUL.APIN star layer
(Hunger & Pingree / Hunger & Steele identifications), MUL.APIN heliacal-rising and ziqpu schemes vs computed
(Schaefer 2007), Egyptian decans only if published identifications. Next: merge both, compile checks, push.

## Zenith passages and gnomon (Opus round 12)
Branch worktree-agent-a04ce54d4d89e12a1 (from feat/make-functional b135ef1). No tests or launches (rule until 2026-12-11);
console harness in the session scratchpad `zp12/harness`. Both compile checks pass; not merged. Method and numbers:
DECISIONS.md, top entry. Checks: TESTS-DEFERRED.md, same heading.
- Done: Core `Sky/ZenithPassage.cs` (zenith and nadir passages from every transit, moment δ = ±φ, ±4 days of noon
  altitudes, intervals with 13/20/260 marks, horizon calendar: same and opposite azimuth dates on the skyline or a level
  horizon, centre/upper/lower limb) and `Sky/Gnomon.cs` (tip shadow on any plane, centre/umbra/penumbra, noon shadows at
  solstices and equinoxes, day curves, hour lines, φ and ε from solstice shadows). Card `ZenithGnomonCard.razor`, one line
  on the Tools page; year scan off the UI thread with progress and Cancel; SVG plot of the shadow-tip curves.
- Checked (console): Teotihuacan 18 May / 24 Jul; 14.7° N 260 days Aug→Apr; Syene −239 misses by 22′.
- Left: deferred in-app checks; Android compile; merge. Owner questions (defaults applied): (a) horizon calendar default
  limb = Sun's centre (Šprajc often quotes the upper limb at first gleam); (b) day counts in local mean solar days
  (a zone clock can differ by one for events near midnight); (c) the gnomon defaults to 1 unit plumb on a horizontal plane.

## MUL.APIN and decans (Opus round 12)
Branch worktree-agent-adbd9102546b4cad0 (from feat/make-functional b135ef1). No tests or launches (rule until 2026-12-11);
console harness in the session scratchpad `mul12/harness`. Both compile checks pass; not merged. Details: DECISIONS.md top entry.
- Done: `wwwroot/data/mulapin.json` (65 names of the star list, H&P 1989 / H&S 2018 identifications with page, certainty,
  other views; builder `scripts/skycultures/build_mulapin.py`). Sky layer in sky.js (`CULT`, `drawCulture`; off by default,
  Layers › MUL.APIN stars; `SkyOptions.MulApin`, old saved options load with it off: console-checked).
- Done: Core `Sky/MulApin.cs` + Tools card `MulApinCard.razor` (one line after the Curvigram card): star list with sources,
  34 dated heliacal risings and 13 ziqpu pairs vs computed at an epoch/latitude, scan of epoch × latitude (fixed I 15
  anchor and free anchor). Fast model agrees with Heliacal.Find within 0.96 d. Anchor-free best 625 BCE, 31.5°, RMS 6.5 d
  (shallow; ~68 %: 1250 BCE – 1 CE); Schaefer 2007 has 1370 ± 100 BCE at 35.1° (not reproduced; star choices and AV differ).
- Left: decans (no published identification list read; skipped, not guessed); in-app checks (TESTS-DEFERRED.md, same
  heading); Android compile; merge.
- Owner questions (defaults applied): (a) which stars stand for each group in the rising scheme (default: the first of the
  listed bright stars, `MulApin.cs`); (b) Hunger & Pingree's identifications as the drawn default, Hoffmann's (Stellarium) as
  "other views" only; (c) ideal days scaled to the tropical year (× 365.24/360) rather than taken as real days.

## Round 12 merged (2026-12-11)
336eb93 zenith passages + gnomon; MUL.APIN merge adds the Settings credit (Oracc GKAB CC BY-SA 3.0, IAU All Skies
Encyclopaedia CC BY 4.0, Hoffmann as facts). Both compile checks pass; pushed. Egyptian decans skipped (no published
identification list read). Fable resets Fri 2026-12-11 15:00 PT; the deferred tests come after that.

## Review of eclipses/curvigram/zenith/sky (Opus round 13)
Read-only review of the round 4–12 code for these tools; three fixes committed (TESTS-DEFERRED.md, same heading). Settings
JSON checked in a console: a save without instruments, field stops or MUL.APIN loads with the defaults; the read-only
FovW/FovH/FovRot/FovName are written and ignored on reading; a saved instrument list replaces the default one. Not fixed,
for a decision or a test:
- HistoricalEclipses.cs:586-589 (CentralWindows): when the Sun is down at both ends of a central ΔT window only its midpoint
  is tried; a window whose Sun-up part does not contain the midpoint (long open windows, path along the parallel) is dropped.
- HistoricalEclipses.cs:556-557, 573: the ΔT edges use Bisect, whose tolerance is 0.05 s in days (5.8e-7), on shifts in
  seconds: always 40 halvings instead of ~9 (BisectSeconds exists). Right answer, a few times slower at each edge.
- sky.js drawCulture/loadCulture: if data/mulapin.json fails to fetch or parse, C.raw stays null and loading false, so a
  fetch (and a console error) is retried on every drawn frame while the layer is on.
- AlertService.cs:75 uses Astronomy.Where: a Reschedule while a visited (guest) place is shown, e.g. a ΔT model change in
  Settings (SettingsPage.razor:397), schedules the notifications for the visited place until the next reschedule.
- SettingsPage.razor:226-233: while a guest place is shown, the Observer card and the prefilled "Enter coordinates" are the
  visited place with no note; "Use these coordinates" then saves it as home. Explicit, but easy to do unknowingly.
- Home.razor:41: tapping the top-bar guest label with the Sightline panel open leaves the panel's result on the visited place
  (the panel's own button now recomputes; the panel does not watch location changes).
- CurvigramCard.razor:184, 236: the default paste latitude and the "this site's skyline" test horizon come from the shown
  place, i.e. the visited one while a guest place is shown.
- HistoricalEclipses.Records.cs:287 NearestRiseSet is the first event after x − 0.52 d, not the nearest: a count "after
  sunrise" of more than ~12.5 h is measured from the next sunrise (negative). Unlikely in records.

## Review of Babylonian tools (Opus round 13)
Read BabylonianCalendar, BabylonianZodiac, PlanetPhenomena, GoalYear (+ .Moon, .Compare), LunarCrescent, NormalStars,
CloseApproaches, MulApin, HistoricalEclipses.Saros and their six cards. Checked numerically in a scratch console
(rv13a): calendar labels and MonthLunation against all 8,670 P&D months (0 wrong); label sequence −2500 to 2500
(61,843 lunations, no gaps or wrong intercalations); DateOf one second either side of each day's sunset (0
problems, 700 instants, 1500 BCE to 1300 CE); 6-month block months against one continuous 29-or-30-day chain over
all of P&D (0 differences with Schoch's rule); Saros early phase (Ptolemy's −720/−719 eclipses on rows 18, 20, 21);
Goal-Year SE 194 (planets and Moon plausible: ŠÚ/na/ME/GE₆ rms 0.5–1 UŠ); the text-compare parser on sample lines.
One fix (TESTS-DEFERRED). Open doubts, not changed:
- GoalYear.Compare.cs:244 (`SixName`): "case optional" folds "NA" to na (sunrise → moonset). Sachs & Hunger write NA
  for the first-crescent interval and na for the one after full moon, and LunarCrescentCard labels the first one
  "NA", so a scholar typing "XII2 175 NA 11" is silently compared with na (in the sample, Δ 8.8 UŠ instead of
  −17.5). Owner question: treat an all-capital "NA" as NAN (and say so in the help), or keep NAN only.
- GoalYear.Compare.cs:270 (`ParseSexagesimal`): "4,17" is 4×60+17 = 257 UŠ by the texts' convention, which a user
  with a decimal-comma keyboard may mean as 4.17. Documented, so not changed; a warning for Lunar Six values ≥ 60 UŠ
  would catch it.
- BabylonianCalendar.cs:243: each 6-month block takes one lunation of lead-in for the 29-or-30-day rule. Exact for
  the calendar's rule (Schoch; no difference found), but a run of forced months longer than one could start a block
  differently from the chain for other criteria; no card builds the calendar with another rule today.
- GoalYear.Moon.cs:215 (`ComputeMonth`): when the calendar's evening has no moonset in the search window, NAN is
  LagMinutes / 4 = NaN and would print as garbage; only at extreme latitudes.
- LunarCrescent.cs:477: the Schaefer pass interpolates topocentric RA/Dec linearly over up to 4 h (diurnal parallax
  sags a few arcminutes at mid-window); a few hundredths to 0.2 mag at 1–3° altitude. As Heliacal.cs does.

## Round 13 (code review) merged (2026-12-11)
Two Opus reviewers over rounds 8–12: dff890b (curvigram decimal-comma paste, horizontal gnomon facing, sightline after
"My site"), 5af9e04 (Saros solar row-1 date a day late half the time). Main session: alerts on the saved site, Settings
note while visiting, MUL.APIN fetch once, "NA" = NAN in the compare box. Open doubts in the two review sections above
(owner: decimal comma "4,17" in the compare box is read as sexagesimal 4,17 = 257 UŠ).
1.17.0 (263dd72) built and installed on the phone 2026-12-11, cold start OK.
Next: after the Fri 2026-12-11 15:00 PT reset, work through TESTS-DEFERRED.md (start with the save-file and settings
checks, then the cards by round), then a 1.17.x GitHub release (built without -Measure).

## Deferred tests triaged (round 14)
Done: TESTS-DEFERRED.md rewritten into five tiers in run order (0 data and machine 31, 1 Core unit tests 258 in 18 class groups with the test file named,
2 Windows app 217, 3 phone 38, 4 source or owner 11). 569 checks before; 555 kept (36 of them marked SUPERSEDED) plus 14 exact duplicates folded in and
listed, so 569 are accounted for. No check text dropped; no tests run, no code touched.
Next: after the reset, work the tiers top to bottom; start Tier 1 with the stale pins (catalogue count, pre-755 CE UT dates, PlutoDeepTimeTests).

## Review doubts fixed (Opus round 14)
Six round-13 doubts fixed, one commit each; console checks in scratchpad fx14 (no tests, no app runs). Left alone (owner
questions): decimal comma "4,17" in the compare box, the Lunar Six block lead-in, Schaefer linear interpolation.
- 84b2b63 CentralWindows edges use BisectSeconds (were 40 halvings at a days tolerance); edges same to 0.1 s.
- e4d5f21 CentralWindows: Sun-up at mid-eclipse sampled every 300 s of ΔT across each window, near misses (≤ 1.5° under)
  refined; each Sun-up stretch its own window (an off-centre one is no longer dropped; up-down-up splits in two).
  Real scan (10,176 eclipse-site pairs) unchanged and as fast; synthetic cases found.
- 38328c9 NearestRiseSet is the nearest event (within 0.52 d); timed counts are measured from the event nearest
  contact ∓ count, so a count over ~12.5 h (long night) works (2010 Dec 21 from 60° N: old no range, new nominal).
- 159a8b4 Goal-Year NAN null ("—", no prediction, out of the statistics) when the calendar evening has no moonset.
- b391d2d Curvigram: paste latitude and skyline option from the own site while visiting (LocationService.OwnSite,
  OwnHorizon), with a note naming it.
- e4c5d69 Sightline panel recomputes when the site changes (AstronomyService.Changed, removed on close).

Checks (filed in TESTS-DEFERRED Tier 1 / Tier 2 by the main session):
- Core: CentralWindows on an eclipse whose window has the Sun up only off-centre (or up at both ends, down between) gives
  the Sun-up stretch(es) with sunrise/sunset edges; windows of ordinary cases unchanged.
- Core: Constrain with a Timed AfterSunset record of 17.3 h (2010 Dec 21 lunar U1, 60° N 25° E) contains the nominal ΔT.
- Core: GoalYear.ComputeMonth with a calendar at 68° N gives a null NAN (never NaN) on evenings without a moonset.
- App: visit a guest place, open Tools > Curvigram: latitude = own site's, note and skyline option name the own site.
- App: open the Sightline panel at a guest place, tap the top-bar guest label: δ and matches change to the own site.

## Round 14 merged (2026-12-11 night)
3514857 TESTS-DEFERRED triaged into tiers 0–4 (569 checks kept; 14 duplicates folded, 36 marked superseded);
c71a646 six review-doubt fixes (eclipse Sun-up windows, BisectSeconds edges, NearestRiseSet, curvigram own site while
visiting, Sightline refresh, Goal-Year NAN missing not NaN). 1.17.0 on the phone predates c71a646.
Holding new features until the Fri 2026-12-11 15:00 PT reset. Next: TESTS-DEFERRED tier 0, then tier 1 (write the
Core unit tests, fix the stale ones), then tiers 2–3; then a 1.17.x/1.18.0 GitHub release built without -Measure.

## Checks started (2026-12-11 01:00 PT, owner: "Start the checks"; then "keep working without waiting, save questions")
Owner is asleep: questions go to the owner-questions list with defaults; no turn ends on a question. Five Opus agents:
Tier 0 data safety (headless), Tier 1 unit tests in four groups (Babylonian; eclipses/ΔT/time; archaeo/curvigram/
zenith; sky/stars/deep time incl. the full-suite baseline). Next: merge each, full suite, then Tier 2 in the Windows
app (owner away, so windows are allowed) and Tier 3 on the phone, then a GitHub release if everything passes.
Owner request (2026-12-11, 01:10 PT): North American medicine wheels, Sheep Eater (Tukudeka) people and ancestors.
Opus agent started: research note + "Medicine wheels" card (published cairn alignments, real horizon, solstice and
Eddy's heliacal stars by epoch, critiques), published sources and tribal-authored sources only, no invented lore.

## Tier 0 checks (2026-12-11)
No app window opened. Inputs downloaded to the session scratchpad (t0/dl), console harness in t0/harness (compiles the
app's real SkySettings.cs and LocationService.cs against an in-memory Preferences stub; perf.log writer copied).
Done and passed:
- Data pipeline on fresh downloads, all byte-identical (git diff empty): `build_tycho.py` (tycho2.bin);
  `add_radial_velocities.py` twice (identical to each other; alone it moves its note and Sirius/61 Cyg rv, which
  `apply_binary_motions.py` then restores); `apply_binary_motions.py` twice (stars.csv and binary_motions.csv);
  `add_variable_stars.py` twice; `build_mulapin.py`; all 371 HIP numbers in mulapin.json are in stars.csv.
- Save files: field log CSV header/1010/10 (MeasurementSaveCompatTests), instruments without fieldStopMm, stand-in
  zones LMT/LAT/UTC+03:00 and their saved id (InstrumentSaveCompatTests), WriteCoefficients writes the worktree it
  runs in (DeepTimeRepoTests). Harness, 54 checks: SkyOptions saved by 1.6-era, 1.10.1, 1.14.0 (seeded and own
  instruments) and 1.17.0 load with every old value, new keys at defaults, no writes on load, round trip; read-only
  fov* keys ignored; emptied instrument list stays empty; unreadable JSON falls back without overwriting;
  LocationService guest visit (same object back, horizon back, no preference writes, Set ends it, second visit keeps
  home, restart restores the saved site); perf.log append-only, one launch header per launch, stops just past 5 MB.
- Credits: every Tier 0 credit present and checked against the scripts (CreditsTests).
Failed and fixed: ff7344d Settings said 127 Hipparcos-Gaia stars, binary_motions.csv has 128 (since the Mira change);
Gaia acknowledgement given in ESA's full wording. Test ties the count to the CSV (DECISIONS 2026-12-11).
Rebuild, run later (2026-12-11, CfA VizieR back): `build_sky_data.py`, `extend_stars.py`, `build_tycho.py`, `add_radial_velocities.py`,
in that order with `apply_binary_motions.py` and `add_variable_stars.py` after, on fresh hip2/hip_noastro/bsc downloads: git diff empty
(stars.csv, tycho2.bin, binary_motions.csv all byte-identical; deepsky.csv not rebuilt, no OpenNGC files). The extend_stars rv_kms line passed too.
Needs app: the remaining Tier 0 lines (UI, network log, phone perf.log, survey photo cache), each marked in TESTS-DEFERRED.

## Tier 1 tests: archaeo, curvigram, zenith (2026-12-11)
Subagent; TESTS-DEFERRED Tier 1 sections Archaeo/Heliacal/LunarExtremes/Measurements/JPL, Curvigram, Instrument,
Showpieces/FindDarkWindow/Tonight, ZenithPassages and Gnomon. Lines with a passing test are deleted from those sections.
- Tests added: InstrumentTests (all; the Instrument section is done). ZenithGnomonTests (all 8 lines: Teotihuacan
  2025, 14.70° N 2023–26 (Apr→Aug is 105 or 106 d: 13 Aug in 2023), Syene −239 (−0.3685°), Lima, horizon calendar
  (opposite-azimuth sunsets 2–3 d from the nadir days), Calendrical, Gnomon.Tip/equinox line, Seasons).
  CurvigramTests (all 5 lines: RugglesRSC p 1/2001, peaks −30.03° 10.68σ / −17.01° 1.11σ vs skyscapeR −30.11/−17.00;
  paste parsing incl. decimal commas and bad rows; field-log CSV round trip; target lines 2026/2500 BCE).
  ShowpiecesTests (all 9 lines; 78° N is not polar night by the −12° rule (noon Sun −11.4°), so 80° N tests the
  24 h branch: DECISIONS "Telescope targets"; the card's "does not rise in the dark" text left as [Tier 2]).
  ArchaeoAuditTests.cs, a new file so the re-pinning agent's edits to ArchaeoTests/StandstillHeliacalTests/
  HeliacalVisibilityTests cannot conflict: classes ArchaeoAuditTests (refraction both ways, pressure, engine
  refraction below −1°, rise azimuths, engine sunrise/moonrise against Sightline limbs, lunar/solar/star matches,
  751 hPa, TimeMidpoints 2026/2000/3000 BCE), LunarExtremesTests (March 2025), HeliacalArcusVisionisTests (Memphis
  2000 BCE AV default/9/10/11 and the 1° variant, 2770 BCE, 3000 BCE, Alexandria 139 CE, method text). Existing
  ArchaeoTests, HorizonProfileTests, MeasurementTests, StandstillHeliacalTests, HeliacalVisibilityTests,
  MeasurementSaveCompatTests, SkyEngineJplTests rerun: all pass unchanged (Sirius 18 Jul 2000 BCE).
- Failures found: no code bugs. Two expectations were wrong and are recorded in DECISIONS: 78° N is not polar night
  by the −12° rule (test uses 80° N); engine refraction below −1° is 1.44′ (not ≤ 1.2′) under RefractionForTrue at
  −2.5° (test pins 0.50′ and 1.44′).
- Lines left in my sections: sky.js refraction() vs the engine [Tier 2] (JavaScript); the Telescope targets card's
  "does not rise in the dark" text [Tier 2]. Curvigram, Instrument, ZenithPassages and Gnomon sections are empty.


## Medicine wheels (2026-12-11)
Branch worktree-agent-a3d67560a328af32e (from feat/make-functional 8272ddc). Owner asked what the app offers for Indigenous
North American sky knowledge (Sheep Eaters / Tukudeka, medicine wheels). Main user Dr. Ivy Merriot's own research is the
Bighorn wheel (MSU PhD 2014): a core source. Details: DECISIONS.md top entry; notes docs/research/medicine-wheels.md; checks
TESTS-DEFERRED.md Tier 2 "Medicine wheels". Scratch (session scratchpad): `mw/` downloads, `mwtools/` PDF renderer.
- Done: research note (Eddy 1974 read in full; Bighorn dating, management, critiques, Merriot 2014 abstract and 2019 press,
  Tukudeka documented history vs published tradition vs speculation, Stellarium Lakota withdrawn). Core `Sky/MedicineWheels.cs`
  + `Sky/MedicineWheelData.cs`; 8 tests in `MedicineWheelTests.cs` pass. Card `MedicineWheelsCard.razor` (one line after the
  Zenith card): lines at any epoch, published/level/terrain horizon, heliacal risings, epoch scan with Eddy's dating, pole and
  zenith stars, look-elsewhere list, copy to Curvigram. Both compile checks pass. No Places presets added.
- Left: (Merriot 2014 full text: DONE, see "Merriot 2014 in the medicine-wheel card"); Robinson 1980, Schaefer 1986, Haack 1987, Vogt 1993, Liebmann 2002, Eddy 1977 and Kehoe & Kehoe
  1979 unread; Moose Mountain etc. not in the data; in-app checks (Tier 2); Android compile; merge.
- Owner questions for Dr. Merriot (defaults applied, all reversible):
  (a) Eddy's dating is not reproduced (Sun 6.9° below Aldebaran's line at the 1972 solstice here, "about 9°" in Eddy; 11° at
      about 1190 CE, not 1700). Does she know how Eddy got 9°, or a later correction? Default: show both, ours computed.
      → PARTLY ANSWERED: Fries 1980 got A.D. 1270 after refraction; she dates the last alignment 1100 ± 100 (pp. 118, 23).
  (b) Her stone/spoke azimuths, the distant sighting stone (WyoFile 2019: ~4 miles, solstice sunrise ~3200 BCE) and which
      stones she pairs with which pole stars: may we add them, with page numbers from the dissertation? Default: not added.
      → DONE 2026-12-11 (dissertation read): her numbers are in the "Merriot 2014" data set; no stone/spoke azimuth table
      exists in it; pole-star pairing asked again as Merriot question (5).
  (c) Robinson's F–D azimuth: we derived 142.9° from Eddy's cairn positions with no horizon altitude. Default: shown, flagged.
  (d) Eddy's 11° arcus visionis for Aldebaran (after Lockyer) as the default, rather than the app's magnitude rule (12.5°).
  (e) Should the card name the nations (Crow, Eastern Shoshone, Northern Arapaho, Northern Cheyenne, Lakota and others) as it
      does, and is the "About these sites" wording right? Default: as written; nothing from oral traditions is reproduced.
  (f) Add Moose Mountain / Majorville / Fort Smith only if she can point to published azimuths and public positions. Default: no.
Medicine wheels merged (7fd044c; 8 tests pass). Dr. Ivy Merriot's 2014 MSU dissertation (the main user's own Bighorn
research; owner OK'd looking it up) could not be read: scholarworks.montana.edu dropped every connection on
2026-12-11 01:00–01:30 PT (WebFetch and curl). Retry later:
https://scholarworks.montana.edu/server/api/core/bitstreams/506070f3-ea3d-4c10-a66a-c2e23fec3327/content
(also .../2898a082-9f2f-45cd-a184-1980dc068ac0/content); then add her measurements to MedicineWheelData with page
citations. Or ask the owner for a copy. → DONE: the owner supplied the PDF (2026-12-11); see the Merriot 2014 section above.


## Merriot 2014 in the medicine-wheel card (2026-12-11)
Branch worktree-agent-a36e8c6c2f635dccb (ff from feat/make-functional 0700078; not merged, not pushed). Source: Dr.
Merriot's dissertation PDF (owner download; session scratchpad `merriot/`). Printed page = PDF page − 11. Facts with page
cites only. DECISIONS 2026-12-11 "Merriot 2014 in the medicine-wheel card"; notes docs/research/medicine-wheels.md §1.6.
- Done: read in full (ch. 1–7, notes, Tables 6.1/6.2, Images 5.3/5.4/6.1/6.2/6.6/6.7). Core `Sky/Merriot2014.cs` (her data
  + engine comparisons), `MedicineWheelData.BighornMerriot` (Robinson's targets on Eddy's lines, her latitude), Pleiades and
  Spica targets. Card: data selector Eddy 1974 / Merriot 2014 / Both + `MedicineWheelMerriot.razor`. 15 tests in
  `MerriotDataTests.cs` + 8 Eddy tests pass; full suite and Windows compile pass. Checked in the Windows app (hidden
  desktop, port 9421): Merriot and Both render, heliacal and fit buttons work, no errors; prefs restored (SHA-256 same).
- Left: Android compile; merge; her answers below. Not done (no data): 28-spoke vs lunar-mansion test (no spoke azimuths);
  outlier lines (no azimuths); her northern-horizon numbers (unpublished).
- Questions for Dr. Merriot (defaults applied; everything shows her printed value beside ours):
  (1) Table 6.1, AD 4000: printed +0°52.5′ above the N horizon; the engine has −0°52.6′. A dropped minus? AD 6000: printed
      −8°03.5′, engine −8°30′. Default: both shown.
  (2) Table 6.1 "Zenith above the Wheel" runs 1.0°–1.8° below Capella's upper-culmination altitude in every row (e.g. AD
      2000: 87°35.5′ vs 88°49.6′). How was it read (Starry Night at a set time?) Default: both shown; her conclusions
      (nearest the zenith about AD 3800; within ~2° AD 500–4500) agree with the engine.
      Main session check (2026-12-11): not latitude (her rows are low on both sides of the zenith; no single latitude fits)
      and not her star places (her lower-culmination column matches to 0.05°); the offset is near-constant (1.00–1.28°,
      1.78/1.84° at AD 6000/500), which fits a constant subtracted term better than off-meridian timing. A horizon dip
      applied with the wrong sign fits: dip for ~1,700 m above the Bighorn Basin = 1.21° (refracted), for the full 2,940 m
      = 1.59°/1.74°. Ask: which program, and was an elevation / local-horizon setting on?
  (3) Capella's ecliptic latitude: 22.53° (p. 133) vs 22.86° (J2000) here. Source or epoch of hers?
  (4) Robinson's F–A Pleiades: on Eddy's F–A azimuth (065°) the Pleiades miss by 4.3° at AD 1100, while E–B Aldebaran,
      F–B Spica, F–O Sirius, F–D Fomalhaut fit within 0.6° (best epoch AD 1075). Did Robinson (1986) or she use another
      azimuth for F–A, or a different star of the cluster? May we add Robinson's printed azimuths if she has the paper?
  (5) Image 6.7: which cairn does each star belong to? With Deneb on E (p. 148) and the sky mirrored, Polaris lands 7° from
      C and Vega 10° from F; the others between cairns. Default: shown as our reading, labelled.
  (6) Her northern-horizon measurements (2011, p. 131) and the outlier alignment of 21 Sep 2009 (note 144): any numbers
      (azimuths, altitudes) we may add with a citation? The card shows the terrain-model dip meanwhile.
  (7) Spoke azimuths: does she have a table (WAS 1958 map or her survey) so the 28-segment / lunar-mansion comparison can be
      computed? Default: not computed.
  (8) Precession: she uses 24,000 years (Vedic) and a day per 66.6 years; the engine (Vondrák 2011) gives 25,774 years and a
      day per 70.6 years. Default: both shown; the engine's model runs all computations.
  (9) "Sweet spot": the rising-point shift grows steadily with latitude in the engine (larger at 60° than at 45°). Does she
      mean a balance with other factors (the zenith star; fewer stars rising further north)? Default: numbers shown.
Earlier "Medicine wheels (2026-12-11)" questions answered by the dissertation: (a) partly: Fries 1980 (A.D. 1270, refraction)
and her A.D. 1100 ± 100 side with the engine's ~1190, not Eddy's 1700 (how Eddy got 9° is still open); (b) done: her data are
in (she published no stone/spoke azimuths; the ~4-mile sighting stone of the 2019 talk is not in the dissertation); (c) still
open (her Image 5.4 shows Robinson's F–D Fomalhaut, no azimuth; ours fits Fomalhaut within 0.6° at 1100).


## Tier 1 tests: eclipses, ΔT, time (2026-12-11)
Agent branch worktree-agent-a315ab93bb35cb11d (from feat/make-functional 8272ddc). Files: DeltaTTests.cs, new
DateReliabilityTests.cs, new HistoricalEclipsesTests.cs, new EclipseRecordTests.cs, TimeSystemsTests.cs.
Existing DeltaTTests and TimeSystemsTests pass unchanged (62): nothing there is pinned to an ancient UT date.
- DeltaTTests (+20, 82 pass): Huber_extrapolation_error_matches_NASA_table_3, Huber_extrapolation_error_is_zero_inside_the_
  calibration_span_and_grows_outside, Cautious_sigma_is_the_models_inside_the_observations_and_never_smaller_outside,
  Cautious_sigma_values_by_year, Lunar_term_has_the_refitted_values, Lunar_term_is_zero_from_755_and_joins_smoothly,
  Seconds_is_the_published_value_plus_the_lunar_term, TT_to_UT_inversion_converges_across_755_and_at_3000_BCE,
  Published_SMH_values_are_the_authors, Published_EM_values_are_the_Canons_polynomials,
  A_shift_raises_Seconds_in_its_scope_only_and_nests, LunarCrescent_Find_keeps_a_callers_shift. No failures in code.
- DateReliabilityTests (new, 30 pass): Levels_by_year, The_caution_starts_once_on_each_side (1132 BCE, 2650 CE),
  An_instant_is_rated_by_the_calendar_year_shown, Edges_of_the_fit_quote_the_eras_accuracy, Rotation_and_Moon_follow_sigma,
  Years_print_as_BCE_and_numbers_are_invariant_under_a_comma_culture, Half_a_day_or_more_gives_no_time_of_day_and_no_rotation,
  No_Pluto_caveat_while_it_is_null, Ok_dates_have_no_badge_or_message_but_details, Not_a_number_does_not_throw, Span_text.
  No failures in code. TESTS-DEFERRED "DeltaT and DateReliability": all lines done.
- HistoricalEclipsesTests (new, 49 pass, 12 s): Babylon_136_BCE_is_total_with_one_central_window,
  Nineveh_763_BCE_is_a_deep_partial_with_totality_further_out, Central_windows_of_the_validation_table,
  Carbondale_2017_is_total_for_2_min_42_s, Ugarit_1223_BCE_needs_one_to_two_sigma_for_totality,
  Turning_the_site_equals_shifting_the_engines_DeltaT, Variants_are_nominal_plus_n_sigma_and_the_site_turns_west,
  Magnitude_and_obscuration, The_Sun_setting_during_the_eclipse, An_eclipse_wholly_at_night_is_found_but_not_seen,
  A_window_clipped_by_sunrise_keeps_its_Sun_up_stretch (round-14 off-centre case, Rome 350 BCE),
  A_horizon_edge_has_the_Sun_on_the_horizon, A_path_under_10_km_wide_still_gives_a_window (2013 hybrid),
  Babylon_721_BCE_lunar_eclipse, New_York_2025_lunar_eclipse, A_lunar_eclipse_in_progress_at_moonrise,
  The_Moons_altitude_at_maximum_matches_a_real_DeltaT_shift, Find_is_sorted_bounded_cancellable_and_reports_progress,
  Find_runs_clean_at_odd_places_and_epochs (20 years each, not a century), Refit_regression_against_SMH_2016_printed_sites
  (all 14 within 2 s), Central_path_limits_reproduce_the_windows,
  Central_path_of_a_partial_eclipse_is_empty_and_crossing_180_is_continuous.
  Re-pinned (moved by the 0.42 s/cy² lunar term, which postdates the round-4 numbers): 136 BCE maximum 08:26 → 08:25
  sundial; Nineveh 0.983 → 0.986 and "2.3σ" → "1.9σ"; 721 BCE U1/U4 19:47/23:33 → 19:45/23:32 LMT; Ugarit's window at
  +1.06σ…+1.82σ (was +1.2…+2.0σ). Bug fixed: d0b6da6 summary "Sun -0° up" (negative zero).
- EclipseRecordTests (new, 37 pass, 13 s): Total_not_central_and_magnitude_for_136_BCE, Timed_statements_for_136_BCE,
  Range_width_follows_the_allowance, Sun_altitude_and_magnitude_at_sunrise_for_136_BCE,
  A_timed_range_agrees_with_the_engine_under_a_real_DeltaT_shift, Two_sites_of_1133_intersect,
  Intersect_keeps_open_ends_only_where_they_survive, The_Sun_rose_or_set_eclipsed, The_Moon_rose_or_set_eclipsed,
  A_penumbral_eclipse_counts_from_P1_to_P4, Lunar_U1_after_sunset_moves_an_hour_of_DeltaT_per_hour,
  A_contact_the_eclipse_lacks_and_kinds_that_do_not_apply_give_no_range, Cancelling_a_sweep_throws, SMH_table_S4_timings,
  A_long_count_after_sunset_contains_the_nominal_DeltaT (round 14), Dip_of_the_horizon,
  Chinese_double_hours_ke_and_watches, Typed_place_clock_ids. No code failures; four expectations corrected
  (DECISIONS 2026-12-11 "Tier 1 tests for eclipses, ΔT and time").
Lines left in my sections: two card-only lines marked [Tier 2] (largest phase seen row, bracketed altitudes); lunar
magnitude at rising/setting (needs SMH table S14's ΔT values); CentralWindows up-down-up (no case found).
Done: both compile checks pass; DeltaT, DateReliability, HistoricalEclipses, EclipseRecord and TimeSystems tests 217/217.

## Tier 1 tests: sky, stars, deep time (2026-12-11)
Agent worktree branch worktree-agent-adda4925f980812cb (from feat/make-functional 78decf4). Sections of TESTS-DEFERRED
Tier 1: re-running the suite, Pluto, precession/LongTermFit, SkyCatalog/FaintStars/tycho2.bin, SkyScene/SkyQuality,
StarMotion/StarProjector.
- Baseline (`dotnet test AstroTool.Core.Tests`, 32 s wall incl. build, 8 s of tests): 298 tests, 297 pass, 1 fails:
  `SkySceneTests.Catalog_has_the_naked_eye_sky_brightest_first` (asserted 9,000-10,000 stars; the list has 41,205).
  Nothing pinned to pre-755 CE UT dates failed under the ΔT lunar term or the DE441 refit.
- Fixed: that test now pins 41,205 rows and 9,901 bright (DECISIONS said 9,904: the file has 9,901 rows with V < 6.6, counted
  independently too; noted in DECISIONS 2026-12-11 "Tier 1 tests: what the expectations got wrong").
- After: 408 tests, all pass (10 s of tests); both compile checks clean. Also under ASTROTOOL_DELTAT=EspenakMeeus:
  AncientSkyJplTests pass (Moon 0.11'). No code bug found in these areas; every failure was an expectation (below).
- Tests added (new files SkyCatalogTests, FaintStarsTests, StarMotionTests; the rest in existing files):
  - SkyCatalogTests: 41,205 rows brightest first/unique/V<8/names only V<6.6; BrightStars = first 9,901 rows (same
    records); two threads; every row equals a plain CSV reader's (records compared); row parser 14/15/16 cells, quoted
    or not (new SkyCatalog.ParseStarRow); catalogue head+rest = whole at 2026, 1 CE, 3000 BCE, names, deep list;
    ξ UMa, ξ Sco, Grafias once; γ¹ Vel ids/PackTycho/search; HD 108250, TYC 8745-250-1; no two stars within 3",
    Mizar 14.4", γ Vel 41"; RVs (23,521 with one); α Cen, Sirius, Procyon, 61 Cyg motions; Castor/Porrima 4.22'/5.70';
    Mira and χ Cyg var column; R Leo name and search.
  - FaintStarsTests: tycho2.bin read as sky.js reads it (9,537 tiles, 314,246 stars, 3,295,792 bytes); V 6.60-10.00,
    brightest first per tile; nothing twice with stars.csv (TYC id or within 3" of an as-bright star; 1 Cam B kept);
    TYC 1-13-1 and 4745-785-1 spot values through FaintStars.Remember; TryParse and Remember edge cases.
  - StarMotionTests: SOFA iauStarpv+iauStarpm port (reproduces t_sofa starpm to 1e-12 rad); Propagate vs SOFA for
    α Cen, 61 Cyg, Groombridge 1830 at -5,000/-12,000 y; RV no-ops, sign, tiny parallax; α Cen pair and 24.0' RV shift;
    closest approach 0.967 pc at 27,955 y; Sirius 1.62', Canopus 0.17"; 61 Cyg pair; all 138 rows of
    binary_motions.csv (70 Oph 15.6', η Cas, Sirius, Procyon); StarProjector.Altitude = Project().AltDeg.
  - SkySceneTests: extinction table (92 entries), Bortle edges, EpochYear/TrueOfDate at J2000, TrueOfDate at 2026.9 =
    precession x nutation (pole 7.8", equinox 8.6"), star place = engine's to 0.1", frame carries it.
  - PlutoDeepTimeTests: 4190 CE row at 5e-5 AU; one-day prediction across the series end (2e-8 AU), start (1e-7, in
    the ready check after its crawl) and 16 inner edges (<2e-5); HelioState = HelioVector, velocity vs positions;
    Bary - Bary(Sun) = Helio; raw engine stock; two threads in the crawl; speed (opt-in 15 µs). SystemSceneTests
    crawl test moved beyond the series' end. DeepTimeDiagnostics.ReportPluto (0.0036' worst, every era).
  - PrecessionTests: SiderealAdvance vs IAU 2006 (0.0013") and vs direct integration (1e-6"); engine EQJ->EQD =
    Vondrák x nutation (3000/5000 BCE, 2026.9) and transpose; IAU 2006 switch (pole 30"/217"/0.003", obliquity,
    sidereal time) and back; star at the sidereal time on the meridian.
  - DeepTimeAccuracyTests: ephemeris and of-date limits tightened; coefficient sizes per basis; continuity at the 8
    edges and 16 blend limits; giants beyond the span within 20° of raw (1.2-13°); Sun/Moon bounded at 20,000 BCE;
    LongTermFitMismatchTests (own non-parallel collection) throws. AncientSkyJplTests: observer at Horizons' UT,
    limits tightened, plus a same-path check.
- Expectations corrected (DECISIONS 2026-12-11): bright count 9,901; α Cen 16.47"; 61 Cyg drifts 1.2"/2.0"
  (limit 2.5"); Groombridge vs SOFA 3.03" (3.1"); binary_motions.csv to 0.01'; Pluto velocity 1.1e-8 AU/day
  (Sun's velocity lacks the correction's rate; 3e-8); Pluto speed in Debug ~40 µs (opt-in 15 µs).
- Lines left in my TESTS-DEFERRED sections (9): Normal Stars/close-approach re-pins (no such tests yet; NormalStars
  group); raw Pluto bit-for-bit against the previous build; FrameBenchmark SUPERSEDED line; Pluto 15 µs on an idle PC;
  SkyScene frame speed vs the old build; tycho2.bin HIP numbers and 1,000-star unpacking against VizieR (need the
  download); binary_motions vs commit ba541a1; Node gridbench.
- Other groups: none of their tests failed in the baseline or after.
Tier 1 merged 2026-12-11 (archaeo c6f5142, eclipses/ΔT 218374d, sky/deep time aa69480): full suite 668/668 pass.
Babylonian test group still running. Tier 2 split in two sequential halves because every Windows instance shares the
owner's preferences.dat (%LOCALAPPDATA%\User Name\com.squidpony.astrotool\Settings): each QA agent backs it up first and
restores it (hash-checked) at the end. Half A (sky view, layers, settings) running; half B (Tools cards) after it.

## Tier 1 tests: Babylonian group (2026-12-11)
Subagent, worktree branch off feat/make-functional. TESTS-DEFERRED Tier 1 sections: Babylonian calendar/zodiac/phenomena/
Goal-Year/Saros, LunarCrescent, MulApin, NormalStars/CloseApproaches, and the GoalYear NAN line of round 14. Fixtures
from the old harnesses (session scratchpad bab/gy9/gym10/lc/mul12/ns/saros11) go in AstroTool.Core.Tests/Fixtures/babylonian.
- Tests added (all pass): BabylonianCalendarTests (12: P&D labels all 8,670 months; Schoch day 1 on every 6th SE year,
  2,164 → same day 94 %, never ±3; DateOf 250 random instants 94 %; sunset boundary; known dates; YearInfo; before
  626 BCE; across 626 BCE; MonthLunation and BabylonianDate.Lunation; Spica in the zodiac; offset and wrap).
  PlanetPhenomenaTests (8: NAOJ oppositions/conjunctions ± 5 min and longitude stations ± 10 min of the harness;
  Saturn Γ SE 126 = 21 XII, Venus Γ SE 192 = 20 I; outer-planet order ×3; Mercury "not seen" rows; ΔT σ at −300 and
  −1500, 7 years each). HeliacalVisibilityTests (existing) pass after the OneTwilight refactor.
  GoalYearTests (25 incl. theories: PredictMonth rules; ParseSexagesimal; FindNormalStar; Moon(194) months, sums,
  I SE 176 source, eclipses and recurrences, HorizonTime, DateOfEclipse; CompareText on LBAT 1285 (sums ± 0.03 UŠ,
  Lunar Six same day 43/57, eclipse day Δ 1, 1, 0), NA as NAN, round trip of SE 176; ComputeMonth at 68° N; phenomena
  and passage modes against Gray per planet (sampled); Stats SE 100–104; the 17 Mar 136 BCE month's days).
  SarosSchemeTests (11 incl. theories: offsets; BB&S table 1 910/912 cells, 901 dates; Early −746…−255 in four spans,
  the 10 missed eclipses by date, 4 seen; Canon = Steele table 3 by lunation, −412 Aug 28 the one midnight date; c. −250
  rows 31/38, nothing seen missed −278…−195; SolarFrom ×3).
  LunarCrescentTests (29 incl. theories: Yallop/Odeh limits, rule limits, TN 69 table 4 ×8 with Odeh V, Babylon
  1990–2019 run (371 lunations, every rule has a first evening, Schaefer vs Yallop 347/23/1), Schaefer k/age/skyline,
  ΔT variants and the 2001 BCE (0, −1) month, month starts and names 568/567 BCE, 13th month, 29/30 rule, Lunar Six
  22 Apr 568, VAT 4956, centres, skylines, refraction, ΔT spread, sums and days, GN 10767, eye height, dip, high and
  southern latitudes, cancel and progress).
  MulApinTests (5: ideal days and Wrap; 1000 BCE table RMS 21.8/20.8/6.6 n 31; scan best free 625 BCE 31.5° 6.5 d,
  fixed at the edge, progress and cancel; ziqpu hour angles; RisingDay vs Heliacal.Find within 1 d, worst 0.96).
  CloseApproachesTests (26 incl. theories: list, cubit, S&H star places, Jones's Mars–Spica, all twelve Gonzalez
  cases with contact times ± 3 min and the −123 Saturn miss, Regulus night views, ΔT variants, cancel/progress,
  Moon × 32 stars, Mars loops 1-or-3, turning points ×2, topocentric, modes, degenerate requests and polar sites).
- Failures found and fixed (own "Fix:" commits): (1) LunarCrescent.Evaluate stopped before every rule had passed
  (Lag48 had no first evening 2007 Sep 13 at Babylon). (2) CloseApproaches.Find dropped both passages of a planet
  turning within ~20″ of a star when the coarse scan crossed but the full function did not near that bracket.
  Checks corrected (code right): PredictMonth na 8;40 → 6;40; Mars phenomena mode ±1 under sampling; 31-day months by
  Lag48 not Odeh; S&H places 0.07°; Moon passages with no offset limit; ΔT variant +22 s parallax; topocentric
  Jupiter minutes not 1 s. All in DECISIONS "Tier 1 tests, Babylonian group".
- Lines left in my sections: two MUL.APIN card checks marked [Tier 2] (scan display and "Use"; ziqpu tooltips).
- Final: both compile checks pass; the 7 classes (116 tests) and HeliacalVisibilityTests (7) pass, 45 s in Debug.

## Tier 2 app checks: sky view (2026-12-11)
Done (branch worktree-agent-af9ffa4718138fbae, Windows app on a hidden desktop, CDP on port 9361; phone widths by
emulation at 360/411 px). Owner's preferences.dat backed up first and **restored at the end: SHA-256
6eccdd6fe1fa81d67dd2bc7b61e9a9447e34bad1ff53ac62f3ff1dc71016007e matches the original**. The app also left its own
`Cache/survey` folder (about 0.5 MB of photos I opened); terrarium untouched.
- Passed: 98 lines deleted outright; 38 more rewritten to the part still open (most partly passed), across Tier 0
  [needs app] and the Tier 2 sky-view sections in scope. Included three
  cold starts (no tycho2.bin / mulapin.json fetched with default layers; old option shapes load; catalogue marks
  catalogBuild(9901) then catalogRestBuild(31304), 41,205 stars), frame-diff updates (logpoint on setFrame), moonlight
  against a hand K&S calculation, missing/broken mulapin.json (CDP Fetch), deep links, deep-time views to ±9999.
- Fixed (DECISIONS "2026-12-11 Tier 2 app checks, sky view"): survey photo of bright stars (field widened by
  magnitude; Core, tested); search by spelled-out Greek letter ("xi UMa"; Core, tested); guided tour Back / Go to /
  Close threw on read-only SkyOptions and never restored layers (TourService). Added UiActions `visit`/`returnHome`.
- Left (annotated in TESTS-DEFERRED): comparisons with previous builds (limit-8 picture, 1.6.0 stars, grid look,
  deep-sky marks, star colours); Terms link (would open the owner's browser); drawn-star counts (sky.js gives an
  index, not a count); quarter-Moon Milky Way; 0.5° grid-pixel and 20″ of-date checks; camera instrument turned 90°;
  minimised-window start; leave-before-faint-part; a ΔT-model question (BCE flag identical in both models by the
  cautious σ); live sky, camera mode and alerts moved to [Tier 3].
- Tools-card sections were not touched (next agent). End state: both compile checks pass; dotnet test 671/671.

## Tier 3 phone checks (2026-12-11)
Night run on the owner's S24 Ultra, 1.18.0 release build (lastUpdate 02:42), phone lying in landscape on the charger
(892×412 CSS px, dpr 3.5). adb input + screencaps only (release WebView not debuggable, so no CDP); the other phone
session (Foldwing) was told before and after. Record performance was on, briefly turned off for its own check, left on.
Every layer and setting touched was put back; a last cold start left the sky view as found (az 180°, alt 35°, 110°).
Card timings are tap-to-result from screenshots polled every ~0.5 s (resolution about ±0.5 s).
- Health: no crashes (crash buffer empty, no app errors in logcat); perf.log `cat`-able, append-only (byte prefix
  unchanged over 4 launches, 840 KB → 869 KB), one "==== launch" header per launch (18 → 22), device + start lines
  in each first summary; going Home wrote a summary within ~2 s, the paused view gives draws 0 (no hang).
- Cold start (4 runs, `am start -W` TotalTime 358–427 ms): mauiBuilt 100–141 < skyPageRendered 571–678 < skyInit
  14–25 ms < catalogBuild(9901) 38–41 ms + catalogSend 22–115 ms < firstFrame at 888–957 ms; catalogRestBuild(31304)
  102–121 ms done by 1.10–1.17 s. Bright list as fast as 1.7–1.10 (36–38 ms) despite the larger stars.csv.
- Frames, 110° view, Match my sky on: idle 2 draws per 10 s (12/min), idle draw 17–18 ms (low clocks); panning p50
  3.1–3.2 ms, p95 4.7–4.9, 85–93 fps; milkyway 0.17–0.22 ms; frameSend p50 5–12 ms; MUL.APIN layer on: same p50/p95,
  lines +0.15 ms. RA/Dec grid on: lines 3.0 ms against 1.3 off (+1.7 ms, target ≤ 0.3: FAILED). 1.18.1 re-run
  (grid speed-up, 05:24–05:30): panning lines 1.92–2.06 against 1.31–1.34 ms off (+0.6 ms), p50 3.8 against 3.2–3.3 ms;
  at 1 h/s still (~25 draws/s, low clocks) 5.4–5.5 against 3.7–3.8 ms (+1.7 ms). Better by about 2.8×, still open;
  60° not measured. Grid and clock restored, cold start 1.18.1 OK (firstFrame at 1.08 s), no crashes.
  Memory after the Tools runs: PSS 309 MB, managed heap 42–45 MB (gc gen0 +4612 during the Tools work).
- Tools cards (phone; PC in brackets): crescent 13 months < 0.7 s, 1300 months today 12.9 s (8 s), at 2000 BCE
  23.2 s (29 s), Lunar Six ≤ 1 s; Normal Stars Moon × 32 1 yr 1.3 s (0.1), 20 yr 4.9 s (2), Saturn × 32 500 yr
  5.9 s (3), 1104 passages; planetary phenomena 1 yr Babylon 1.2 s (46 phenomena); Goal-Year SE 100 with Moon 2.2 s; eclipses
  at a place Both 100 yr 3.2 s (2), 500 yr 12.7 s (9), progress shown; Saros scheme 700–401 BCE Both 16.4 s;
  curvigram 50 typed sightlines × 5000 runs 1.4 s (0.12); MUL.APIN epoch/latitude scan 1.3 s; zenith year scan
  < 0.7 s; medicine wheel heliacal 1.3 s, epoch scan 1000–1900/50 7.7 s (Aldebaran about 1193). No UI freeze seen.
- Bugs found (not fixed here): (1) NormalStarsCard.razor:177 "where the @_resultMover.Name stood" prints "where the
  Saturn stood" for planets (fine for the Moon); repro: Close approaches, Saturn, Babylonian zodiac on, Find passages.
  (2) HistoricalEclipsesSaros.razor:81–84: no space between "(marked below)." and the solar phase note ("…(marked
  below).Row 1 = the new moon…"); repro: Babylonian Saros scheme, Both, 700–401 BCE. (3) Grid culling target missed
  (above). Cosmetic: curvigram plot target labels overlap (Major/Minor standstill, Equinox / Mid-point Day)
  in landscape.
- Needs the owner: airplane-mode offline photos; everything with the phone held up or moved (live sky, camera mode,
  band/grid/MUL.APIN in camera, live fps); portrait/narrow-screen layouts (Saros table, zenith tables, match strip);
  clipboard paste (reads the owner's clipboard); 3-hour charger run; a -Measure APK; a low-end phone.
- Not reached: pinch-zoom checks (20°/1° idle redraw, faint stars, tycho2.bin fetch), 5-year resend, Tonight list,
  survey photos, DE441 9600 BCE redraw, eclipse statements and sketch, compare box, animation with grid of date.

## Tier 2 app checks: Tools cards (2026-12-11)
Done (branch worktree-agent-a8c8c8b07b52548a3, Windows app on a hidden desktop, CDP on port 9371; phone widths by
emulation at 360/411 px). Owner's preferences.dat backed up first and **restored at the end: SHA-256
6eccdd6fe1fa81d67dd2bc7b61e9a9447e34bad1ff53ac62f3ff1dc71016007e matches the original** (the run had switched the ΔT
model and back, added and deleted four test sightlines, set and cleared a test skyline). No terrain tiles fetched; the
owner's Stonehenge sightline untouched.
- Passed: about 98 checks deleted from the Tier 2 Tools-card sections (historical eclipses incl. records, clocks, path
  sketch and Saros scheme; ΔT refit card values; Source checks; crescent and Lunar Six; Normal Stars; planet phenomena,
  zodiac, Goal-Year planets/Moon/text comparison; Sightline panel; curvigram; MUL.APIN; zenith and gnomon; medicine
  wheels; Epoch, lunar extremes, heliacal; review-doubt curvigram line), plus two SUPERSEDED eclipse lines whose
  replacements passed. ObserverClock (LAT = LMT + EoT, fixed offset) became a Core test.
- Fixed (DECISIONS "2026-12-11 Tier 2 app checks, Tools cards"): typed places from the crescent, Normal Stars and planet
  cards were shown on the device's zone (now LMT); Normal Stars row details unreadable on a phone; dimmed rows (note-dim,
  dim) and amber rows never coloured (cell colour won); curvigram plot unreadable at 360 px, "-0" tick, clipped and
  overlapping labels; "where the Saturn stood"; Saros note missing a space; Thuban missing from the pole column (V 3.5
  limit); hyphens for minus signs in several tables; "1 sightlines".
- Left (annotated in TESTS-DEFERRED): medicine-wheel skyline and saved-skyline checks (would download 117 terrain tiles
  into the owner's cache); curvigram "Copy table" and the wheel's copy-to-curvigram round trip (the system clipboard held
  the owner's content); [Tier 3]: Goal-Year Moon run time on the phone, MUL.APIN list on the phone.
- Owner questions (defaults applied): (1) medicine-wheel pole stars now to V 4 so Thuban shows (was 3.5); say if 3.5 was
  meant. (2) Curvigram plot on a phone keeps 600 px and scrolls sideways rather than shrinking to the card; the
  alternative is a taller phone layout. (3) Saros "Your own" phase numbers cycles from the typed one as 0, one lower than
  the Early scheme's columns for the same anchor: keep, or number them like the scheme it matches?
- End state: both compile checks pass; dotnet test 790/790.

## Checks status (2026-12-11 ~04:30 PT)
Tier 0–2 runnable checks done, Tier 3 phone run done (cff9677), Tools-card half merged (341aa43): 790/790 tests pass.
TESTS-DEFERRED now holds 107 lines (T0 6, T1 17, T2 45, T3 25, T4 14), each annotated: needs the owner (camera, live
sky, portrait phone, airplane mode, clipboard, 3-hour run), an older build side by side, VizieR (down), terrain-tile
downloads into the owner's cache, or a book. Grid frame-cost fix running. Next: merge it, 1.18.1 APK, re-measure the grid
on the phone, then the GitHub release (all runnable checks passed).

## Grid frame cost (2026-12-11)
Branch worktree-agent-a4c0aec30f6d61f88 (on feat/make-functional cff9677). Only sky.js changes. Goal: RA/Dec grid on
costs ≤ 0.3 ms more of the phone's `lines` phase while panning at 110° (was +1.7 ms); PC bench ≤ ~0.06 ms.
Benches (outside the repo, session scratchpad `grid15/`): `gridbench.js` (round 5's Node bench, + live-sky case,
W/H env for landscape), `prof.js` (Node, lines phase), `geocheck.js` (old vs new paths within a tolerance, 624
views), `bench.html` + `server.js` (real Chromium canvas: old sky.js against another build, pixel comparison of 160
views at dpr 1 or 3.5, interleaved lines-phase sweeps; serve with `node server.js 9417 <wwwroot> . <stars.csv>`).
- 13d8c98: runs of each line from the screen's four bounding circles; only those points refracted and projected.
- 591c476, 8eaa71a: label places cached; lighter loops; circles packed; tag texts built once.
- Result (DECISIONS "Grid frame cost"): same on-screen segments (144 Node views) and pixels (160 views, dpr 1);
  Chromium lines phase at 110° landscape +0.28–0.34 → +0.11–0.13 ms, live clock +2.5 → +0.75. Target NOT met:
  ~50 µs of what is left is Chromium's own lineTo + stroke for ~1400 vertices. Tolerance-based thinning tried
  (within 0.1 px, verified) and dropped: no net gain.
- Left: phone re-measure (TESTS-DEFERRED Tier 3 grid line annotated). Owner question: allow ~0.3 px thinning?

## Release 1.18.1 (published 2026-12-11 05:31 PT)
GitHub release v1.18.1 (tag on f5ec983, feat/make-functional), asset AstroTool.apk, marked latest; the
releases/latest/download/AstroTool.apk link serves SHA-256 d5d9de95…a4c491d (same as the build). Notes: install steps +
what's new since 1.6.0. 1.18.1 is on the owner's phone. Grid on 1.18.1: +0.6 ms panning (was +1.7), 86–95 fps.
Left in TESTS-DEFERRED (each annotated): owner-needed checks (camera/live sky, portrait, airplane, clipboard, 3-hour
run), VizieR rebuild, terrain-tile downloads, side-by-side old build, Tier 4 sources. Owner questions: see each
section's list (defaults applied). Retry Dr. Merriot's dissertation fetch (MSU ScholarWorks was down).

## Round 16 (2026-12-11 05:40 PT, owner asleep: "keep working")
Tier 0 star rebuild byte-identical (ad5efae). Two Opus agents: (A) field data export (KML/GeoJSON/CSV via share sheet,
merge-only import, edit instruments in place; data-safety tests); (B) Egyptian decans, only from published identification
lists (else a research note and stop). Retry MSU ScholarWorks for Dr. Merriot's dissertation later.

## Field data export (2026-12-11)
Branch worktree-agent-a6b6a54c5dbe9ce6d (on feat/make-functional ad5efae), not merged. Item 17 of
docs/research/archaeoastronomy-needs.md. Details: DECISIONS "Field data export and import, instrument editing".
- Done: Core `FieldData` (KML 2.2 + GeoJSON by hand, sightline lines along the WGS84 geodesic, import parse with
  checks, merge that never deletes; duplicates = time within 1 s and azimuth within 0.0005°) and `ExportFiles`
  (writes only `astrotool-export-field-data.{kml,geojson,csv}` in the cache dir). Tools › Field log: "Export field
  data" (format, line length; share sheet on Android, saved + "Show in folder" on Windows; "Copy as text") and
  "Import sightlines from a file" (file picker or pasted text → preview → Add). Settings › Instruments: Edit / Save
  changes / Cancel in place.
- Tests: FieldDataTests (Vincenty example, azimuth on the ellipsoid, antimeridian split, KML structure/coordinates/
  ExtendedData, CDATA escaping, GeoJSON structure, export→import equality, de-DE/fr-FR/ar-SA byte-identical, bad input,
  foreign features, merge never deletes incl. 200 random logs), ExportFilesTests (only its own names, other files
  byte-identical, no temp left, bad kinds/dirs/directory squat/symlink refused), FieldDataSaveCompatTests (log after
  import and edited instruments keep the same JSON keys).
- Windows app check (port 9401, hidden desktop): exported each format and all three (files in the cache dir valid KML/
  GeoJSON/CSV; only the three files added), import of the same file = 0 new / 1 duplicate, foreign GeoJSON refused,
  a two-sightline file added 1 and skipped 1, re-import added 0; QA sightline deleted; instrument edit saved, invalid
  edit refused. Owner's preferences.dat backed up and restored: SHA-256 6eccdd6f…16007e matches; export files removed.
- Left: phone checks (TESTS-DEFERRED Tier 3 "Field data export and import").
- Owner questions (defaults applied): (1) default export = all three files, lines 5 km: right? (2) Import only adds
  sightlines; should it also offer the file's site and skyline (e.g. a colleague's site)? (3) Import KML too (its
  ExtendedData holds every value)? (4) Windows saves to the app's cache folder instead of a share sheet: want a
  "Save as…" to Documents instead?

## Egyptian decans (2026-12-11)
Branch worktree-agent-adb4400b27662a589 (ff from feat/make-functional 475ef0e); not merged, not pushed. Both compile
checks pass; `dotnet test AstroTool.Core.Tests` 800 + new decan tests pass. App not launched (rule for this round).
- Done: data/decans.json + Core Sky/Decans.Data.cs from scripts/skycultures/build_decans.py (53 decans, 21 identified
  groups, other views per author, Book of Nut dates); Core Sky/Decans.cs (risings vs Sirius, T/K/Book of Nut schemes);
  sky layer Layers › Egyptian decans (SkyOptions.EgyptDecans, off); Tools card DecansCard.razor; Settings credit;
  DecanTests.cs (+ save-compat on the real SkySettings, linked into the test project with MAUI stand-ins).
- Sources, numbers, defaults: DECISIONS.md top entry. App checks: TESTS-DEFERRED.md Tier 2 "Egyptian decans".
- Seen once in four full runs: MedicineWheelTests.Heliacal_order_is_Aldebaran_Rigel_Sirius_about_a_month_apart failed,
  then passed alone and in two more full runs. Likely cause (not fixed, not my file): SkyEngineJplTests.cs:96 calls
  AE.DefineStar(Body.Star1, …) without lock (StarSlot.Gate), racing the locked Heliacal.Find users in parallel tests.
- Left: merge; in-app checks; Android compile. Owner questions in DECISIONS (Lull vs Leitz default, Stellarium figures
  as defaults, the unsourced Pleiades note, 1830 BCE/Thebes default, CC BY 4.0 for decans.json).
Round 16 merged (fe7fe5b field data export, 6e6c73e Egyptian decans). Flaky MedicineWheel heliacal test traced to
SkyEngineJplTests redefining the shared Body.Star1 slot without StarSlot.Gate; the test now uses its own Star7 slot.
838/838 tests pass three runs in a row.

## Tier 2: decans and field data (2026-12-11)
Done (branch worktree-agent-ab7a2206a2de44085, ff from feat/make-functional 577283b; Windows app on a hidden desktop, CDP
port 9411; phone widths by emulation at 360/411 px). Owner's preferences.dat (it holds the field log too:
measurements.v1) backed up first and **restored at the end: SHA-256
6eccdd6fe1fa81d67dd2bc7b61e9a9447e34bad1ff53ac62f3ff1dc71016007e matches the original** (the run had added two QA
sightlines by import, edited the binoculars 6.5° → 7° → 6.5°, and switched the decan layer on).
- Passed, decans (all five Tier 2 lines deleted): layer off with the owner's 1.18-era settings and decans.json not
  fetched; on, at Thebes: Crux, False Cross, boat decans in Sco/Sgr, Cetus head, Hyades, Orion, Sirius; solid/fainter/
  dashed by certainty, Leitz and Belmonte views dotted with "(Leitz) ?"/"(Belmonte) ?"; ꜣ ꜥ ḫ ẖ ṯ ḳ ỉ render. Cost near
  Sgr at 60°: lines phase 0.39 → 0.46 ms, p50 1.9 → 2.0 ms. Card at the defaults matches DECISIONS to the digit (Sirius
  13 Jul 1830 BCE; ṯms n ḫntt 116.5/136.5/130/140/130; T n 17, Nut n 7); 53 rows with unidentified; tooltips; Place,
  AV offset and epoch recompute; 411/360 px tables scroll inside the card; Settings credit present.
- Passed, field data (no Tier 2 lines existed; checked as asked and noted on the Tier 3 lines): each format and all
  three saved (only the astrotool-export-field-data.* names, valid KML/GeoJSON/CSV); line length 500 m / 5 km / 50 km
  give 2 / 11 / 101 points ending at that distance; "Show in folder" appears after a save and the message names
  ...\com.squidpony.astrotool\Cache (not clicked: would open Explorer); pasted GeoJSON preview (new / already /
  foreign feature), Cancel adds nothing, Add merges, re-import adds 0 (Add disabled), empty collection refused;
  instrument Edit / Cancel (nothing saved) / Save (same place, saved) / invalid refused (stays editing); 360 px layout.
- Fixed (DECISIONS "Tier 2 app checks, decans and field data"): import preview showed hyphens for minus signs (titles
  and the file's site), and "1 already there were skipped".
- Left: "Copy as text" not pressed (clipboard held the owner's content); the three export files stay in the app's
  Cache folder (nothing deleted there by rule; the app overwrites them on the next export). Tier 3 lines annotated.
- Owner question (default kept): ꜥbwt "Rigel, or β Eri" rises with Cursa (whichever rises first); use the first-named?
- End state: both compile checks pass; dotnet test 838/838.

## 2026-12-11 09:00 PT: PC rebooted on its own
Checked after the reboot: feat/make-functional clean and equal to origin (0ef920b, version 1.19.0); no uncommitted work in
any agent worktree. Only the 1.19.0 APK build was killed (MSB4166); rebuilding. Next: install 1.19.0, cold start, release.
1.19.0 installed on the phone 2026-12-11 09:07 (cold start OK; logged in the StudioKit phone log, no messages) and
published as GitHub release v1.19.0 (latest; download link verified, SHA-256 b3d3749b…94141136). Phone sharing now
uses C:/code/StudioKit/scripts/dev/phone-log.ps1 (-As "AstroTool"), not messages to other sessions.

## Deep-time accuracy audit (2026-12-11, independent check; branch worktree-agent-a834d629613f2135f)
Goal: show whether accuracy degrades silently away from J2000, against references the fit never saw.
Checks: (1) bodies vs fresh Horizons DE441 at ~44 new instants, −9999…+9999, TT; (2) stars vs ERFA (pyerfa
starpm + ltpb) and Capella's culmination for Merriot Table 6.1; (3) precession matrix vs eraLtpb; (4) ΔT vs the
authors' SMH 2016/2020 tables; (5) scan for numerical issues growing with |t|.
Scratch (not in repo): C:\Users\rogue\AppData\Local\Temp\claude\s\987335224141\scratchpad\audit17 (venv, downloads).
Permanent: AstroTool.Core.Tests/Fixtures/audit/ (reference tables + README) and DeepTimeAuditTests.cs.
- Done: all five checks; DECISIONS "Deep-time accuracy audit (2026-12-11)" has the tables. **No bug found, engine unchanged.**
  (1) 44 new DE441 instants: every body inside its documented per-era budget (largest share 1.00, Uranus 8184 CE;
  worst absolute Jupiter 2.6′ at 9999–9501 BCE, Moon 1.7′ there, ≤ 0.5′ for all bodies 3000 BCE – 8000 CE).
  Apparent places differ from Horizons' by a pure frame rotation growing to 1.5′ (pole) / 3.2′ (equinox) at 9999 BCE:
  Horizons' long-term frame, not ours (ours = ERFA eraLtp to 1e-6″). (2) Stars vs ERFA starpm+ltpb: ≤ 0.026″; Capella's
  upper culmination for Merriot Table 6.1 = ERFA to 0.01″ in all 13 rows (her column stays 1.0–1.8° low: question
  open). (3) Nutation: 0.22″ from full 2000B, ≤ 6″ from 2000A at ±10 kyr. (4) ΔT = authors' S15 spline to 0.001 s and
  table to its rounding; only deviation the lunar term (and the known −700 table typo). (5) Precision/calendar: OK.
- Tests: DeepTimeAuditTests (8 facts and a 3-case theory), fixtures in AstroTool.Core.Tests/Fixtures/audit, scripts/audit/.
- End state: both compile checks pass; dotnet test AstroTool.Core.Tests 864/864.
- Next: merge into feat/make-functional (not done here: no push, no merge by rule).

## Deep-time accuracy audit merged (12195e9, 2026-12-11)
Independent of the fits: 44 fresh DE441 instants (all bodies within their per-era budgets; 3000 BCE–8000 CE ≤ 0.75′),
six stars vs ERFA to 0.026″, Capella's culmination for Merriot Table 6.1 vs ERFA to 0.01″ (so her 1.0–1.8° zenith
column is not explained by star places; question stays with her), precession = eraLtp to 1e-6″, ΔT = SMH S15 to 0.001 s.
No bugs. Then the Pluto speed guard failed once at 214 µs/call with the CPU at 100 % from other sessions; it now takes
the best of five batches with a 1000 µs default (the crawl it guards against was milliseconds); ASTROTOOL_BENCH=1 keeps
15 µs. 864/864 pass.

## Famous deep looks layer (2026-12-12, subagent; branch worktree-agent-ade20e75a6a2f1d84)
Goal: optional sky layer (off by default) marking where the famous deep pictures were taken (HDF, HUDF, XDF, SMACS 0723,
JADES, Pillars, EHT…), true place and size; tap → sheet with facts, "Show the picture (download, ~N MB)" (only on tap),
exact credit + licence, and the DSS survey photo of the same patch for contrast. Search finds them.
Scratch (not in repo): C:\Users\rogue\AppData\Local\Temp\claude\s\987335224141\scratchpad (meta.py fetches the publishers'
AVM metadata; web/ has the pages read).
- Plan: Core data `FamousDeepLooks.cs` (20 entries, ESA/Hubble, ESA/Webb, ESO; CC BY 4.0) → cache `DeepLookImageSource`
  (look-<hash>.jpg, own dir, host allowlist, no cross-host redirects) → service + ObjectSheet + sky.js layer + search →
  tests → Windows QA (back up preferences.dat first; restore and check SHA-256 6eccdd6f…16007e after).
- Done: data (20 entries; list and sources in docs/research/famous-deep-looks.md), cache, sheet, layer, search, settings
  credit; tests 982/982 (118 new: FamousDeepLooksTests, DeepLookImageTests, one CreditsTests line); Windows build OK.
- Windows QA (hidden desktop, port 9347; owner preferences.dat backed up, restored after, SHA-256 6eccdd6f…16007e
  verified): layer off by default; on → frames at HDF (fov 60°, 4°, 18′), GOODS-S (HUDF, XDF, JADES inside the
  Legacy Field), Pillars (Hubble 1995 inside Webb 2022), PHAT strip from M31's nucleus to the NE; tap on HDF → sheet;
  HDF picture downloaded (561,768 bytes, look-<hex>.jpg in Cache/looks, nothing else touched), credit and link hrefs
  right (not clicked); DSS comparison with the frame outlined; search finds Hubble Deep Field, HUDF, SMACS 0723,
  Pillars of Creation and centres on them; 360 px: no sideways overflow; SMACS 3.2 MB picture decoded 3920×4000;
  M87* credit "EHT Collaboration"; frame cost with 12 frames on screen ≈ the same as off (3.3 ms). Screenshots in the
  scratch dir C:\Users\rogue\AppData\Local\Temp\claude\s\987335224141\scratchpad\qa (qa1…qa14).
- Questions for the owner (defaults in place): (1) Bullet Cluster left out (licence of its Chandra/Magellan parts
  unclear) – add it from NASA/Chandra if you want it? (2) Pillars of Creation: Hubble 1995 and Webb 2022 only, not the
  2014 Hubble remake – fine? (3) The two largest pictures are 3.2 MB on mobile data (button says so) – keep full detail?
- Merged (2026-12-12, no conflicts); full suite 982/982 after the merge. Released as v1.20.0 (f8f99da; asset
  AstroTool.apk SHA-256 ad09be70c16a72ed7338c915ec339fd5bcf41ea320225b0022f5e88fa751ca14, download link verified) and
  installed on the owner's phone 13:56 (versionName 1.20.0; not launched). Next: the phone checks in TESTS-DEFERRED.md.

## Horizon cheated down, slimmer bottom bars (2026-12-16, owner request; 1.20.1 = cdbb45e, on the phone; owner: "Looks right". released 2026-12-17)
- sky.js `VIEW_CHEAT = 0.2`: off the live sky the view direction (crosshair, readout, centring) is drawn 20% of the
  canvas height below the middle, so the horizon sits ~75% down in portrait (~85% in landscape). Live sky/chart: centred.
  `gridPlanes` now uses each edge's own distance from the view point. Owner confirmed the spot.
- Bottom tabs: one 40 px row (icon beside label; 11 px labels under 380 px wide). Live-sky bar: one row in portrait.
- Checked at 411x891, 360x800 and 891x411 in the Windows build (CDP); not yet seen on the phone itself.

## Roman first images in famous deep looks (2026-12-16, owner request; merged ec0d6b6, Fable subagent)
- 6 of Roman's 7 first images (released 2026-12-07): Carina (Gum 31), Abell 3128, Fornax A, LMC bar, Milky Way core
  (28 fields, ~3°), Orion Nebula. Centre/size/PA from each JPEG's own WCS, checked against DSS2/2MASS. Beta Carinae
  (coronagraph video) left out. Licence: STScI content-use policy, public domain with credit. Notes:
  docs/research/famous-deep-looks.md, DECISIONS.md 2026-12-16. 1019 tests pass; all six pictures download (sizes match).
- Seen on screen: Roman Orion frame around M42 (Windows, phone size). Other in-app checks: TESTS-DEFERRED.md.
- Owner questions (defaults applied): 8 MB picture cap for the 6 MB Milky Way core; "Roman: X" names + search bonus only
  for prefix matches; longer layer label "Famous deep looks (Hubble, Webb, Roman…)".
- 1.20.1 released 2026-12-17 (v1.20.1 on GitHub, latest, AstroTool.apk SHA-256 28d54c4e…; branch pushed through 3f6b2a9).

## Landscape, locks, full screen (2026-12-17, owner request; c4d4449, version 1.22.0)
- Landscape phone (orientation landscape, height ≤ 540 px): tabs are a 52 px left rail, time bar one 40 px line, round
  buttons 38 px in a grid of up to two columns; heading line kept clear of them. Checked on Windows at 891x411 and 780x360.
- Live sky: one mode button (shows "Auto: held up" etc.) opens Auto / Hold up / On a table / Overhead. Locked modes stay
  whatever the pose; "table" used to mean either flat pose. Camera remembered (sensor.cameraOn). Settings: "Open the sky
  view with the live sky on" (sensor.startLive).
- Settings › Screen (Android only): turn with the phone / stay portrait (Portrait) / stay landscape (SensorLandscape);
  full screen on by default (WindowInsetsControllerCompat, swipe shows bars; re-hidden on resume and focus).
- ⛶ hides every control (nav included, via :has); a faint corner ⛶ brings them back.
- To check on the phone: no black strip on the cutout side in full-screen landscape (MainPage SafeAreaEdges.Container
  may pad the cutout; fix would be SafeAreaEdges.None + CSS insets); bars stay hidden after the search keyboard closes;
  live sky maths in both landscape sides (SensorLandscape uses 90° and 270°); mode lock and remembered camera.
- Owner confirmed (2026-12-17): "live view / only on-table / only in-air / automatic" = Hold up / On a table / Overhead /
  Auto, with Camera a separate switch.
- Research: 8 subagent surveys in the session scratchpad `survey/` (mobile, desktop/web, archaeo tools, user wishes,
  cultural/teaching, field/live/platform, landscape/locks, our inventory); a synthesis goes to docs/research/.
- Keep-awake while the live sky is on (c0978b5). APK 1.22.0 of c0978b5 built (artifacts/android); NOT installed: the
  phone was unreachable at 18:20 PT (phone-connect exit 3). Install when it is (standing permission). 1019 tests pass.
- Gap report: docs/research/feature-gaps-2026-12.md (541734d), surveys in docs/research/app-survey-2026-12/.
- Tier 1 deferred tests: a subagent works them in its own worktree branch; merge after checking its report.
- PAUSED 2026-12-17 evening (owner restarting the PC). Tier 1 subagent DONE on branch worktree-agent-a900a3a8489a82fc1
  (7 commits on top of 541734d, 1030 tests pass, no Core bugs; not merged yet). Next: check its diff, merge into
  feat/make-functional, run tests, rebuild APK, install 1.22.0 when the phone answers (phone-connect.ps1).

## Coordinator round (2026-12-17 night, after restart)
- Tier 1 merged (84252d2, 1030 tests pass); stray .pyc dropped (3c058cb). Queue: .planning/next-queue.md (ae358a0).
- Running in worktrees off ae358a0 (merge each after review): W1 sightline methods + notes, W2 time stepping,
  W3 compass trust pack, W4 calendar converters. 1.22.0 APK (c0978b5) still waits for the phone.
- Merged W1–W6 (see .planning/next-queue.md). SDK note: after the restart dotnet 10.0.301 appeared with no workloads;
  plain `dotnet build -f net10.0-android36.1` fails (wasm-tools). scripts/android/build-apk.ps1 uses SDK 10.0.100
  explicitly and works; global.json left unchanged. Isolation worktrees intermittently fail under load ("Could not read
  the repository git config"): W8 runs in a hand-made worktree .claude/worktrees/w8-gyro (branch w8-gyro-heading).
- Merged W7 survey sets (5cdef3e; ExportFiles unified on FileName(stem, ext) / Write(dir, stem, ext, text)) and
  W8 gyro heading. 1229 tests pass. Running: W9 instrument mode + north type (.claude/worktrees/w9-instrument),
  W10 mixed-source horizon (.claude/worktrees/w10-horizon).
- DATA SAFETY: the Windows QA app writes the owner's real data folder (%LOCALAPPDATA%\User Name\com.squidpony.astrotool).
  Full copy taken 2026-12-18 00:00 at C:/code/astrotool-data-backup/2026-12-18-0000 (after QA runs earlier that
  night: W5 added and removed test lines, the saved-sites migration wrote Data/sites.v1.json; old keys untouched).
  start-app.ps1 now snapshots Settings+Data before each launch; restore with scripts/qa/restore-app-data.ps1.
- Merged W9 instrument + north type (2d8ed5f) and W10 mixed-source horizons (horizon looked up at the TRUE azimuth
  in SightlinePanel after the north conversion). 1279 tests pass. IGRF-14 coefficients NOT downloaded (owner's yes
  needed): magnetic north uses a stated declination until scripts/fetch-igrf14.ps1 is run.
  Running: W11 sightline photos (.claude/worktrees/w11-photos), W12 night basics (.claude/worktrees/w12-night).
- Merged W11 photos (d216a5e), W12 night basics (b7094d8), W13 .ics export. Version 1.24.0 (8c46453); APK 1.24.0 built
  at 8c46453 (before W13). 1325 tests pass. Running: W14 Windows Tier 2 checks (.claude/worktrees/w14-qa, restores the
  owner's data from its first snapshot), W15 parapegma builder (.claude/worktrees/w15-parapegma).
- Merged W15 parapegma (3598ba8) and W16 where-visible. 1353 tests pass. Running: W14 Windows checks, W17 star names
  across cultures (.claude/worktrees/w17-names; licence-checked data only).
- Merged W17 star names across cultures. 1365 tests pass. Review of tonight's merges: docs/research/review-2026-12-18.md
  (9 findings; worst: HorizonProfile.WithBase could drop a measured survey). Running: W14 Windows checks, W18 review
  fixes (.claude/worktrees/w18-fixes), W19 export-everything backup (.claude/worktrees/w19-backup).
- Merged W14 Windows checks (9 fixes, 45 checks passed; owner data restored from snapshot 20261218-012056).
  Windows builds now report version.txt (Directory.Build.props). 1367 tests; a flaky failure shows about one run in
  three and passes on rerun (DeepLookImage timing or the shared-Preferences store tests) — find it next.
  Not checkable on the hidden QA desktop: file/photo pickers (COMException 0x80070578); need -Visible or the phone.
- Merged W19 backup/restore (06f16f6), W20 polish + flaky test fixed, W18 review fixes (ec00e21). 1418 tests pass
  (two clean runs after the flaky fix). Version 1.25.0 (b3f7549); APK building. Running: W21 field geometry
  (.claude/worktrees/w21-geometry: curvigram per-site skylines, azimuth between two GNSS points, "a few steps away").
- Merged W21 field geometry. 1432 tests pass. Running: W22 Android widget (.claude/worktrees/w22-widget), second
  review of W14–W21 (read-only). APK 1.25.0 built at b3f7549 (before W21); phone still unreachable.
- Merged W22 home-screen widgets. 1460 tests; Windows and Android compile. Second review: docs/research/review2-2026-12-18.md
  (6 findings: backup of an unreadable log is unrestorable; device-bound calibration restored onto another phone; …).
  Running: W23 fixes for it (.claude/worktrees/w23-fixes).
- Merged W24 altitude graph + ephemeris CSV (967b7ad); SkyTime ":60" text fix. 1480 tests pass. Running: W23 second-
  review fixes (.claude/worktrees/w23-fixes), W25 ΔT uncertainty as areas (.claude/worktrees/w25-areas).
- Merged W23 second-review fixes (32ca758). 1505 tests; Windows + Android compile. Running: W25 ΔT areas,
  W26 Android Auto Backup rules (device-bound calibration in its own prefs file, excluded) (.claude/worktrees/w26-abr).
- Merged W25 ΔT uncertainty as areas. 1515 tests pass. Running: W26 Android backup rules, W27 deposit bundle
  (.claude/worktrees/w27-bundle).
- Merged W27 deposit bundle (41f0b69) and W26 Android backup rules (b244807). 1537 tests; version 1.26.0 (165c5b2),
  APK built. Weekly usage limit hit mid-round; after the reset the owner asked for a more measured pace (1-2 workers).
  Running: W28 share a view (.claude/worktrees/w28-share, resumed), W29 comfort settings: text size, colour-blind
  lines, steadiness (.claude/worktrees/w29-comfort). Queue: .planning/next-queue.md (afternoon section).
- Merged W28 share a view (2c34a3c; MainActivity now SingleTask for astrotool:// links: check widget/share/photo/picker
  return on the phone) and W29 comfort settings (c1bb5b3). 1592 tests; Windows + Android compile.
  Running: third review of W22-W28 (writes docs/research/review3-2026-12-18.md), W30 meteor showers (.claude/worktrees/w30-meteors).
- Third review (d9e1d9d, docs/research/review3-2026-12-18.md): 4 findings, 2 High from W28 (a view link's paused time and
  visited place feed later phone sightlines/Sun sights; link layers get saved over hers). DO NOT RELEASE until fixed.
  Running: W31 fixes (.claude/worktrees/w31-review3), W30 meteor showers.
- Merged W30 meteor showers (a2329f5). 1607 tests. Running: W31 review3 fixes, W32 where-visible with extinction
  (.claude/worktrees/w32-extinction).
- Merged W31 review3 fixes (version 1.27.0, APK built 40.6 MB) and W32 where visible by eye (0633ec0). 1615 tests.
  Release hold lifted on code grounds; release still waits on the phone checks (phone unreachable). Running: W33
  on-target buzz (.claude/worktrees/w33-ontarget).
- Merged W33 on-target cue (649ff8f). 1630 tests; Windows + Android compile. Version 1.28.0, APK installed on the
  phone 2026-12-18 18:32 (found by port scan: mDNS silent). Next: owner's on-phone checks (TESTS-DEFERRED Tier 3),
  then release 1.28.x.
- Merged W34 qibla presets (60d95f1). 1639 tests. Running: W35 sweep-traced skyline (.claude/worktrees/w35-sweep),
  read-only scout refilling .planning/next-queue.md. 1.28.0 (before W34) is on the phone.
- Merged W35 sweep-traced skyline (0457c27) and W36 rise azimuth through the year (d288bf1). 1659 tests. Version
  1.29.0; first APK build produced nothing (machine loaded), rebuilding. Running: W37 orientation statistics.
- APK 1.29.0 installed on the phone 2026-12-18 20:05 (includes W34 qibla, W35 sweep trace, W36 azimuth year).
- Merged W37 orientation statistics (e271aa8). 1675 tests. Running: W38 passage/light-box illumination.
- PAUSED 2026-12-18 at the owner's request. W38 passage illumination stopped mid-work in .claude/worktrees/w38-passage
  (branch w38-passage; may hold uncommitted files). Resume: send the W38 agent a message to continue, or restart it
  from the queue item. Main branch e271aa8+ is clean; 1.29.0 is on the phone.
- 2026-12-21: resumed after the pause (owner: continue). W38 passage illumination resumed in its worktree.
- Merged W38 passage illumination (b51575f; Newgrange window approximate, built from a secondary summary of Ray 1989).
  1681 tests. Running: W39 Venus cycle card.
- Merged W39 Venus cycle card (b885817). 1685 tests. Running: W40 atomic-write and corruption audit.
- Merged W40 persistence audit (2bd3987; Windows preferences.dat guard checked against the real file's layout).
  1701 tests. Version 1.30.0, APK building. Running: W41 Sun/Moon on a landmark.
- Merged W41 Sun/Moon on a landmark (86f4a14). 1709 tests. 1.30.0 APK built (before W41); install in progress.
  Running: W42 old-date performance budget test.
- Merged W42 performance budget (97acabe; LongTermFit speed-up, bit-identical). 1720 tests. 1.30.0 APK built but not
  installed: phone off the network (install attempt stopped). Running: W43 field-log scale test.
- PAUSED 2026-12-21 for a fresh session: see HANDOFF at the top.
