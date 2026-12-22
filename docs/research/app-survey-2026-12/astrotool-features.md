# AstroTool feature inventory (branch feat/make-functional, HEAD 7e1bce1, v1.21.0 / released 1.20.1)

Read from the code on the branch (C:/code/astrotool), checked against PROGRESS.md, DECISIONS.md, TESTS-DEFERRED.md and
docs/research. Paths are relative to the repo. "UNSEEN" = PROGRESS/TESTS-DEFERRED says not yet checked on screen or on
the phone. App shape: .NET MAUI Blazor Hybrid; five bottom tabs (Sky, System, Tools, Events, Settings:
AstroTool/Components/Layout/NavMenu.razor). Android is the target; Windows builds and is the QA platform; iOS/MacCatalyst
folders exist but are never built or tested.

Working tree note: at the time of reading, uncommitted edits from another session add orientation lock and full screen
(AstroTool/Services/ScreenSettings.cs new, MainActivity.cs and SensorService.cs modified). Not on the branch yet.

## 1. Sky display and projections
- Full-screen canvas sky view, pan/pinch/wheel zoom, tap to select — AstroTool/wwwroot/js/sky.js, Components/Pages/Home.razor
- Stereographic projection for all normal views; gnomonic (lens) projection only in camera mode; no user choice of projection — sky.js `radial`, `setupCamera`
- "Cheated" view centre: horizon drawn ~75% down (portrait) / ~85% (landscape) off the live sky (1.20.1) — sky.js `VIEW_CHEAT`
- Buttons: whole sky, look at horizon, zoom in/out, search, layers, sightline, instrument cycle, live sky — Home.razor `sky-fabs`
- Top readout: compass direction, az/alt, field width; with crosshair on, az/alt to 0.01° and centre declination — Home.razor
- Stars: Hipparcos to V 8 (41,205 rows) with B−V colours, glow sprites, magnitude-scaled size, star-size setting — sky.js `drawStars`, AstroTool.Core/Data/stars.csv
- Fainter stars: Tycho-2 to V 10 (314,246 stars), tiled, fetched only when zoomed past V 6.6 — sky.js `loadFaint/drawFaint`, wwwroot/data/tycho2.bin (phone fetch UNSEEN)
- Zoom-dependent limiting magnitude ("atlas" behaviour) — sky.js `fovLimit`
- Deep-sky markers (OpenNGC 2,375 + Messier), drawn to star limit + 4 — sky.js `drawDeepSky`
- Sun, Moon (phase disc, true angular size, refraction squash), planets, Pluto, Galilean moons — sky.js `drawBodies`, Core/Sky/SkyEngine.cs
- Constellation lines, names, IAU boundaries (d3-celestial) — sky.js `loadConstellations`, wwwroot/data/constellations.json
- Milky Way layer from Gaia EDR3 sky map, dims with sky brightness — sky.js `drawMilkyWay`, wwwroot/data/milkyway.bin
- Daylight/twilight sky gradient (off by default) — sky.js `paintSky`
- Moonlight sky brightness (Krisciunas & Schaefer 1991) thins stars near the Moon (on by default) — sky.js `updateMoonlight`
- Atmospheric refraction toggle (Bennett, inverse below −1°) — sky.js `refraction`
- Ground (near-black) with skyline silhouette and azimuth scale — sky.js `drawGround`, `drawAzimuthScale`
- Grids: alt/az, RA/Dec J2000, RA/Dec true equinox of date (precession + nutation), labelled, culled — sky.js `drawGrid`
- Ecliptic and celestial equator of date (Vondrák 2011) — sky.js `eclipticOfDate`, `equatorOfDate`
- Sun and Moon daily paths; selected planet's track — sky.js `drawDailyPaths`, `drawTrack`
- Label collision avoidance, keeps clear of buttons/header — sky.js `queueLabel/flushLabels`, `refreshUiRects`
- "Match my sky": naked-eye limit slider (Bortle wording), altitude extinction (Schaefer), binocular/telescope reach rings — Home.razor `Panel.Seeing`, Core/Sky/SkyQuality.cs
- Opacity sliders for names/lines and skyline — Home.razor `Panel.Seeing`
- Field-of-view outlines for binoculars / telescope+eyepiece (apparent field or field stop) / camera sensor, on centre or selected object; one-tap ◎ cycling — sky.js `drawFov`, Core/Sky/Instrument.cs
- Famous deep looks layer: 26 frames (HDF, HUDF, XDF, JADES, SMACS 0723, Pillars, EHT M87*/Sgr A*, PHAT, 6 Roman first images) at true size — sky.js `drawDeepLooks`, Core/Sky/FamousDeepLooks.cs (phone checks UNSEEN)
- Idle-redraw throttle (draws only as fast as the sky moves) — sky.js `idleInterval`
- Solar system view: heliocentric ecliptic J2000, orbits, labels with leaders, scale bar, ♈ axes of J2000 and of date, apsides/nodes, Moon and Galilean orbits, true or √-compressed distances, presets (inner, to Jupiter, whole, face-on, Earth–Moon true scale, Jupiter system), follow object, turn/tilt/pan/zoom — Components/Pages/SolarSystemView.razor, wwwroot/js/system.js, Core/Sky/SystemScene.cs
- Bodies covered: Sun, Moon, 8 planets, Pluto, Galilean moons. No other moons, comets or asteroids — Core/Sky/SkyEngine.cs
- Object details sheet (tap): position (alt/az, airless alt, RA/Dec of date and J2000, constellation), rise/transit/set, phase/age/illumination, physical data, star data (spectral type, parallax, proper motion, radial velocity, variable-star GCVS type/range/period), deep-sky data, observing notes — Components/Sky/ObjectSheet.razor, Core/Sky/ObjectInfo.cs
- Search: planets, moons, proper names, Bayer/Flamsteed (spelled-out Greek too), HD, TYC, GCVS names, Messier/NGC, famous deep looks — Core/Services/AstronomyService.cs `Search`
- Deep links: /sky?select=<id>, /sky?live=1 — Home.razor

## 2. AR, sensors and camera
- Live sky (📱): view follows the phone (Android fused rotation vector, Game rate), eased every display frame in JS — Services/SensorService.cs, Home.razor `ToggleAr`
- Modes: Auto / Hold up (window) / Flat (all-sky chart turned to real north; on a table = mirrored, seen from above; held overhead = normal chart) / Camera — Home.razor `live-bar`, sky.js `mirror`, `chart`
- Auto switching by tilt (chart when flat or within ~18° of zenith) — SensorService.cs / Home.razor
- Camera mode: back camera video behind transparent canvas, gnomonic projection at the lens scale (Camera2 focal length + sensor size), pinch fine-tunes scale — Platforms/Android/CameraSupport.cs, sky.js `cameraFocalPx`
- Skyline outline drawn over the camera picture (saved horizon profile or level line) — sky.js `drawSkylineOutline`
- Match horizon: freeze outline, line real skyline up, save heading/tilt/roll corrections — Home.razor `StartMatch/FinishMatch`
- Sun-sight compass calibration (☉: Sun in crosshair, tap) — Home.razor `CalibrateOnSun`, Core/Sky/Measurements.cs `SunSightCorrection`
- Magnetic declination applied automatically (Android GeomagneticField, i.e. WMM) — SensorService.cs `Declination`
- Record sightline from the crosshair in window mode (●) into the field log — Home.razor `RecordSightline`
- Settings card: default live mode, Open live sky, corrections shown, Reset corrections — Components/Pages/SettingsPage.razor
- Status: live sky used by the owner (perf session 2026-12-09, 110–120 fps); camera mode, Match horizon, band/grid in camera, live fps on a held phone: UNSEEN (TESTS-DEFERRED Tier 3 "needs owner")

## 3. Time travel, date range and accuracy models
- Time bar: play/pause, slower/reverse, faster (1 s/s to 1 yr/s), Now, local date/clock with zone, Julian marker — Components/Sky/TimeBar.razor
- Time panel: set any date/time (BCE, years −9999…+9999), calendar Auto (Julian before 1582) / proleptic Gregorian / Julian, ±1 day/year, Tonight 21:00, ΔT shown — Components/Sky/TimeSheet.razor, DateFields.razor
- Jump to upcoming events (next 30 days) — TimeSheet.razor
- Animate a date range at a chosen rate, loop — TimeSheet.razor, AstronomyService `Range`
- Date-reliability notice (OK/Caution/Outside, ΔT σ as sky rotation and Moon motion, era accuracy table) on time bar, Time panel, Tools, Events — Core/Sky/DateReliability.cs, Components/Sky/DateNotice.razor
- Engine: vendored Astronomy Engine with DE441 long-term corrections 9999 BCE–9999 CE (Moon ≤ 2.6′, Jupiter ≤ 4.8′ at the edges; ≤ 0.5′ 3000 BCE–8000 CE) — Core/Vendor/AstronomyEngine/
- Pluto from a Chebyshev fit to DE441 (0.004′) — Vendor/AstronomyEngine/PlutoFit.cs
- Vondrák 2011 long-term precession, obliquity, sidereal time; IAU 2000B nutation — Core/Sky/Precession.cs
- ΔT models: SMH 2016/2020 (default) or Espenak–Meeus, with σ (Huber extrapolation), lunar-ephemeris term before 755 CE; selectable in Settings — Core/Sky/DeltaT.cs, SettingsPage.razor
- Rigorous 3-D star space motion (parallax, proper motion, radial velocity: Pulkovo/BSC), centre-of-mass motions for α Cen, Sirius, Procyon, Castor, Porrima, 61 Cyg + 128 Hipparcos–Gaia accelerations — Core/Sky/SkyCatalog.cs, StarMotion code, Data/stars.csv
- Mira variables drawn at GCVS maximum — Data/stars.csv (`var` column)
- Local mean time for historical dates; zone clock for modern; typed-place clocks LMT/LAT/UTC±hh:mm — Core/Sky/AstroCalendar.cs, TimeText.cs
- Independent deep-time audit test suite (DE441, ERFA, SMH) — AstroTool.Core.Tests/DeepTimeAuditTests.cs

## 4. Horizons and landscapes
- One observer site: GPS (first run on Android, sea-level height on Android 14+), 19 presets (6 cities, 13 archaeo sites incl. Stonehenge, Newgrange, Callanish, Goseck, Giza, Karnak, Nabta Playa, Chaco, Bighorn, Cahokia, Chichén Itzá, Machu Picchu, Angkor), typed coordinates + time zone — SettingsPage.razor, Core/Models/Places.cs, Services/LocationService.cs
- Session-only "visit" of a typed place from tools (amber label, ↩ own site) — LocationService `VisitAsGuest`
- Horizon profile: paste az/alt pairs (theodolite, HeyWhatsThat), flat horizon reset — SettingsPage.razor, Core/Sky/HorizonProfile.cs
- Horizon computed from terrain (AWS Terrarium DEM tiles, cached on disk): trace distance, far detail, eye height, azimuth step, refraction k, ground = site height blending; HeyWhatsThat-level accuracy (0.011° RMS) — Components/Settings/TerrainHorizonPanel.razor, Core/Sky/TerrainHorizon.cs, TerrainTiles.cs, Services/TerrainService.cs
- Skyline used by sky view, alignment lines, Sightline, crescent, eclipse statements, zenith horizon calendar, medicine wheels — various
- Show horizon as text (copy) — TerrainHorizonPanel.razor
- Only one saved site and one saved profile (single Preferences key); no site list, no map, no photo panoramas/landscapes

## 5. Archaeoastronomy aids
- Solstice, equinox, cross-quarter and major/minor lunar standstill lines on the sky (with skyline) — sky.js `drawArchaeo`, Core/Sky/Archaeo.cs `Targets`
- Crosshair with centre declination — sky.js `drawCrosshair`
- Sightline panel: azimuth ± and apparent horizon altitude ± → declination range; pressure/temperature (or site-height pressure) refraction; Sun and Moon declination by limb (upper/centre/lower, Moon parallax); matches against solar, lunar and bright-star targets at epoch; use view centre, horizon altitude here, look there, save to log — Components/Sky/SightlinePanel.razor, Core/Sky/Archaeo.cs
- Lunar extremes / standstill scanner (monthly extremes, rise/set azimuths with that night's parallax) — Components/Pages/ToolsPage.razor
- Epoch card: mean obliquity, ΔT, JD, target declinations and rise azimuths (centre/upper limb), cross-quarter and "megalithic equinox" by counting days — ToolsPage.razor
- Heliacal rising/setting of stars and planets: arcus visionis (adjustable) or Schaefer physical model with day-by-day twilight table — ToolsPage.razor, Core/Sky/Heliacal.cs, SchaeferVisibility.cs
- Lunar crescent visibility (Yallop q, Odeh V, Schaefer, lag rules, Maunder/Indian/Bruin/Fotheringham), month starts, Babylonian Lunar Six, eye-height dip — Components/Pages/LunarCrescentCard.razor, Core/Sky/LunarCrescent.cs
- Historical eclipses: search a place over ≤500 years, local circumstances at ΔT ±2σ, central ΔT windows, path sketch (SVG grid, no map), "What a record says" ΔT constraints (timed contacts in many clocks, seasonal hours, Chinese kè/shí/gēng, altitudes, magnitude at rising/setting, skyline/height), Sky › jump — Components/Pages/HistoricalEclipsesCard.razor, Core/Sky/HistoricalEclipses*.cs
- Babylonian Saros scheme (Early / Saros Canon / c. −250 / own) with actual eclipses — HistoricalEclipsesSaros.razor, HistoricalEclipses.Saros.cs
- Close approaches to Normal Stars in cubits/fingers, occultations, Moon/planet conjunctions, ΔT variants — NormalStarsCard.razor, Core/Sky/NormalStars.cs, CloseApproaches.cs
- Planetary phenomena (Greek-letter Γ Φ Θ Ψ Ω / Ξ Ω Γ Σ, stations, oppositions, conjunctions), Babylonian dates and zodiac, ΔT ± σ — PlanetPhenomenaCard.razor, Core/Sky/PlanetPhenomena.cs, BabylonianZodiac.cs
- Goal-Year texts: planet sections, Moon sections (Lunar Six, sums, eclipses), compare a typed text with the computation — PlanetPhenomenaCard.razor, GoalYearTextCompare.razor, Core/Sky/GoalYear*.cs
- Curvigram of declinations (saved or pasted sightlines), Monte Carlo random-azimuth significance (skyscapeR method), target lines at epoch, copy table — CurvigramCard.razor, Core/Sky/Curvigram.cs
- MUL.APIN star list, dated heliacal risings and ziqpu vs computed, epoch × latitude fit, sky layer — MulApinCard.razor, Core/Sky/MulApin.cs, wwwroot/data/mulapin.json
- Egyptian decans (53, published identifications only), risings vs Sirius, T/K/Book of Nut schemes, sky layer — DecansCard.razor, Core/Sky/Decans*.cs, wwwroot/data/decans.json
- Zenith/nadir passages, 13/20/260-day intervals, Šprajc horizon-calendar dates; gnomon tool (tip shadow on any plane, noon shadows, day curves, hour lines, φ and ε from shadows) — ZenithGnomonCard.razor, Core/Sky/ZenithPassage.cs, Gnomon.cs
- Medicine wheels (Bighorn etc.): Eddy 1974 and Merriot 2014 data, lines at any epoch on published/level/terrain horizon, heliacal risings, epoch scan, pole and zenith stars, look-elsewhere caution, copy to curvigram — MedicineWheelsCard.razor, MedicineWheelMerriot.razor, Core/Sky/MedicineWheels.cs, Merriot2014.cs
- No custom declination/azimuth lines in the sky view (Stellarium ArchaeoLines has 2 + 2), no Qibla/Jerusalem azimuths

## 6. Calendars and chronology
- Proleptic Julian / Gregorian / auto switch; BCE and astronomical year numbering shown together; JD, MJD — Core/Sky/AstroCalendar.cs, TimeSheet.razor
- Time systems card: zone time, UT, apparent/mean solar time, equation of time, solar noon, sidereal (local/Greenwich, mean/apparent), TT/JD/MJD, seasonal hours (Roman hora/vigilia), Babylonian and Italian hours, Indian ghatika/pala, Mesopotamian UŠ/bēru, Chinese shichen/kè, French decimal — Components/Pages/TimeSystemsCard.razor, Core/Sky/TimeSystems.cs (PROGRESS 2026-12-08: "not yet seen on screen"; later Tier 2 runs do not name it)
- Babylonian lunar calendar (Parker–Dubberstein intercalations, Seleucid Era, regnal years to SE 160) on crescent, Normal Stars, phenomena rows — Core/Sky/BabylonianCalendar.cs
- Babylonian zodiac (Britton 2010 / Huber 1958) — Core/Sky/BabylonianZodiac.cs
- Book of Nut decan dates — Core/Sky/Decans.Data.cs
- No Egyptian civil/Sothic, Maya Long Count/Calendar Round, Hebrew, Islamic, Chinese, Attic or Roman calendar converters

## 7. Catalogues and data
- Stars: Hipparcos (new reduction) to V 8, 41,205 rows, + Tycho-2 to V 10; radial velocities for 23,500; GCVS variable data; IAU names — Data/stars.csv, wwwroot/data/tycho2.bin
- Deep sky: OpenNGC (2,375) + Messier; showpieces list of 221 telescope targets with equipment and notes (WDS/GCVS figures) — Data/deepsky.csv, messier.csv, showpieces.csv
- Constellations: d3-celestial figures and boundaries; MUL.APIN and Egyptian decan sky cultures only (no other cultures)
- DSS2 survey photo on tap (hips2fits, cached 50 MB LRU, credit shown) — Core/Sky/SurveyImages.cs, Services/SurveyService.cs (needs network)
- Famous deep-look pictures downloaded on request (ESA/Hubble, ESA/Webb, ESO, STScI; cached) — Core/Sky/DeepLookImages.cs, Services/DeepLookService.cs
- Full credits and licences page — SettingsPage.razor "Data and accuracy"

## 8. Events, alerts and notifications
- Events tab: list 1/3/7/30/365 days, filter chips (Sun, Twilight, Moon, Moon phase, Planet, Eclipse, Season), Sky › jump — Components/Pages/AlertsPage.razor, Core/Sky/EventEngine.cs
- Event kinds: rise/set/culmination (Sun, Moon, planets), civil/nautical/astronomical twilight, Moon phases, perigee/apogee, oppositions, conjunctions, greatest elongations, lunar and solar eclipses, equinoxes/solstices — EventEngine.cs
- Android notifications for 16 choices (sunrise/set, solar noon, civil dawn/dusk, astronomical dusk, moonrise/set, lunar noon, 4 phases, lunar eclipse, local solar eclipse, equinoxes/solstices), lead time 0–60 min, 14 days scheduled at each start, survives reboot — Services/AlertService.cs, Platforms/Android/AlertScheduler.cs (on-phone delivery UNSEEN: PROGRESS "Next 1")
- No meteor showers, satellite/ISS passes, comets, aurora/space weather, occultation or conjunction alerts, heliacal/standstill alerts, weather-gated alerts

## 9. Observing planning and logging
- Telescope targets (opt-in): tonight's dark window, filters by equipment and kind, best-first with altitude now / highest and when, low ones hidden — Home.razor `Panel.Targets`, Core/Sky/Showpieces.cs (phone UNSEEN)
- Instruments list (binoculars, telescope + eyepiece, camera) with add/edit/remove; FOV overlays — SettingsPage.razor `#instruments`, Core/Sky/Instrument.cs
- Field log of sightlines (time, site, az/alt ± errors, declination range, pressure/temperature, source), delete — ToolsPage.razor, Services/MeasurementStore.cs, Core/Sky/Measurements.cs
- No general observing log (objects seen, notes, ratings, sketches/photos), no altitude-vs-time charts, no ephemeris table generator, no weather/seeing/cloud forecast, no light-pollution map

## 10. Telescope / camera control
- None: no ASCOM/Alpaca, INDI, LX200, SkyFi, Bluetooth/Wi-Fi mount control, GoTo, plate solving or camera control. (Camera is used only as an AR backdrop.)

## 11. Field data capture and export
- Sightline capture by typing, from the view centre, or from the held phone (● Record) — SightlinePanel.razor, Home.razor
- Sun-sight and horizon-match compass calibration — Home.razor
- Export field data: KML 2.2, GeoJSON, CSV (geodesic sightline lines, chosen length), Android share sheet / Windows save to cache + Show in folder / Copy as text — Components/Pages/FieldLogTransfer.razor, Core/Sky/FieldData.cs, Core/Services/ExportFiles.cs (phone share sheet UNSEEN)
- Import sightlines (GeoJSON/CSV, file picker or paste), preview, merge that never deletes — FieldLogTransfer.razor, FieldData.cs (KML import no; site/skyline import no)
- Horizon profile as text; curvigram table copy; eclipse/compare tables in cards
- No photo capture/attachments, no notes UI per sightline, no screenshot/image export of the sky

## 12. Education, tours and help
- Guided tours (4): Stonehenge midsummer sunrise 2500 BCE; Callanish major standstill; Sirius heliacal rising at Memphis 2000 BCE; field sightlines and compass calibration. Drive the app step by step, restore state after — Components/Pages/ToursPage.razor, Components/Tour/TourCard.razor, Services/TourService.cs, Tours/tours.json, wwwroot/js/tour.js
- Entry only via a Settings card ("New to the app?"); no first-run prompt (owner question 5)
- Extensive inline method notes, tooltips (title attributes) and source citations on every Tools card
- Famous deep looks stories (facts, credit, DSS comparison) — ObjectSheet.razor
- Medicine-wheel "About these sites" cultural note; research notes in docs/research/*.md (not in the app)
- No glossary/help page, no object descriptions/mythology for ordinary objects, no audio, no quizzes

## 13. Platform features
- Android (primary) and Windows builds; GitHub release APK (latest 1.20.1) — scripts/android/build-apk.ps1
- Offline: catalogues, engine, Milky Way, cultures bundled; network only for survey photos, famous pictures and terrain tiles (all cached) — Core/Sky/SurveyImages.cs, DeepLookImages.cs, TerrainTiles.cs
- Edge-to-edge safe-area padding (Android 15+) — MainPage.xaml.cs
- Slim 40 px bottom tab row; single-row live-sky bar in portrait (1.20.1) — wwwroot/app.css, NavMenu.razor
- Layout: width-based CSS only (≤380, ≤480, ≥820 px); no landscape-specific layout (owner wants less sky covered in landscape) — wwwroot/app.css
- Orientation: follows the phone (Activity handles config changes); landscape 180° flip handled for sensors — Platforms/Android/MainActivity.cs, SensorService.cs. Orientation lock and full screen: NOT on the branch (uncommitted in working tree, ScreenSettings.cs)
- Live-sky mode can be fixed in Settings (Auto / always window / always flat); camera chosen in the sky view only — SettingsPage.razor
- Share: only field-data export via share sheet; no sharing of views/images/links
- No widgets, no lock-screen/notification-shade live info, no Wear OS, no cloud sync or backup, no multi-device, no import/export of settings
- Developer: UiActions automation (`AstroTool.actions.run`), Record performance log (perf.log), QA scripts — Services/UiActions.cs, PerfLog.cs, scripts/qa/

## 14. Accessibility and night use
- Night vision red screen (CSS filter on the whole app incl. sky canvas), saved — Services/NightVision.cs, wwwroot/app.css `.night`
- Fade sliders for names/lines and skyline; star-size scale — Home.razor, SettingsPage.razor
- Some aria-labels on selects/sliders; tooltips via title (not reachable by touch)
- No adjustable font size, no high-contrast theme, no screen-reader pass, no localisation (English only), no auto night mode at dusk, no screen dimming / keep-screen-on control, no haptics or audio

## 15. Settings
- Tours entry; Live sky (mode, open, corrections, reset); Observer (GPS, presets, coordinates, time zone); Horizon profile (paste, flat, compute from terrain); Display (faintest stars to V 10, star size, night vision, telescope targets list, record performance); Instruments (add/edit/remove); ΔT model; Data and accuracy credits — Components/Pages/SettingsPage.razor
- Sky options (layers, grid, FOV, match-my-sky values) persisted as JSON with old-save compatibility — Services/SkySettings.cs
- Alert choices and lead time on the Events tab — AlertsPage.razor

## Observations: missing or half-done (my reading, not from the notes)
1. No telescope/mount control, plate solving or astro-camera control of any kind.
2. No home-screen widgets, no sync/backup, no sharing of a sky view or image; Windows "export" lands in the app cache folder.
3. Solar-system coverage is thin for a general sky app: no comets, asteroids, satellites/ISS, meteor showers, other planets' moons (only Galilean), no Moon map or libration display.
4. Events/alerts stop at rise/set/phases/eclipses/seasons: no conjunction, occultation, meteor, ISS, heliacal-rising or standstill alerts, and alerts are Android-only.
5. Only one saved site and one horizon profile: an archaeoastronomer visiting several sites must re-enter or recompute each time (visits are session-only). No map anywhere (site picking, eclipse paths, sightlines are KML-only).
6. Landscape layout is not designed (width breakpoints only); orientation lock and full screen are in progress but uncommitted; no lock for camera mode from Settings.
7. One projection only (stereographic; gnomonic in camera); no orthographic/fisheye/cylindrical choice, no keyboard shortcuts on Windows.
8. No calendar converters beyond Julian/Gregorian and Babylonian (no Egyptian civil/Sothic, Maya, Hebrew, Islamic, Chinese, Roman); no custom declination/azimuth lines in the sky.
9. Sky cultures limited to MUL.APIN and Egyptian decans; no constellation artwork, no landscapes/panoramas (Stellarium-style) or photo-captured horizons.
10. No observing log for objects, no notes/photos on sightlines (the record has a Note field but no UI to edit it), no altitude charts or ephemeris tables.
11. Accessibility is minimal (no font scaling, contrast theme, localisation, screen-reader work); night mode is a filter only.
12. No weather, seeing, cloud or light-pollution data (Match my sky is manual).
13. Many phone-side checks still open (TESTS-DEFERRED Tier 3): camera/Match horizon, held-phone live fps, portrait layouts of Tools tables, share sheet, Tycho-2 fetch, notifications delivery, offline photos.
14. Tours are reachable only from Settings; no first-run onboarding or help page.
15. iOS/macOS projects exist but are never built or tested.
