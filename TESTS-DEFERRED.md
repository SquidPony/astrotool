# Deferred tests: triaged plan (round 14, 2026-12-11)

Owner's rule until the Friday 2026-12-11 15:00 PT reset was: build, don't test. Every change logged the checks it needs; this file is that list,
sorted into tiers in run order. Work top to bottom, one tier at a time: finish the cheap automated tiers before anything that needs a person.
Every check below is a line starting with a dash; delete a line when it is done (or move it to DECISIONS.md if it taught something).
Headings keep the name of the feature or round that logged the check, so the provenance stays clear. A line starting
"SUPERSEDED" is kept only for the record: its expected number or behaviour was changed by a later fix or refit (the reason is named), so run
the newer line it points to instead. The last section lists lines that were exact duplicates and are folded into the line named, and ends with the counts.

Commands (from the repo root):

1. Compile the Windows app: `dotnet build AstroTool/AstroTool.csproj -f net10.0-windows10.0.19041.0 -v q -nologo`
2. Compile the tests: `dotnet build AstroTool.Core.Tests -v q -nologo`
3. Run the tests: `dotnet test AstroTool.Core.Tests`

Phone notes: adb is `$LOCALAPPDATA/Android/Sdk/platform-tools/adb.exe`. Wireless adb changes its port, so get a fresh endpoint each time from
`adb mdns services` and `adb connect` it. Other sessions share the phone: log START/DONE with `powershell -NoProfile -File C:/code/StudioKit/scripts/dev/phone-log.ps1` (`status`, `start "…" -As "AstroTool"`, `done "…" -As "AstroTool"`) instead of messaging them (owner rule 2026-12-10; StudioKit working-with-eben/tools/android-and-adb.md).
Standing permission covers installing the APK on the owner's phone; it does not cover uninstalling or clearing app data.

Tier order and why: Tier 0 can lose or corrupt the owner's data, so it runs first. Tier 1 is automated and cheap and turns many later UI checks into
regression tests. Tier 2 needs the Windows app. Tier 3 needs the phone. Tier 4 waits on a book, a download or an owner decision.
Checks that mention phone width inside a Tier 2 line can be tried first in the Windows window narrowed to 411 px, then confirmed on the phone in Tier 3.

---

## Tier 0: protects the owner's data and machine

Settings and save-file compatibility, anything that writes, moves or deletes files, network and download code, licences and credits.
Run these on a copy of the owner's settings and data where the check loads an old saved file; never on the only copy.
2026-12-11: every check that could run without the app is done (PROGRESS.md "Tier 0 checks (2026-12-11)"); what is left needs the app, the phone or VizieR.

### Milky Way layer (subagent, 2026-12-09; offline renders of the map and of sky.js's painter looked right)

### Telescope targets: survey photo (subagent, 2026-12-09; unit tests already run: SurveyImageTests)
- Airplane mode, cached object: image shows with "saved copy, shown offline"; uncached object: short "Needs internet" message, no crash. [needs app: phone offline] [Tier 3] [needs owner: airplane mode is a phone setting; not changed while the owner slept, 2026-12-11]
- Credit "Terms" link opens the STScI notice in the system browser (Windows and Android), not inside the app's web view. [needs app: link handling of the web view; 2026-12-11 not clicked: the QA app ran unattended on a hidden desktop and a click would open the owner's browser. There is no UrlLoading handler, so MAUI's default (another host → system browser) applies]
- Cache dir `<CacheDirectory>/survey` stays under 50 MB after browsing many objects. [needs app: the app's own cache directory after real use; 2026-12-11 Windows: 9 photos, about 0.5 MB, only survey-<hex>.jpg files, terrarium's 252 files untouched; the 50 MB cap itself is unit-tested]

### Match my sky, fainter stars, fade sliders (1.7.0, 2026-12-08)

### Record performance switch (1.7.1, 2026-12-09)

### Telescope targets: showpieces list (2026-12-09)

### Tycho-2 faint stars (Fable round 3)

### Missing bright stars restored

### Radial velocities and space motion (Fable round 4)

### ΔT refit and eclipse extras (Fable round 6)

### Eclipse record statements (Opus round 8)

### Sky view: true-of-date grid, instrument cycling, field stop (Opus round 10)

### MUL.APIN and decans (Opus round 12)
- Settings: an old saved `sky.options.v1` (no `mulApin` key) loads unchanged with the layer off; confirm in the app after an update install. [needs app: an update install; console harness passed for 1.6, 1.10.1, 1.14.0 and 1.17.0 shapes; the Windows app started on such a file 2026-12-11 with the layer off] [Tier 3] [2026-12-11 phone: 1.18.0 was already installed over 1.17.0 and starts with the MUL.APIN layer off; the next update install confirms it fully]


### Famous deep looks (subagent, 2026-12-12; FamousDeepLooksTests and DeepLookImageTests pass; Windows QA in PROGRESS.md)
- Credit links under a famous picture ("CC BY 4.0", the publisher, "terms") open in the system browser, not inside the app's web view. [needs app: link handling; 2026-12-12 not clicked (owner at the PC); hrefs checked: creativecommons.org/licenses/by/4.0/, the image page, the publisher's usage page, all target=_blank]
- Phone offline (airplane mode): a famous picture already shown once comes back with "saved copy, shown offline"; one never shown says "Needs internet", no crash; same for its DSS comparison. [Tier 3] [needs owner: airplane mode] (Unit-tested with a fake handler.)
- Android: the pictures download through the platform handler with redirects off (HttpClientHandler, AllowAutoRedirect = false → AndroidMessageHandler); the cache is `<CacheDirectory>/looks` with only look-<hex>.jpg files, survey/ and terrarium/ untouched. [Tier 3] (Windows 2026-12-12: one 561,768-byte look-<hex>.jpg in Cache/looks, nothing else touched.)

---

### Full backup (W19, 2026-12-18; BackupTests pass: round trip, refusals, Add never overwrites, Replace safety copy, undo on failure, old data; Windows and Android builds compile; the app was not run: it would use the owner's real data folder; DECISIONS.md "Full backup")
Run these on a copy of the owner's data first (a second Windows user profile, or a phone without the field log), never on the only copy.
- Windows, Settings › Backup › Back up everything: `astrotool-export-backup-<date>.zip` appears in the cache folder (Show in folder); open it in Explorer: README, manifest.json, data/, readable/ (CSV opens in a spreadsheet, GeoJSON in QGIS), photos/. Counts in the message match the field log. The per-place horizon (`horizon.v1.36.060,-107.961` in the owner's preferences.dat) is in data/settings.json. [Tier 2]
- Windows, Restore from backup… with that file onto the same data: the preview says every count "already here", "Nothing to add" is greyed out; Cancel leaves no `restore-staging/restore-*` folder behind. [Tier 2]
- Windows, a second profile with no data: Restore (Add) brings back sightlines, survey sets (the active one active), sites (the current one current, its horizon drawn), photos (thumbnails show), my lines and instruments; the sky options themselves stay the new profile's (Add keeps settings the phone already has; Replace restores them). [Tier 2]
- Windows, Replace everything on a profile with other data: the second confirmation appears; afterwards the card names `before-restore-<stamp>.zip` in `<AppData>/backups`; restoring that file with Replace gives the earlier data back. Night mode and the dimmer follow the backup at once. [Tier 2]
- Phone: Back up everything with the real field log and photos: how long does it take and how large is it; the share sheet offers Drive, Gmail, Files; save to Drive and open the ZIP on the PC. The "Last backup" line appears; record a sightline and the reminder says 1 sightline is not in it. [Tier 3]
- Phone: pick the backup from Drive (the picker streams it into the cache): the preview opens within a few seconds for a 100+ MB file; a file of another kind (a photo, a PDF) is refused with "not an AstroTool backup". [Tier 3]
- Phone: Android's listing of settings (default shared preferences) finds the per-place horizon keys; check data/settings.json in a phone backup holds `horizon.v1.*` keys if any place horizons were saved. [Tier 3]
- Phone, after a Replace: leave and reopen the app (and force-stop it): the restored field log, sites and settings are what it shows; alerts are rescheduled (Alerts page lists the next ones). [Tier 3]
- A crash or force-stop in the middle of a Replace (hard to provoke: try with a large backup) leaves the phone part-restored; the safety copy restores it. Note what was seen. [Tier 3]

### Calibration kept off Android's own backup (W26, 2026-12-18; DeviceBoundSettingsTests and BackupTests pass; Android and Windows builds compile; DECISIONS.md "Device-bound settings stay on the device")
- Phone, after installing this version over the previous one (calibration set before): Settings › Live sky shows the same corrections and camera scale as before; `adb shell run-as com.squidpony.astrotool ls shared_prefs` lists `device_bound.xml`, and `run-as … cat shared_prefs/com.squidpony.astrotool_preferences.xml` no longer holds any `sensor.headingCorrection`, `sensor.altitudeCorrection`, `sensor.rollCorrection`, `sensor.*CorrectionOrigin`, `sensor.calibration`, `sensor.headingSource` or `camera.scale`. Force-stop and reopen: unchanged. [Tier 3]
- Phone: `adb shell bmgr enabled` (on), then `adb shell bmgr backupnow com.squidpony.astrotool` succeeds (no quota error in `adb logcat -s BackupManagerService`); `adb shell dumpsys backup` shows the package backed up. [Tier 3]
- A second (test) phone or emulator signed in to the same Google account, or `adb shell bmgr restore <token> com.squidpony.astrotool` after a reinstall: the field log, survey sets, saved sites and settings come back; the sensor corrections are zero and camera scale ×1.000 (not the old phone's); photos are not in the cloud restore (they come with the app's own backup, or a cable/Wi-Fi transfer to a new phone). [Tier 3]
- Device-to-device transfer (setting up a new Android 12+ phone from the old one, if ever done): photos and safety copies come along, calibration does not. [Tier 3] [needs owner: a second phone]
- Phone, Back up everything then Restore (Replace) on the same phone: the corrections come back into `device_bound.xml` (not the default file); the live sky applies them at once. [Tier 3]
- Generated manifest: `obj/Debug/net10.0-android36.1/android/AndroidManifest.xml` carries `android:fullBackupContent="@xml/backup_rules"` and `android:dataExtractionRules="@xml/data_extraction_rules"` on `<application>` (checked 2026-12-18 on the Debug build; check once on a Release build too). [Tier 3]

## Tier 1: automatable Core unit tests

Pure computations on AstroTool.Core (numbers against published values or against another route to the same number). Each group names the test file
it belongs in; "new" means the file does not exist yet. Existing files in `AstroTool.Core.Tests`: AncientSkyJplTests, ArchaeoTests, AstroCalendarTests,
DeepTimeAccuracyTests, DeltaTTests, EventEngineJplTests, HeliacalVisibilityTests, MeasurementSaveCompatTests, PlutoDeepTimeTests, PrecessionTests,
SkyEngineJplTests, SkySceneTests, StandstillHeliacalTests, SurveyImageTests, SystemSceneTests, TerrainHorizonTests, TimeSystemsTests (plus helpers).
Test names in the old notes that do not exist as files: HorizonProfileTests, MeasurementTests, ShowpieceTests, JplHorizonsTests; use the nearest file above.

Stale tests already flagged, fix these first: `SkySceneTests.Catalog_has_the_naked_eye_sky_brightest_first` asserts 9,000-10,000 stars (the catalogue is now 41,205 rows, 9,904 bright);
tests pinned to a UT date before 755 CE move with the ΔT lunar term (AncientSkyJplTests, DeepTimeAccuracyTests, ArchaeoTests, StandstillHeliacalTests, HeliacalVisibilityTests,
eclipse tests: re-pin only after checking the size and direction); `PlutoDeepTimeTests` was rewritten and never run; tolerances of DeepTimeAccuracyTests and AncientSkyJplTests are
looser than the new fit. Lines marked SUPERSEDED name the newer expected value.
(2026-12-17: those stale tests are all fixed or re-pinned; the whole suite passes, 1,030 tests. What is left below is
five card checks marked [Tier 2] whose Core part is tested, one timing check that needs an idle PC, and one SUPERSEDED record. 2026-12-21: the timing check is done (W42 performance budget).)

### Re-running the existing suite
Test file: dotnet test AstroTool.Core.Tests (no new file; re-pin tests that move)


### Archaeo, Heliacal, LunarExtremes, Measurements and the existing JPL tests
Test file: ArchaeoTests.cs, StandstillHeliacalTests.cs, HeliacalVisibilityTests.cs, MeasurementSaveCompatTests.cs, SkyEngineJplTests.cs (HorizonProfileTests, MeasurementTests, ShowpieceTests and JplHorizonsTests named in the notes do not exist)


### Babylonian calendar, zodiac, planetary phenomena, Goal-Year, Saros
Test file: new BabylonianCalendarTests.cs, PlanetPhenomenaTests.cs, GoalYearTests.cs and SarosSchemeTests.cs


### Curvigram
Test file: new CurvigramTests.cs


### DeltaT and DateReliability
Test file: DeltaTTests.cs (new DateReliabilityTests.cs for `DateReliability`)
All checks done (2026-12-11; test names in PROGRESS "Tier 1 tests: eclipses, ΔT, time").

### Historical eclipses (HistoricalEclipses)
Test file: new HistoricalEclipsesTests.cs (fixtures from DECISIONS; ΔT shift checks beside DeltaTTests.cs)

- [Historical eclipse tool] Card: an eclipse with maximum below the horizon shows the row "Largest phase seen" (Core part tested: 585 BCE at 40° N 50° E). [Tier 2]
- [Historical eclipse tool] Card: lunar eclipse in progress at moonrise (Babylon −189-08-23): the altitude cells of the contacts before moonrise are in brackets (Core part tested). [Tier 2]

### Instrument
Test file: new InstrumentTests.cs


### LunarCrescent, CrescentSighting, LunarSix, MonthStarts
Test file: new LunarCrescentTests.cs (fixtures from DECISIONS)


### MulApin
Test file: new MulApinTests.cs

- [MUL.APIN and decans] Scan on the card (Core scan, progress, Cancel and best fits now in MulApinTests): fixed best shown "(at the scan's edge)"; ~68 % range 1250 BCE – 1 CE, 29.3°–33.8°; "Use" sets epoch and latitude; time on the phone (PC 0.47 s). [Tier 2]
- [MUL.APIN and decans] Ziqpu table (hour angles now in MulApinTests): tooltips show the Oracc line and the stand-in note. [Tier 2]

### NormalStars, CubitMeasure and CloseApproaches
Test file: new CloseApproachesTests.cs


### Pluto deep-time series
Test file: PlutoDeepTimeTests.cs (add `ReportPluto` to DeepTimeDiagnostics.cs; SystemSceneTests.cs for the two scene checks)

- [Pluto deep-time correction] SUPERSEDED (series span is now about 9998 BCE to 9999 CE ('DE441 fit extended')). As first written: Speed: `FrameBenchmark` at 2500 BCE: first frame no slower than before (the 470 ms cold crawl is gone), steady frames no slower; `SkyEngine.PlutoReady` returns true at once for any date in 9551 BCE – 4050 CE with `DeferSlowPluto` on.

### Precession, LongTermFit and the deep-time fit
Test file: PrecessionTests.cs and DeepTimeAccuracyTests.cs (tolerances also in AncientSkyJplTests.cs)

(2026-12-21, W42: the Vondrák frame-cost timing is done and its line removed. Per update the precession build cost 15–20 % more at every date; a basis speed-up in `LongTermFit.Build` brought it back to the old cost, bit-identical. `PerformanceBudgetTests` now holds every hot path to a budget at five epochs: DECISIONS 2026-12-21 "Performance budget (W42)", docs/research/perf-budget-2026-12-21.md.)

### Showpieces, FindDarkWindow, Tonight
Test file: new ShowpiecesTests.cs

- [Telescope targets: showpieces list] The Telescope targets card reads "does not rise in the dark" for 47 Tuc from 51.5° N (Core: max altitude −32.8°, sorted at the bottom: ShowpiecesTests). [Tier 2]

### SkyCatalog, CatalogStar, FaintStars, tycho2.bin
Test file: SkySceneTests.cs (the stale count) plus new SkyCatalogTests.cs and FaintStarsTests.cs


### SkyScene and SkyQuality
Test file: SkySceneTests.cs

All checks of this group have tests (2026-12-11; names in PROGRESS.md).

### StarMotion and StarProjector
Test file: new StarMotionTests.cs (pins against SOFA starpm)


### Time zones, observer clock, Chinese time
Test file: TimeSystemsTests.cs (ChineseTime and LocalTimeZones in a new EclipseRecordTests.cs)
All checks done (2026-12-11; tests in EclipseRecordTests: Typed_place_clock_ids, Chinese_double_hours_ke_and_watches, Dip_of_the_horizon).

### ZenithPassages and Gnomon
Test file: new ZenithGnomonTests.cs


---

### Review-doubt fixes (Opus round 14)

## Tier 2: needs the app on Windows

UI behaviour per card and page. Build and start the Windows app, then work through one heading at a time; record anything odd in the heading's DECISIONS or PROGRESS entry.
Sky-view checks assume the default site unless a line names another.

### Milky Way layer (subagent, 2026-12-09; offline renders of the map and of sky.js's painter looked right)
- Camera mode: the band stays glued to the stars while panning and rolling. [Tier 3] (2026-12-11 Windows: dome, horizon, 5° zoom, window mode rolled 35°, table chart mirrored and overhead all pass; camera mode needs the camera) [needs owner: the phone held up and moved; 2026-12-11 night run had it lying on the charger]
- Live sky: the band turns with the stars with no lag or stepping. [Tier 3] (2026-12-11: time at 1 h/s passes on Windows) [needs owner: phone moved by hand]

### Telescope targets: survey photo (subagent, 2026-12-09; unit tests already run: SurveyImageTests)

### Match my sky, fainter stars, fade sliders (1.7.0, 2026-12-08)
- Sky view, match on: number of stars above the horizon at limit 3, 5, 6.5 and 8 against the catalogue's own count. [2026-12-11 not run: sky.js reports the faintest drawn index (starsDrawn), not a count of drawn stars]
- Sky view, match off: the same stars as 1.6.0 at fields of 110 and 30 degrees with the chart limit at 6.5. [2026-12-11 not run: needs 1.6.0 side by side]

### Record performance switch (1.7.1, 2026-12-09)

### Sky updates send only what changed; live sky eased (1.7.3, 2026-12-09)
- Real time: no visible jump of the Moon or planets at each update, sky colour follows the Sun at dusk (watch it; the 5 s cadence passed 2026-12-11).
- Live sky: no lag that feels sluggish (60 ms easing), no spin through 360 deg when azimuth wraps at north, steady at the zenith; flat (table) mode turns smoothly; matching the horizon still freezes the view. [Tier 3] [needs owner: phone moved by hand]
- Live sky off: the view stops following at once (no leftover easing). [Tier 3] [needs owner: phone moved by hand]

### Catalogue start-up (subagent, 2026-12-09)
- Leave the sky page before the fainter part arrived and come back: it arrives then. (Nothing re-sent when complete: passed 2026-12-11.)
- Paused after animating: Barnard's Star and a V 7.5 fast mover (faint file) sit where a fresh start at that date puts them. (61 Cyg and Groombridge 1830 matched to 1e-6, and faint stars stayed drawn at 100 yr/s, 2026-12-11.)
- A star exactly at the display limit (V 6.50, limit 6.5) is drawn as before; star colours match a screenshot of the last build. [2026-12-11 not run: needs the last build side by side]
- A window minimised at start still gets the whole catalogue (500 ms fallback in `afterNextPaint`). (Layers unchanged once the fainter part is in: passed 2026-12-11.)

### Telescope targets: showpieces list (2026-12-09)
- `Tonight`: altitude now equals the details sheet's altitude for the same object and instant within 0.01°. [2026-12-11: the panel shows whole degrees, which agreed with the sheet for the three rows tried; 0.01° needs a Core test]

### Archaeo audit fixes (subagent, 2026-12-09; nothing run, compile only)

### Earlier, still not seen on screen

### Vondrák precession in the engine (and the refit to 9501 BCE)

### Refraction below −1° (engine + sky.js, 1.9.0)

### Date-range warning (Fable round 3)
- SUPERSEDED (σ at 3000 BCE is 2.5 h, not 2.3 h; no 'outside checked range' at 9600 BCE after 'DE441 fit extended'). As first written: App, sky view at 3000 BCE: time bar third line reads "<rate> · ΔT ± 2.3 h" in the dim colour; at 9600 BCE "⚠ outside checked range" in red; at today's date nothing added.
- SUPERSEDED (flag now appears across about 1130 BCE; 9501 BCE no longer a boundary). As first written: App: animating by years across 1300 BCE and across 9501 BCE, the flag appears and changes without a visible stall.
- SUPERSEDED (9600 BCE is no longer Outside ('DE441 fit extended')). As first written: App: typing 9600 BCE into the date fields shows the Outside notice before Go; a range 2000 BCE to 1990 BCE shows a caution under the range fields.
- SUPERSEDED (3000 BCE σ is now 2.5 h). As first written: App: the Time panel's ΔT line and the Tools "Epoch" ΔT row show the same ± as the notice (2.3 h at 3000 BCE), in both ΔT models.
- App: changing the ΔT model in Settings changes the flag's figure on return to the sky. (2026-12-11: it does after 2019, e.g. 3500 CE ± 61 min vs ± 1.8 h, 2600 CE none vs ± 17 min; before −720 both models show the same figure because the flag uses the cautious σ, the larger of the model's and Huber's, so 3000 BCE reads ± 2.5 h in both. Decide whether that is wanted.)

### Pluto deep-time correction (Fable round 3)
- SUPERSEDED (series edges moved: now step across 9501 BCE, 8501 BCE, 6501 BCE, 3000 CE, 5500 CE, 8000 CE ('DE441 fit extended')). As first written: Pluto's drawn orbit in the solar-system view at 3000 BCE and 8000 BCE closes on itself and Pluto sits on it; no jump when time is stepped across 9551 BCE, year 0 (old table edge), 4000 CE and 4050 CE.

### Tycho-2 faint stars (Fable round 3)
- The picture at limit 8 (old maximum) and a 20° field is pixel-identical to the previous build apart from the few Tycho-only stars brighter than 8 (cone test drops nothing that was drawn): compare `starsDrawn` and a screenshot. [2026-12-11 not run: needs a build from before the Tycho-2 merge side by side]
- Time travel to 3000 BCE: a fast faint star (about 1″/yr) lands within 5 % of the rigorous position. (2026-12-11: faint stars drawn at 3000 BCE and while animating at 100 yr/s, no errors; a full Moon there hides them all, which first looked like a bug.)
- Live sky and camera mode draw faint stars in place over the picture. [Tier 3] (Leaving the sky page and coming back fetches nothing again: passed 2026-12-11.) [needs owner: phone held up / camera]

### Missing bright stars restored
- Limit 8 at a 20° field: the only differences from the previous build are the restored stars and the 14 wide companions now drawn from the faint file; no pair of discs on one star. [2026-12-11 not run: needs the previous build side by side]
- Deep-sky marks at default settings (110°, 60°, 10°) and limit 8 at 27°: the same marks as the previous build. [2026-12-11 not run: needs the previous build; the limit-10 rule (galaxies to 12, every Messier kept) read in drawDeepSky]

### Radial velocities and space motion (Fable round 4)
- SUPERSEDED (Sirius RV now -7.7 km/s). As first written: Details sheet in the app: Sirius shows "Radial velocity −5.5 km/s (approaching)"; a star without one has no such row; α Cen A and B show the same proper motion (3.686″) and distance (4.37 light-years).
- Sky view: no star jumps when the date crosses a catalogue re-send step. [2026-12-11: the catalogue epoch stayed at −4998.5 through a whole year at 3000 BCE, so no step was crossed; α Cen A and B as one 8″ pair and unbroken figures at 3000 BCE and 10,000 BCE passed]

### Sky view observing aids (Fable round 4)
- Layers › Field of view in live sky and camera mode: the circle has the right size. [Tier 3] (Off / each instrument, Dubhe–Merak inside the 6.5° circle at 110°, 20°, 3° and in the all-sky view: passed 2026-12-11.) [needs owner: phone held up / camera]
- Camera frame: an instrument turned 90° stands upright; looking at the zenith it follows the screen. (Level near the horizon and at 60°, label on screen: passed 2026-12-11; not run: needs a camera instrument with a turn.)
- Atlas mode: deep-sky marks and planets do not change with the Moon, and do in Match my sky. (Quarter Moon leaves the atlas stars, full Moon thins them and the faint stars: passed 2026-12-11.)
- Milky Way with a quarter Moon in Match my sky 6.6: fainter near the Moon, Sagittarius clouds last to go; panning and time running fast leave no blocky edges or flicker. [2026-12-11 not judged: needs a date with the quarter Moon up beside Sagittarius]

### Historical eclipse tool (Fable round 4)

### Source check of from-memory values

### Binary motions, ΔT lunar correction, grid culling (Fable round 5)
- Grid lines and labels look as in 1.11.0 (side by side). (No missing segment at an edge or the horizon at 185°–1°, rolled, zenith and horizon: passed 2026-12-11.)
- Camera mode with a grid: complete. [Tier 3] (All-sky and the rolled window view passed 2026-12-11.) [needs owner: camera]

### DE441 fit extended (Fable round 6)
- Solar-system view: no jump when animating across 8501 BCE, 6501 BCE, 3000 CE, 5500 CE, 8000 CE. (All planets and Pluto on their orbits at 9999 BCE and 9999 CE, and animating across 9501 BCE, passed 2026-12-11.)

### ΔT refit and eclipse extras (Fable round 6)

### Sightline warning while visiting a place (main session, 2026-12-10)

### Lunar crescent and Lunar Six (Fable round 7)

### Normal Stars and close approaches (Fable round 7)

### Eclipse record statements (Opus round 8)

### Castor, γ Vir, Miras (Opus round 8)

### Babylonian calendar and planetary phenomena (Opus round 8)

### Zodiac and Goal-Year texts (Opus round 9)

### Source check 2 (Opus round 9)

### Round 9 follow-ups (main session)

### Sky view: true-of-date grid, instrument cycling, field stop (Opus round 10)
- Grid "RA / Dec (true equinox of date)" at 2026: a star's apparent RA/Dec in the info card sits on the grid within a pixel at a 0.5° field. (Label "true equinox of date (2026.x)" passed 2026-12-11.)
- Grid of date at −2999 and −9499: lines shifted from the mean-of-date ones by under 20″; still rebuilt only when the date moves 0.05 yr. (Label passed 2026-12-11: "−2998.7" on 20 April of −2999, a decimal year.)
- Sky view at phone size: the ◎ button sits under ☰ in the column. (44 px, off → 6.5° → 2.2° → off cycling, the pick surviving a restart and matching Layers: passed 2026-12-11 on Windows.)
- Instrument cycling skips an instrument whose numbers give no field (the form refuses such numbers, so it needs a hand-edited save); labels never sit under the taller button column in live sky with record/calibrate buttons. (No instruments → no button: passed 2026-12-11.)

### Goal-Year Moon sections (Opus round 10)
- Planet card on the phone: Moon run time on the phone. [Tier 3] (The Lunar Six table scrolling sideways inside its frame at 360 px passed 2026-12-11 by emulation; the run takes 1.3 s on the PC.)

### Curvigrams (Opus round 11)
- Copy table: pasted into a spreadsheet gives the '#' header lines, then one row per structure with δ, σ, nearest target and distance in σ. [2026-12-11 not run: Copy writes the system clipboard, which held the owner's own (HTML) content; run at the PC]

### Saros scheme and text comparison (Opus round 11)

### Zenith passages and gnomon (Opus round 12)

### MUL.APIN and decans (Opus round 12)
- MUL.APIN layer in camera mode. [Tier 3] (Time travel, table chart and after the fainter part: passed 2026-12-11.) [needs owner: camera]
- Tools › MUL.APIN: the star list table fills (65 rows) on the phone. [Tier 3] (Windows, and 360 px emulation with the columns scrolling sideways: passed 2026-12-11)

### Review fixes, eclipses/curvigram/zenith/sky (Opus round 13)

### Review follow-ups (main session, round 13)
- Alerts: visit a place from the eclipse card, then change the ΔT model in Settings (which reschedules): the scheduled alerts stay for the saved site (AlertService uses LocationService.Saved), and a tour place doesn't move them either. [Tier 3] (Windows schedules no alerts: AlertService.Reschedule is Android-only; the code reads LocationService.Saved) [2026-12-11 phone run: not reached (needs the alert list read off the notification schedule; queued)]
- Alerts with no saved site yet (first run, before a place is chosen): Upcoming still uses the shown place. [Tier 3] (Android-only scheduling path) [needs owner or a fresh install: clearing app data is not allowed]

---

### Review-doubt fixes (Opus round 14)

### Medicine wheels (2026-12-11; Core tests MedicineWheelTests.cs pass; the card was compiled, never opened)
- "Compute the wheel's skyline": shows tile counts, progress, Cancel works; afterwards the horizon switches to "Skyline profile" and the
  message lists the skyline altitude along each line beside Eddy's dips (do they agree within ~0.5°? FO should be clearly positive). [2026-12-11 not run: it downloads 117 elevation tiles into the owner's app cache; the tile count "117 tiles, 0 cached" shows. Run at the PC]
- With the app's site set to the Bighorn preset and a saved skyline, "use this site's saved skyline" appears and works. [2026-12-11 not run: the saved skyline needs the same tile download]
- "Copy the lines for the Curvigram card", then paste into the Curvigram card: 10 rows parse with latitude 44.83 and no problems. [2026-12-11: the text itself parses so in MedicineWheelTests; the clipboard round trip not run, the clipboard held the owner's own content]

### Egyptian decans (Opus round 16, 2026-12-11; DecanTests and DecanLayerSaveCompatTests pass; card and layer compiled, never opened)
- Tools › Egyptian decans at phone width (411 px) on the phone itself. [Tier 3] (Windows at 411 and 360 px emulation: both tables scroll sideways inside the card, no page overflow, the identifications table opens: passed 2026-12-11.)
- An update install over 1.18.x starts with the decan layer off (save-compat unit test passes). [Tier 3] (Windows: the owner's 1.18-era preferences, without the key, started with the layer off and decans.json not fetched: passed 2026-12-11.)

### Famous deep looks: Roman's first images (subagent, 2026-12-16; FamousDeepLooksTests and DeepLookImageTests pass; Windows build compiles; the app was not run)
- With the layer on, each of the six Roman frames is drawn at the right place, size and turn: Orion's (101′ × 106′, top at PA 30°) centred on the Trapezium with M43 and ι Ori inside it; the Milky Way core's (2.98° × 3.29°, PA 120.5°) with Sgr A*'s own diamond (the EHT entry) inside it, 31′ west of the frame's centre; Fornax A's around NGC 1316; the LMC bar's lying along the bar; Carina's north-west of the Carina Nebula (NGC 3372) around NGC 3324 with Webb's Cosmic Cliffs frame inside it; Abell 3128's in Horologium. [needs app] (Core tests check centre, size, PA and corners against each picture's own WCS, and the objects named here.)
- The Milky Way core frame (over 3° across) stays a true four-sided frame when zoomed out to the whole sky and near the screen's edge (it is built on the tangent plane with 4 points a side; nothing this large was in the layer before). [needs app]
- "Show the picture" downloads each of the six from stsci-opo.org (button says ~2.7 to ~3.6 MB, and ~6.0 MB for the Milky Way core), shows it, and the line under it reads "Credit: NASA, STScI, Caltech/IPAC; Image Processing: … · Licence: Public domain (credit requested) · NASA/STScI (terms)"; the licence and terms links open stsci.edu/copyright and the publisher link opens the picture's STScI page, in the system browser. [needs app: the first real download through DeepLookImageSource from this host; fetched by hand 2026-12-16: 200, image/jpeg, no redirect, sizes as listed]
- The picture as shown has the same orientation as the frame drawn on the sky (the picture's top toward the frame's PA): compare Orion's picture (M43 above the Trapezium) and Fornax A's (NGC 1317 upper left of NGC 1316) with their frames. [needs app]
- The DSS comparison under a Roman picture: frame outlined for five (Orion's fills over half of the 3° photo); for the Milky Way core no outline is drawn (the frame is larger than the 3° survey photo) and the caption still reads sensibly. [needs app]
- Search: "Roman" lists the six; "Orion Nebula" lists M42 first and "Roman: Orion Nebula" after it; "Roman Orion" opens the Roman entry; choosing one with the layer off draws only that frame. [needs app] (Core search tests pass.)
- Settings → credits shows the new NASA/STScI sentence for Roman, and the layer's checkbox reads "Famous deep looks (Hubble, Webb, Roman…)" without wrapping badly at 360 px. [needs app]

### Saved sites and horizon exchange (subagent, 2026-12-17; SavedSitesTests and HorizonFilesTests pass; Windows build compiles; the QA app on port 9356 started but its WebView never opened the DevTools port on the loaded PC, so nothing was looked at)
- First start of this build on a machine with a saved site (and a saved horizon for it): Settings › Observer lists it as "in use" with its horizon ("horizon N points (terrain model)" or "(typed)"); the sky view shows the same skyline as before; `sites.v1.json` appears in the app's data folder and `observer.location.v1` is unchanged. [needs app with the owner's old settings; Core migration test passes on a copy of the old format] [W14 2026-12-18: the owner's Windows data was already migrated (sites.v1.json of 2026-12-17), so this first start could not be re-run; Settings › Observer lists Stonehenge as in use with "level horizon". Needs a copy of pre-sites settings.]
- Export KML and CSV (Windows: files named in place, "Show in folder"); open the KML in Google Earth: one pin per site with notes in the balloon. Import the same files: "0 new ones, N already saved". Import a Google Earth "My Places" KML with points and paths: points listed, paths reported as skipped. [needs app; Google Earth] [W14 2026-12-18: Export KML named in place with Show in folder, one Placemark per site with the horizon and its sources (mixed profile included). Import not run: MAUI's pickers need an active window and the QA app runs on the hidden desktop, so Choose image…/Import file… fail there with "Invalid window handle" (0x80070578); run it with the window visible or on the phone. Google Earth not tried.]
- Horizon card › Import: a real HeyWhatsThat Stellarium ZIP and its horizon.csv (same panorama) give the same skyline within one 0.125° bin; a real PeakFinder "Horizon for Stellarium" ZIP shows "PeakFinder (Stellarium landscape)" and the 0 m warning if PeakFinder gave 0 m; a landscape for a place more than 200 m away shows the red warning. [needs app and real exports: only synthetic fixtures were used] [W14 2026-12-18: not run: MAUI's pickers need an active window and the QA app runs on the hidden desktop, so Choose image…/Import file… fail there with "Invalid window handle" (0x80070578); run it with the window visible or on the phone.]
- Horizon card › Export › Stellarium landscape: the ZIP installs in Stellarium (Settings › Landscape › Add/remove landscapes), the skyline sits at the right azimuths against Stellarium's own azimuth grid, and "use location from landscape" moves Stellarium to the site. skyscapeR CSV: `read.csv` + `createHor` with the shown `loc` plots the same profile. [needs Stellarium and R]

### Sightline methods, notes and methods paragraph (subagent, 2026-12-17; SightlineMethodTests, MeasurementSaveCompatTests and FieldDataTests pass; Windows build compiles; the app was not run)

### Calendars card (2026-12-17; CalendarConverterTests pass; checked on Windows: sky's date, typed Julian/Long Count/Hebrew/Roman entries, Bennett, Sothic at Alexandria 139 CE)

### My lines, bearings, Which days? (subagent, 2026-12-17; looked at in the Windows app at 393×851 and 851×393, CDP)

### Survey sets (subagent, 2026-12-17; SurveySetTests, ExportFilesTests and the field-log tests pass; Windows build compiles; the app was not run: other workers were using the shared preferences.dat, so no backup/restore was safe)

### North type and instrument readings (subagent, 2026-12-18; TransverseMercatorTests, NorthReferenceTests, InstrumentReductionTests, SightlineMethodTests pass; Windows build compiles; the app was not run, to leave the owner's preferences file alone)

### Mixed-source horizons (subagent, 2026-12-18; HorizonSourcesTests and TerrainHorizonTests pass; app not run)
- Recompute the terrain with a measured source present and Save: the message says one measured source was kept; Horizon sources still lists it on top. Same for Import horizon file › Use. [W14 2026-12-18: the terrain half passes ("1 measured source was kept on top of it", sources listed on top). Import horizon file › Use not run: MAUI's pickers need an active window and the QA app runs on the hidden desktop, so Choose image…/Import file… fail there with "Invalid window handle" (0x80070578); run it with the window visible or on the phone.]
- Export sites as KML with a mixed profile and import the file again: the profile comes back with its sources. [W14 2026-12-18: export passes (the KML carries "#AstroTool horizon sources" and the mixed-sources description); re-import not run: MAUI's pickers need an active window and the QA app runs on the hidden desktop, so Choose image…/Import file… fail there with "Invalid window handle" (0x80070578); run it with the window visible or on the phone.]

### Sightline photos (subagent, 2026-12-18; SightlinePhotoTests pass; Windows and Android builds compile; the app was not run: it would use the owner's real data folder; DECISIONS.md "Photos on sightlines")
- Field log › open a row › Choose image… with a JPEG from a phone (EXIF time and GPS): a thumbnail appears with its label, the collapsed row reads "📷 1 photo: looking along the line"; a file `sl-…-a…-01.jpg` appears in the app data folder's photos/ (Windows: no EXIF is kept by MAUI, so the viewer says time and position "not recorded" for a picked photo). Pick a .txt renamed .jpg: refused with the "not a JPEG, PNG or WebP" message, nothing written. [needs app] [W14 2026-12-18: not run: MAUI's pickers need an active window and the QA app runs on the hidden desktop, so Choose image…/Import file… fail there with "Invalid window handle" (0x80070578); run it with the window visible or on the phone.]
- Label "your own words…" shows the text box; a long label is cut to 80 characters. Edit the note and Save after adding a photo: the photo is still there. [needs app] [W14 2026-12-18: not run, needs a photo added first: MAUI's pickers need an active window and the QA app runs on the hidden desktop, so Choose image…/Import file… fail there with "Invalid window handle" (0x80070578); run it with the window visible or on the phone.]
- Tap a thumbnail: the full-screen viewer shows the picture and its facts; Delete… asks, Cancel keeps it, Delete removes it from the row and its file from photos/ (the picked original is untouched). [needs app] [W14 2026-12-18: not run, needs a photo added first (picker).]
- ✕ on a row with photos: the three-button question shows; "Delete, keep the photos" leaves the files and lists them under "Photos from deleted sightlines (N)"; viewing one works; "Delete all of them…" asks again and then removes the files. "Delete with its photos" removes the files at once. A row without photos is still deleted at once, as before. [needs app] [W14 2026-12-18: not run, needs a photo added first (picker). A row without photos is still deleted at once: passes.]
- A member of a closed survey set: adding a photo works; deleting it says the set is closed and keeps it. [needs app] [W14 2026-12-18: not run, needs a photo added first (picker). The closed set's read-only Save message passes.]
- Export as "ZIP: all three with the photos": `astrotool-export-field-data-bundle.zip` in the cache folder; it opens in Explorer with field-data.csv/.geojson/.kml, photos/, README.txt; the CSV's last two columns are photo_files and photo_labels; delete one photo file by hand first and the message names 1 missing, the ZIP has photos-missing.txt. Survey set › "ZIP with photos" likewise (`astrotool-export-survey-set-bundle.zip`, the photo columns after the nine set columns). Delete the export files after. [needs app] [W14 2026-12-18 with no photos: both ZIPs are written to the cache with field-data/survey-set .csv/.geojson/.kml and README.txt; the CSVs end photo_files, photo_labels (after the nine set columns for the set). The photos/ folder and photos-missing.txt need a photo first (picker).]
- The Photos box and the viewer at 360 and 411 px wide and in landscape: thumbnails scroll sideways, the viewer's buttons stay on screen. [needs app] [W14 2026-12-18: not run, needs a photo added first (picker).]

### Calendar export (.ics) (subagent, 2026-12-18; IcsCalendarTests and SiteEventCalendarTests pass; Windows build compiles; app not run)
- Events page › Export events to calendar (.ics): defaults (this place, today → +12 months, seasons, cross-quarters, phases, eclipses, lunar extremes near standstills) → Export .ics; on Windows the message names astrotool-export-site-events.ics in the cache folder and Show in folder selects it; the note about no standstill season (next: minor 2034) shows. [needs app]
- Open the file in Outlook / the Windows Calendar and in Google Calendar (import): the June solstice sunrise shows at the right local time with "az …°" in the title, the description lines are intact (commas, ° and ± readable), the location and map pin are at the site. Import it a second time: no duplicates (events updated). Delete the export file after. [needs app]
- A saved site with a terrain skyline: the solstice sunrise description says "Skyline altitude … from terrain model …" and, for a mixed profile with ±, "(so the time ± … s, the azimuth ± …°)"; the same site with no horizon says "Level horizon". [needs app]
- From in the past, To more than 10 years ahead, and a visit date "2027-6-1" each give their refusal note and export nothing; Cancel during a 10-year export with five heliacal stars stops it with "Cancelled". [needs app]
- The card at 360 px wide: selects, date inputs, chips and the twilight row wrap without overflow. [needs app]
- Android: the share sheet offers the calendar app for text/calendar; Google Calendar or Samsung Calendar imports the events with the reminder chosen. [needs phone]

### Where visible (subagent, 2026-12-18; WhereVisibleTests pass; Windows build compiles; app not run)
- Tools › Where visible: opens on Canopus at the sky's year; the strip shows circumpolar (blue) south, rises well (green), a thin amber band, never rises (grey) north of about 37.9° N; the dashed zenith band near 52.7° S; boundary labels and this site's orange mark do not overlap. [needs app]
- Type "Acrux", pick it, epoch 3000 BCE: Britain-latitude saved sites read "rises…"; set 2000 CE: "never rises (culminates … below the horizon)". Crossing latitude 51.18: "Last rises (culminates at 0°) about 2617 BCE ± 24 y per 0.1°". [needs app]
- "by magnitude" on Canopus: the "Well above" box greys out, the method text names the altitude and k; type k 0.4 and the boundary moves north. A deep-sky object with no magnitude leaves "by magnitude" disabled. [needs app]
- Sky view: tap a star (and M42) › details sheet › "Where visible…" opens /where-visible for it; "‹ Sky" comes back to the sky; the Moon and planets show no button. A faint (Tycho-2) star found by search also opens. [needs app]
- At a site with a terrain skyline: the note under Places says by how much the star clears the skyline at best, or that it stays hidden. [needs app]
- Layout at 360 px and 411 px portrait and 780×360 landscape: the strip and the lists sit side by side in landscape, stacked in portrait, no horizontal scrolling; the controls row wraps. With night mode on, the strip follows it like the rest of the page (no bright band colours left). [needs app]

### Review fixes 2026-12-18 (subagent, branch w18-review-fixes; Core tests pass; Windows build compiles; the app was not run: another worker uses it and it writes the owner's data; DECISIONS.md "Review fixes")
- Back up preferences.dat and the app data folder first. Site with no horizon › Horizon sources › add measured points over 92°–98°; then Terrain › Compute › Save: the message names the measured source "at 92°–98°", Horizon sources lists terrain + measured, the skyline shows the bump. Same with Import (HeyWhatsThat file). [needs app] [Tier 0: owner data]
- Settings › Horizon profile › paste a typed profile over one with measured points and Save (and "flat horizon"): the message names `set-aside/horizon-…txt`; the file is in the app data folder; pasting its text back restores the sources. [needs app]
- Field log: with the app closed, put a cut-off value in `measurements.v1` (copy of the real file only): on start the Field log card shows "could not be read … kept as measurements.v1-unreadable-….json"; the file holds the cut-off text; recording one sightline leaves the file in place. [needs app] [Tier 0: owner data]
- Settings › Saved sites with a damaged sites.v1.json (copy, not the real one): the warnings "could not be read … kept as …" and "restored from the backup copy" show above the list. [needs app] [Tier 0: owner data]
- Sightline panel › Reduce instrument readings: a target with no V circle at a site with a mixed profile: Save to log; the row's note names the source and the ± matches Horizon sources at that azimuth; Save again: "Already in the log … Not saved again." [needs app]
- Sightline panel in the free view: Use view centre › Save: the field log row reads "Other (the sky chart's view centre, set by hand: not a measurement)"; type an azimuth over it › Save: the remembered typed kind again. [needs app]

### Deposit bundle (W27, 2026-12-18; DepositBundleTests pass with the whole Core suite; Windows build compiles; the app was not run: it would use the owner's real data; DECISIONS.md "Deposit bundle")
- Tools › Field log › Export as "Deposit bundle" › Export: `astrotool-export-field-data-deposit.zip` in the cache; the message says how many sightlines and photos and that the licence is left to choose. Unzip: field-data.csv/.geojson/.kml, methods.txt, sites/sites.csv, a folder per saved site with a horizon (landscape.ini, horizon.txt, horizon-skyscaper.csv, horizon-sources.csv), photos/, metadata.json, README.md, checksums.sha256. `sha256sum -c checksums.sha256` (Git Bash) prints OK for every file. [needs app]
- Same from Survey sets › a set › "Deposit bundle (ZIP)" › Export set: survey-set.* files, methods.txt is the set's paragraph (rules first), metadata.json has kind "survey set" and the set's name. [needs app]
- Copy a site folder from the bundle into Stellarium's user landscapes folder (or zip it and use Add/remove landscapes): Stellarium lists the landscape under the site's name and the skyline matches the app's. In R: `h <- read.csv("horizon-skyscaper.csv"); skyscapeR::createHor(h$az, h$alt, alt.unc = 0.5, loc = c(lat, lon, elev))` draws the same skyline. [needs app] [needs Stellarium/R]
- Settings › Saved sites › Import the bundle's sites/sites.csv: every site is offered as a duplicate of the one it came from (same name within 15 m), and a sightline position with no saved site ("saved_site" no) is offered as new. [needs app]
- README.md opens readably in a Markdown viewer (GitHub, Zenodo's preview): the column tables render, no row broken by a "|" in a note. [needs app]

## Tier 3: needs the phone

Performance, sensors, Android-only behaviour. Follow the phone notes in the header and tell the other session first.
2026-12-11 night run on 1.18.0 (S24 Ultra, lying in landscape on the charger, 892×412 CSS px, so no portrait/narrow-screen checks; release WebView not debuggable, so no CDP):
numbers and passed lines in PROGRESS.md "Tier 3 phone checks (2026-12-11)". "[needs owner]" = the phone must be held, moved, turned upright or taken offline.

### Calendars card (2026-12-17)
- Phone (portrait, about 390 px wide): the Calendars card's entry row wraps without clipping (Long Count: five boxes and the era select), and the chips and Compute button are at least 40 px tall.

### My lines, bearings, Which days? (subagent, 2026-12-17)
- Phone portrait (360–411 px) and landscape: My lines panel usable one-handed; typing a negative longitude works with the phone's numeric keyboard (some Android keyboards hide the minus sign on type=number).
- Which days? on the phone: the search (and the standstill search behind it) finishes in a few seconds and does not freeze the sky.

### Milky Way layer (subagent, 2026-12-09; offline renders of the map and of sky.js's painter looked right)
- Start-up: first picture of the sky is not delayed; `data/milkyway.bin` is fetched once, after it (Android and Windows). [2026-12-11 phone: first full sky 0.70 s after page load, firstFrame 0.89–0.96 s after process start; the fetch order needs devtools, which the release WebView does not allow]
- Low-end phone: panning stays smooth with the layer on (if not, lower MW_TEXELS in sky.js). [needs a low-end phone]

### Telescope targets: survey photo (subagent, 2026-12-09; unit tests already run: SurveyImageTests)
- Phone at dpr 3.5: image sharp at sheet width, sheet still scrolls smoothly; memory steady after 20 photos. [not reached 2026-12-11; baseline PSS 309 MB after the Tools runs]

### Match my sky, fainter stars, fade sliders (1.7.0, 2026-12-08)
- SUPERSEDED (star count now 41,205). As first written: Phone: time to draw one frame with match on at limit 8 in the whole-sky view (41,057 stars).
- Phone: start-up time and the 5-year catalogue resend now that the catalogue is four times larger. [2026-12-11: start-up passed (see PROGRESS); the 5-year resend not run]
- Match-my-sky strip on the phone: does not cover the live-sky buttons or the object sheet's close button. [needs owner: phone upright (portrait)]

### Famous deep looks (subagent, 2026-12-12)
- Phone: the largest pictures (Webb's First Deep Field 3920×4000, JADES, ~3.2 MB each, ~60 MB once decoded) show without stutter in the sheet and memory drops back after another object is picked (the blob URL is released). [needs the phone]
- Phone portrait at 360–411 px: layer label, sheet, picture, credit and DSS comparison fit without sideways scrolling (Windows 360 px emulation passed 2026-12-12: no overflow). [needs owner: phone upright]
- Phone: the Milky Way core picture (6.0 MB download, 1809 × 2000) downloads within the 90 s limit on mobile data and shows without stutter; a cache that already holds the 20 earlier pictures keeps them (96 MB cap; all 26 are about 49 MB). [needs the phone] (added 2026-12-16)
- Phone: after an update install, pictures cached by 1.20.x are still found (same file names: hash of the URL) and the larger caps do not disturb them. [needs an update install] (added 2026-12-16)
- An update install over 1.19.x starts with the famous-deep-looks layer off (the options class defaults it to false; the Windows app started on the owner's preferences without the key with it off, 2026-12-12). [needs an update install]

### Record performance switch (1.7.1, 2026-12-09)
- Measuring build (`build-apk.ps1 -Measure`): switch shown on with "always on in this test build", even if saved off; a normal build keeps the saved value and the device line has no "measuring-build". [2026-12-11: normal-build half passed on 1.18.0 (no suffix, no "measuring-build", saved value kept off→on); the measuring-build half needs a -Measure APK]

### Sky updates send only what changed; live sky eased (1.7.3, 2026-12-09)
- Phone: frameSend p50 well below the 30-40 ms seen before; live sky fps near 60. [2026-12-11: frameSend p50 5–12 ms passes; live sky fps needs owner (phone moved)]

### Telescope targets: showpieces list (2026-12-09)
- Phone: `Tonight` for a 24 h polar window off the UI thread, no stall in the sky view; time it. [not reached 2026-12-11]

### Date-range warning (Fable round 3)
- Looks: notice colours against app.css surfaces (contrast of the dim text on the tinted background ≥ 5:1); the ⚠ glyph renders on Android. [2026-12-11: the ΔT notice in the crescent card at 2000 BCE reads well on the phone; contrast not measured, ⚠ not seen there]

### Tycho-2 faint stars (Fable round 3)
- Phone (S24 Ultra, measuring build): cold start unchanged at defaults; perf.log `faint` phase and `faintMax` at a 10° field with limit 10, and in Match my sky with reach 4 at a wide field; frame rate while panning both; memory after the file loads (file 3.3 MB + 3.8 MB of unpacked directions). [2026-12-11: cold start passed (normal build, switch on); the zoomed faint-star parts need pinch zoom, not possible over adb input]
- Android: `fetch('data/tycho2.bin')` works from the APK's assets (as `milkyway.bin` does) and the APK grew by about 2.9 MB. [not reached: needs a zoomed view (faintMax was 0 at 110°)]

### Radial velocities and space motion (Fable round 4)
- Sky view frame rate on the phone unchanged (110–120 fps live); `catalogBuild` / `catalogRest` start-up marks in perf.log unchanged within noise (file is 121 KB larger). [2026-12-11: start-up marks pass (catalogBuild 38–41 ms, catalogRestBuild 102–121 ms); live fps needs owner; panning (not live) 85–93 fps]

### Sky view observing aids (Fable round 4)
- Animating at 100 yr/s with the grid of date on: the grid glides (rebuilt every 0.05 yr) and the frame time stays under 5 ms on the phone. [not reached 2026-12-11]
- Idle redraw: at real time, still, 110° field, perf.log shows about 12 draws a minute (was about 120); at a 20° field about 48; at 1° about 16 a second with stars drifting smoothly (no visible steps); below 0.5° as before. [2026-12-11: 110° passes (2 draws per 10 s = 12/min); 20° and 1° need pinch zoom]
- Left open three hours on the charger at a wide field: perf.log draws per 10 s stay at about 2 and the phone stays cooler than on 1.10.1. [needs owner: three hours with the screen on]
- Perf log on the phone: new phase `fov` appears only with an outline on; `sky`, `milkyway`, `stars`, `faint` with a full Moon up are within 0.3 ms of the same view with Moonlight off; panning stays at the display's rate. [not reached 2026-12-11]

### Binary motions, ΔT lunar correction, grid culling (Fable round 5)
- Phone perf.log with a grid on: `lines` phase within 0.3 ms of grid off at fov ≤ 110 while panning (was +2–3.5 ms). [FAILED 2026-12-11 on 1.18.0: RA/Dec J2000 grid at 110°, panning: lines 2.97–3.04 ms against 1.30 ms off (+1.7 ms). Re-measured on 1.18.1 (grid speed-up): lines 1.92–2.06 ms against 1.31–1.34 ms off, +0.6 ms; p50 3.8 against 3.2–3.3 ms, p95 5.5–6.9 against 4.3–5.8, 86–90 fps either way. Clock at 1 h/s, still (about 25 draws/s at low clocks): lines 5.4–5.5 against 3.7–3.8 ms, +1.7 ms. Still above 0.3 ms; 60° not measured (no pinch zoom over adb)] [Re-measure after "Grid frame cost (2026-12-11)": PC, Chromium canvas, 110° landscape panning: lines +0.28–0.34 → +0.11–0.13 ms (60°: +0.17 → +0.08); Node bench +0.29 → +0.12; expect the phone near +0.5–0.7 ms, so likely still over 0.3]

### DE441 fit extended (Fable round 6)
- Timing on the phone: sky redraw at 9600 BCE no slower than at 5000 BCE. [not reached 2026-12-11] [2026-12-21 PC, W42: no sky-view path costs more in deep time (frame, catalogue: 9000 BCE within 15 % of today, `PerformanceBudgetTests`); the phone itself still to time]

### ΔT refit and eclipse extras (Fable round 6)
- Phone: time for one statement of each kind and for the sketch (PC: 4–125 ms and 22 ms). [not reached 2026-12-11]

### Eclipse record statements (Opus round 8)
- Phone: time for a seasonal-hour and a night-watch statement (PC 130–530 ms) with progress and Cancel. [not reached 2026-12-11]

### Curvigrams (Opus round 11)
- "Paste from clipboard" on Windows and on the phone (Android clipboard permission prompt, if any). [needs owner: reads the owner's clipboard; not touched 2026-12-11]

### Saros scheme and text comparison (Opus round 11)
- Phone: Saros mode on a narrow screen (the table scrolls sideways); time for 300 years, Both. [2026-12-11: 700–401 BCE, Both: 16.4 s; narrow screen needs owner (portrait)]
- Phone: typing in the compare box (keyboard, the ; of sexagesimal values) and the time for 85 lines. [not reached 2026-12-11]

### Zenith passages and gnomon (Opus round 12)
- Phone: the card's tables scroll sideways; year scan time on the phone (PC 0.3–0.5 s). [2026-12-11: year scan at 37.4° N under 0.7 s; tables need a tropical site and portrait]

### Field data export and import (2026-12-11; Core tests FieldDataTests, ExportFilesTests, FieldDataSaveCompatTests pass; Windows app checked: export of each format, import preview/merge/duplicates, instrument edit)
- Phone: Tools › Field log › Export field data with "KML, GeoJSON and CSV" opens the Android share sheet with three files; sending the KML to Google Earth (or Drive, then Earth) shows the site pin and each sightline's line along its azimuth, the description with δ and the note. [needs owner: the share sheet and receiving apps are hers]
- Phone: each single format shares one file; "Copy as text" pastes the KML/GeoJSON/CSV text into another app. [needs owner: clipboard] (Windows 2026-12-11: each single format saved exactly its one file, "Copy as text" disabled with a hint for "all" and enabled for one format; the button not pressed, the clipboard held the owner's content.)
- Phone: Import › Choose file… opens the Android file picker; a GeoJSON exported on the phone (e.g. from Downloads or Drive) previews as "0 new ones, N already in the log"; a file from another phone adds its sightlines after "Add". [needs owner: her files]
- Phone: the export/import controls and the instrument editor at 360–411 px portrait (two-column grid, buttons wrap). [needs owner: portrait phone] (Windows at 360 px emulation: two-column grid, buttons wrap, no page overflow; passed 2026-12-11.)

### Saved sites and horizon exchange (subagent, 2026-12-17; Android target not compiled here)
- Compile the Android target (FileTransfer, SitesPanel, HorizonExchange, SitePicker). [needs a machine with the Android build]
- Phone: upgrading over 1.x keeps the owner's site and horizon (Settings › Observer shows it "in use"; same skyline in the sky view). [needs owner: her phone's settings; do this check first and keep a backup of the app data if possible]
- Phone: Use GPS at a saved site switches to it ("You are N m from your saved site…"); away from all sites it adds "GPS …" as a new site. [needs owner: outdoors]
- Phone: Export KML/CSV and the Stellarium/skyscapeR exports open the share sheet with one file each; Import file… opens the Android picker and reads a KML/CSV/ZIP from Downloads or Drive. [needs owner: share sheet and her files]
- Phone: the sky-view picker at 360–411 px portrait (opens at the left under the name, items 44 px tall, scrolls with many sites) and in landscape. [needs owner: portrait phone]

### Sightline methods (subagent, 2026-12-17; Android target not compiled here: this machine lacks the wasm-tools workload)
- Compile the Android target (SensorService's GeomagneticField path now returns null on failure). [needs a machine with the Android build]
- Phone: Use GPS, then ● Record in the live sky: the new row's method reads "Phone sensor (maker model)", declination as Android's WMM gives it ("World Magnetic Model, via Android GeomagneticField on Android N"), GPS ± m, WGS84, horizon source, the app version; ± azimuth 2.0° with no compass correction. [needs owner: live sensors]
- Phone: ☉ Sun sight, then ● Record: kind "Phone, Sun-calibrated compass", "heading: Sun sight, <date> UT", ± azimuth 1.0°. Then Match horizon on a level horizon (tilt only): the heading's origin stays "Sun sight", tilt gets "horizon match". Settings › reset corrections → the next record says "no compass or tilt correction". [needs owner: daylight and sensors]
- Phone: the field-log editor and the methods paragraph at 360–411 px portrait (checkbox, row text and the ✕ fit; the textarea scrolls). [needs owner: portrait phone]

---


### Survey sets (subagent, 2026-12-17)
- Phone: with a set active, ● Record in the live sky adds a row that shows "▣ <set name>"; Export set opens the share sheet with the CSV and GeoJSON. [Tier 3]
- Phone: the Survey sets panel, its rules form and the exclusion row at 360–411 px portrait. [needs owner: portrait phone]

### Event-stepping time controls (subagent, 2026-12-17; TimeJumpsTests pass; Windows looked at 360, 411 portrait and 780×360 landscape)

- On the phone, portrait and landscape: the Time panel's ◀ [step] ▶ and ◀ [event] ▶ rows and the "in year" line fit without wrapping; the long object options ("Sirius: heliacal rising") do not widen the panel; landscape keeps the panel at the left (≤ 440 px) with the sky visible to its right. [W14 2026-12-18 Windows: at 360 px the "in year" line wrapped Go to its own line; fixed (6bf0170). Landscape 780×360: panel 440 px at the left.]
- On the phone: a heliacal-rising jump (about 2 s) and a standstill jump (about 0.3 s) show "Searching…" and leave the sky responsive; pressing ▶ again while searching does nothing.

### Compass trust pack (2026-12-17; CompassTrustTests pass; Windows and Android builds compile)
- Live sky, night, a bright star in the crosshair (window and camera): ☉ names it ("Calibrate on Arcturus? heading …, tilt …"), the other buttons offer the next nearest names, Calibrate saves, and the star then sits on the crosshair. [Tier 3]
- Daytime: ☉ with the Sun on the camera picture gives the same correction as before (within a few tenths of a degree of a repeat), and no stars are offered. [Tier 3]
- The "compass ±N°" chip appears within a second of turning the live sky on, changes colour after a calibration (should read about ±1–2°), and widens again after two hours. [Tier 3]
- Rotation vector accuracy: note in the compass panel whether this phone gives "Android's heading estimate ±N°" or only a magnetometer status. [Tier 3]
- Field check, clean site away from metal: measured field within ~5% of the model and dip within ~3° when the phone is held still; no warning. [Tier 3]
- Field check, near a car, a steel table or a magnet (MagSafe or a magnetic case/mount): within about 3 s the chip shows ⚠ and one message names the percentage; moving away clears it. [Tier 3]
- Compass panel and Settings card: declination shown with east/west and "Android N's built-in copy"; corrections show "Set by star sight on …, N min ago". [Tier 3]
- A sightline recorded with ● after calibration has ± azimuth equal to the chip's value (field log). [Tier 3]

### Gyro heading (subagent, 2026-12-17; GyroHeadingTests pass; Windows and Android builds compile; DECISIONS.md "Gyro heading")
- Settings › Live sky and the live sky's heading panel (tap the chip) show Compass / Gyro / Auto on the phone; Windows shows neither. Note whether this phone has a game rotation vector at all (the switch is missing if not). [Tier 3]
- Gyro, night: ☉ with a bright star in the crosshair offers "Anchor the gyro heading on Arcturus?"; after Anchor the star sits on the crosshair, the chip reads "gyro ±0.x°, <1 min since Arcturus" and grows by about 1° a minute; turning a full circle adds about 3.6°. Turning back and forth does not add. [Tier 3]
- Gyro drift on this phone: anchor on a star, keep the live sky on (phone still, then in use) for 10 min, anchor again on the same star: the toast and the panel give the measured drift. Report the figure (owner question: is 1.0°/min fair?). [Tier 3] [needs owner: clear night]
- Known bearing: aim at a landmark of known true azimuth, Mark, type it (try "123.4" and "123° 24′"), Anchor: the view's azimuth on the landmark equals the typed value; a bad value ("400", "abc") gives the message and changes nothing. [Tier 3]
- Auto near a car, steel table or a magnet: within a few seconds of the ⚠ the live bar offers the gyro, with "Gyro from HH:MM:SS" when the compass was fine shortly before; taking it keeps the sky where it was before the disturbance (not where the disturbed compass points); Not now hides the offer until the field is normal again. [Tier 3]
- Gyro anchored, then the app sent to the background for more than 10 s and back: the anchor is dropped, the panel says why, and the chip asks for a new anchor (compass shown meanwhile). [Tier 3]
- Gyro anchored, camera on, Match horizon on a terrain skyline: "Gyro re-anchored on the skyline"; the compass correction in the panel is unchanged. [Tier 3]
- ● Record on the gyro: the field log row reads "Phone, gyro heading (no compass)", its correction source "gyro heading anchored on … N min before; drift assumed 1.0°/min …", no declination; the ± azimuth equals the chip. With gyro chosen but not anchored on a phone without a compass, ● refuses with a message. [Tier 3]
- A phone without a magnetometer (if one is at hand): the 📱 button now appears, the sky follows tilt, "gyro: north not set" until ☉ anchors it on an object found by altitude alone. [Tier 3] [needs owner: such a phone]

### North type and instrument readings (subagent, 2026-12-18)
- Phone: "Now" in the instrument card fills the time to a tenth of a second; the card scrolls inside the Sightline panel in portrait and landscape; the date input and the numeric fields take a minus sign. [needs phone]

### Sightline photos (subagent, 2026-12-18; Android build compiles; DECISIONS.md "Photos on sightlines")
- Field log › row › 📷 Take photo: the camera permission is asked once; the system camera opens; after the shot the thumbnail shows upright (try the phone held both ways), the viewer says "taken … (photo EXIF (with its UTC offset))" or "phone clock when taken in the app", and the position from EXIF GPS or the sightline's site. Check the stored file is at most 2048 px on its long side and a few hundred KB (adb: run-as com.squidpony.astrotool ls -l files/photos). [Tier 3]
- Cancel the camera: "No photo added." and nothing written. Deny the camera permission: the message points to Android Settings. [Tier 3]
- Choose image… opens the Android photo picker; a HEIC photo (Samsung "high efficiency" setting) is either converted to JPEG or refused with the message, never kept unreadable. [Tier 3]
- Sky view, live sky with the camera picture on: ● Record, then the toast's "📷 Add photo" opens the camera for that sightline; on return the toast says "Photo added: looking along the line"; the field log row has it. Check the live camera picture comes back after the system camera closes (if it stays black, toggling the camera view off and on should restore it: note which). [Tier 3]
- ZIP export through the share sheet to Drive or mail with 10+ photos: the file arrives and opens; the export took how long? [Tier 3]
- Rotate the phone while the photo viewer is open: the picture refits, nothing is lost. [Tier 3]

### Night basics: dimmer, night everywhere, tap sky, edge to edge (subagent, 2026-12-18; Windows checked by CDP at 411×860, 360×760, 780×360 with simulated insets; Android compiles)
- Dimmer, first step: the screen goes to the phone's lowest backlight and no lower than with the system slider at its minimum; with the system slider already at its lowest nothing gets brighter. Further steps darken to the veil; at 100% text is still just readable in a dark room. [Tier 3]
- Dimmer: leave the app (home, another app) and the phone's own brightness is back at once; return and the dimmer applies again; a cold start with the dimmer on starts dimmed. [Tier 3]
- Night vision, red throughout: sky, Search, Layers, Time sheet, a details sheet with its survey photo, the live mode list, a toast, Settings, Tools; the camera picture in the live sky is red too (a hardware video layer would bypass the CSS filter: report if it stays in colour). [Tier 3] [W14 2026-12-18 Windows: sky, Night strip, site picker and Settings › Saved sites are red and legible.]
- Night vision with Full screen off: status and navigation bars show dark icons on black, no grey scrim behind three-button navigation; with the phone's system dark mode both on and off. [Tier 3]
- No white flash: cold start with night vision on (splash, then black/dark red, never white); a <select> (Layers grid, Settings orientation) and the Sightline date picker open dark, with the phone in light mode. [Tier 3]
- Tap empty sky hides the buttons and the next tap brings them back; a tap on a star still selects it; a pan, a pinch and the end of a pinch never hide them; an edge swipe for the system bars or back does not either; in the live sky a slide of the finger is no tap. [Tier 3] [W14 2026-12-18 Windows (CDP mouse): a tap on empty sky hides the buttons and the next brings them back; a tap on a star selects it.]
- Live sky, buttons hidden: the faint "Live sky · Auto: held up" label follows the mode (table, overhead, camera) and the compass chip stays in the heading line. [Tier 3]
- Full screen, portrait: the sky is drawn up to the top edge around the camera hole; the heading line and the button column start below the cutout; Settings and Tools pages start below it. [Tier 3]
- Full screen, landscape both ways (cutout left, then right): no black strip on the cutout side; with the cutout on the left the tab rail is wider by the cutout and its icons are clear of it; on the right the buttons and time bar stop short of it while the sky runs under it; after hiding the buttons (rail gone) the sky also runs under a left cutout. Turning the phone moves the gap to the right side within half a second. [Tier 3]
- Full screen off: the page sits inside the bars and cutout exactly as in 1.22.0 (no change). [Tier 3]

### Parapegma card (subagent, 2026-12-18; ParapegmaTests pass; Windows build compiles; the app was not run: another worker was using it; DECISIONS.md "Parapegma")
- Tools › Parapegma, defaults (Athens, 430 BCE, all 20 stars, ΔT spread on): Compute shows progress and finishes (the Core build takes 3.8 s on the loaded PC; time it in the app); the table runs from "Cancer 1 · June solstice" through four anchors; Sirius' morning rising reads Cancer 31 / 28 Jul with Sun −10.2°, AV 9.9°. [Tier 2]
- The Euktemon table fills after Compute: 10 rows, Δ about +11 for the Pleiades, −1 for the Eagle's evening rising, +4 and −1 for the two Dog entries; row tooltips show Hannah's notes; "Use Hannah's setting" resets the inputs and recomputes. [Tier 2]
- Paste "Sirius; MR; Cancer 27" and "Spica; sideways; Leo 1": one row compared, one error line; "Back to Euktemon" restores the bundled rows; a recompute keeps the pasted comparison. [Tier 2]
- Physical model check with k 0.25: progress, then a row per morning rising and evening setting with implied AV; Cancel stops it. Several seconds per star: note the total for 20 stars. [Tier 2]
- Sky › on a row opens the sky at that moment from Athens (a guest visit, local mean time), the star selected and on the horizon with the Sun at the stated altitude. [Tier 2]
- This site chip uses the current site and its name in the caption; Egyptian column toggles; a CE year (e.g. 150 CE at Alexandria, Ptolemy's epoch) computes. [Tier 2]
- Phone: the wide table scrolls sideways inside the card in portrait; Compute for 20 stars with ΔT spread takes how long on the S24 (PC × 1.5–2.5 expected)? [Tier 3]

### Where visible (subagent, 2026-12-18)
- On the phone, details sheet › Where visible… for a bright star: the page opens without delay (no visible pause while the crossings are found); back to the sky keeps the sky's time and place. [needs phone]

### Names in other cultures (subagent, 2026-12-18; StarNamesTests pass; Windows build compiles; the app was not run: another worker was using it; DECISIONS.md "Names in other cultures")
- Sky › tap Sirius: the details sheet ends with a folded "Names in other cultures (18)"; open it: MUL.APIN KAK.SI.SA₂ "Arrow, Ninurta" [firm], Egyptian spdt [firm], Song 天狼 Tiānláng, Greek (IAU name) Sirius Σείριος [as given]…, single-star names before the groups (knmt "group of 4"); tap a row: source, licence, evidence, period show; tap again folds it. A planet or a deep-sky object shows no such section; a faint star with no names shows none. [Tier 2]
- Tools › Star names across cultures: default Sirius, 18 names; pick Aldebaran (indian Rohiṇī "Red", nakshatra Rohini group…); pick "All stars" + "Māori": each line starts with the star's name; "All stars" + "All cultures" (about 560 lines) renders without a long stall; a star + a culture with no name shows "No name in the bundled tables". [Tier 2]
- Native scripts render on Windows and on the phone: Devanagari (रोहिणी), Chinese (天狼), Greek (Σείριος), Arabic (آخر النهر on Achernar), transliteration diacritics (Ṛ, ṅ, ꜣ in decan names). [Tier 2] [Tier 3]
- Narrow portrait (360 px): the culture moves above the name, the tag stays on the right; the detail block wraps long source lines; night mode turns it red with the rest. [Tier 3]
- Settings › Data and accuracy: the "Names in other cultures" paragraph reads in full. [Tier 2]

### Review fixes 2026-12-18 (subagent, branch w18-review-fixes; the Android compile is the only phone-side check run)
- Live sky, compass: Sightline panel opens with the phone's reading, ± = the compass chip's value, note "The phone's reading now (compass …)"; Save: the field log row is "Phone sensor …", source "phone sensor, view centre", time = when it was copied. [needs phone]
- Live sky, gyro anchored: wait until the chip passes ±25°: it adds "re-anchor"; Record and Use view centre both refuse with the re-anchor message; anchor again and both work. [needs phone]
- Compass sight on the Sun below 3° after a horizon match: the next sightline's method still says "tilt: horizon match, …". [needs phone]
- GPS 20 m from a saved stone (fix ±4 m): Settings › Use GPS asks "Use <stone> / Add a new site here"; each button does what it says; within 15 m it switches silently as before. [needs phone]

### Field geometry (W21, 2026-12-18; CurvigramSiteSkylineTests, PointPairTests, FewStepsTests pass; Windows build compiles; the app was not run: it would use the owner's real data; DECISIONS.md "Field geometry")
- Tools › Curvigram with sightlines from two saved sites that each have a skyline: the option "the skyline of the saved site each was measured at" appears; the line under it counts the rows per site; hovering a row's name gives its horizon; Copy table ends each row with `test_horizon`. A sightline from a place not in the saved list shows "no saved site within 15 m: its own altitude all round" (or level, with the other option). Run the test with each option: a finished test stays while only the epoch or the lines change. [Tier 2]
- Sightline panel › From two points…: A = the place shown (a GPS site fills its ±; a typed site leaves ± blank and says "State both points' horizontal ±"), B = another saved site; the azimuth, ± and distance show; with both heights and ± the altitude and its ±, the curvature/k note. Use these: Azimuth, ± (and altitude, ±) filled, north true, "Measured with" = Two GNSS or surveyed points, the "From two points, … m apart" note; Save: the field-log row's method lists both points; the CSV has the four point columns; the methods paragraph has the two-points sentences. Type over the azimuth: the note goes and the saved row has no points. [Tier 2]
- Two-points card and the steps table at 360 px and 411 px portrait and in a short landscape window (780×360): inputs wrap two or three to a line, nothing overflows sideways except the table's own scroll; the long saved-site names in the select are cut, not widening the panel. [Tier 2] [Tier 3 for the phone]
- A few steps away?: with D = 50 m and an east-facing sightline at 52° N, 2 m right gives about +1.4° and 2 m left about −1.4°; D = 10 000 m gives 0.00 on every row; forward with N ≥ D shows "—". [Tier 2]
- A = a saved site 1 km from the place shown: the "A is … from the place shown" warning appears. [Tier 2]

### Home-screen widget (subagent W22, 2026-12-18; WidgetSnapshotTests pass; Android and Windows builds compile; not installed or run; DECISIONS.md "Home-screen widget")
- Long-press the home screen › Widgets › AstroTool: two entries, "AstroTool: sky today" (4 × 2) and "AstroTool: Sun and Moon" (2 × 1), each with a readable preview. Place both. [Tier 3]
- 4 × 2 with a saved site and a skyline: header "<site>  as of HH:MM" and the refresh arrow; "Sunrise HH:MM · Sunset HH:MM · skyline" matching the app's Horizon calendar / .ics times for today to the minute; Civil and Astro dawn–dusk matching the Events list; Moon line in time order with "% lit"; "Next: <season> sunrise, <date> HH:MM, az NNN.N°" matching the .ics export's season sunrise for that day. A site with no skyline says "level" and its times match the Events list. [Tier 3]
- The next of today's times to come is bold amber; after it passes (screen on, within a few minutes; inexact alarm) the widget redraws, "as of" moves on and the mark moves to the next time. At local midnight it turns to the new day. [Tier 3]
- Resize the 4 × 2: wider and taller (about 4 × 3) adds the phase name line, the next event on two lines and the standstill line ("Minor standstill season from Nov 2032"); shrink to 2 × 1 gives the two compact lines. No text is cut off or smaller than about 11 sp at any size; on Android 11 or older too if a device is to hand. [Tier 3]
- 2 × 1: "Sun ↑HH:MM ↓HH:MM" and "Moon ↓HH:MM ↑HH:MM · NN%"; the arrows render (no boxes). [Tier 3]
- Tap the widget with the app closed: it opens on the sky view. With the app open on Settings (in the background): it comes forward on the sky view, not a second copy of the app; Back behaves as before. [Tier 3]
- Refresh arrow: "as of" updates within a second or two, no app opening. [Tier 3]
- Switch the current site in the app (site picker), add a skyline, or turn night vision on and off: within a few seconds the widget shows the new site / "skyline" / red-on-black (and back to white on navy). [Tier 3]
- Night vision on: the whole widget is red on black (text, refresh arrow, amber mark turned light red); legible in a dark room, nothing white. [Tier 3]
- Airplane mode, reboot the phone without opening the app: the widget shows today's values again after the boot (no "Open AstroTool"), and keeps updating the next day. [Tier 3]
- Change the phone's time zone (Settings › Date and time) with a site that has no zone of its own: the widget redraws in the new zone. [Tier 3]
- A fresh install with no site saved yet: the widget says "Open AstroTool to choose a site"; after choosing one in the app it fills in. [Tier 3]
- Battery: over a day with the widget placed, Settings › Battery shows no noticeable AstroTool use (about 10 redraws a day, no wake-ups); the app log (Settings › app log) has no SkyWidgets errors and the compute takes well under the 8 s limit (look for "SkyWidgets" lines). [Tier 3]

### Altitude graph and ephemeris (subagent W24, 2026-12-18; AltitudeGraphTests pass; Windows build compiles; the app was not run: it would use the owner's real data; DECISIONS.md "Altitude graph and ephemeris")
- Tools › "Altitude through the night": opens on the Moon, Night window of the sky's date; the graph shows twilight bands (civil, nautical, astronomical lighter than night), the 0° dashed line, the Moon's curve bright above the skyline and dim dashed below it, the skyline curve (brown) with its ± band where the skyline states one, hollow circles at level rise/set, a diamond at transit, amber dots at skyline crossings. Hour labels on the site's clock. [Tier 2]
- Tap anywhere on the graph: a dashed cursor and dot; the readout shows local and UT time, alt (and geometric), az, skyline ± and "clears by / hidden by / within the skyline's ±", the Sun's altitude; ◀ ▶ step one sample. Tapping a moment in the list moves the cursor there; "Sky ›" opens the sky at that moment with the object selected. [Tier 2]
- Pick the Sun (chip): the window switches to Day; pick a star by search (Sirius), then a deep-sky object (M42), Io, a faint star from the sky (tyc:…): each draws. "Compare with…" Venus adds a blue curve and its altitude in the readout; ✕ removes it. [Tier 2]
- Window chips: Day, 24 h (noon to noon), Custom (date and time + hours; 200 h says the graph is not drawn, the table still builds). ‹ day / day › step the date; "Sky's date" resets it. A BCE date (DateFields, 2500 BCE) draws with LMT hour labels and the ΔT shifts after the Moon's moments (minutes). [Tier 2]
- With a saved skyline the limb selector appears for the Sun and Moon; lower limb moves "Clears the skyline" later by about 2–3 min at mid-latitudes. Without a skyline: no selector, legend says "level horizon (no skyline saved)", no skyline moments. [Tier 2]
- Details sheet: every object shows "Altitude graph…" (stars and deep-sky also "Where visible…" below it, 6 px apart); it opens /altitude-graph on that object with "‹ Sky · Tools" links. [Tier 2]
- Ephemeris table: step select (1 min … 1 day), "Show table" lists up to 300 rows (dim = hidden by the skyline, amber = within its ±) in a box that scrolls both ways; "Share CSV" on Windows names astrotool-export-ephemeris.csv in the cache folder and "Show in folder" opens it; the file opens in a spreadsheet with "# " header lines, then the column row, numbers with "." decimals. [Tier 2]
- Layout at 360 × 760 and 411 × 860 portrait: no horizontal page scroll; the chart fills the card width, chips wrap. At 780 × 360 landscape the chart is about 60% of the screen height with the readout and moments beside it. [Tier 2]
- Android: "Share CSV" opens the share sheet with astrotool-export-ephemeris.csv (text/csv); sending it to Drive or mail gives the same file. The graph computes in under about 2 s on the phone for a night window (and a BCE night). Night vision: the bands still read as different. [Tier 3]

### Second review fixes (W23, 2026-12-18; all 1457 Core tests pass; Windows and Android builds compile; the app was not run: it would use the owner's real data; DECISIONS.md "Second review fixes")
- Backup while the stored field log does not read (a second Windows profile: put broken JSON under `measurements.v1` in preferences.dat with a good `measurements.v1.prev`): the app starts with "restored from its previous saved copy"; Back up everything says "Backup written (N sightlines…)" plus the note about the unreadable text; the ZIP has `unreadable/measurements.v1.txt`; Restore › Replace of that ZIP on a clean profile gives the N sightlines and the preview says the unreadable text is left out. [Tier 2]
- The "last backup" line right after that backup: "0 sightlines … not in it". [Tier 2]
- Restore onto "another device" (a second Windows profile, so a different `device.id.v1`) of a backup with a Sun-sight correction: the preview has "Sensor calibration … left out, because the backup was made on another device"; after Add and after Replace, Settings › Live sky shows this profile's own correction. Restore the same backup on the profile that made it: the correction comes back and the live sky uses it without a restart. [Tier 2] [Tier 3 for the phone: restore onto the phone a backup made on Windows]
- Restore while a save has failed (Windows: make preferences.dat read-only, record a sightline so the field log card shows "Not saved"): Restore from backup… shows "Not restored: the last save of the field log failed …"; Back up everything still works and its ZIP holds the unsaved sightline. Make the file writable, record another sightline (the warning goes), and the restore goes ahead; after it, the field log card shows no notice from before. [Tier 2]
- Sightline panel: From two points… › Use these; the picker shows "Two GNSS or surveyed points". Type over the azimuth: the picker goes back to the kind used before (e.g. Instrument reading) and the two-points option is gone from it; Save; the field-log row says that kind with no points. Change the Instrument field after Use these, close and reopen the panel: the kind is not two points. Use these, then pick Map by hand: the "From two points" note goes; Save: a Map row without points. [Tier 2]
- Field log › edit a two-points row with points › Measured with: Map › Save: the row's summary and the CSV have no point columns filled; the methods paragraph for it has no Vincenty sentence. [Tier 2]
- Settings › Backup › Kept copies…: after replacing a measured horizon with a terrain one, the list shows "horizon-<place>-… (replaced horizon survey, date, size)"; after a restore, the safety copy is listed too. Copy to the export folder / Share gives `astrotool-export-kept-…txt` (or the safety-copy ZIP) that opens; Show in folder selects the file (Windows). Back up everything: the ZIP has `kept/set-aside/horizon-…txt`. [Tier 2] [Tier 3: Share on the phone opens the share sheet with the text file]
- Unreadable sky options (second Windows profile: put `{"userLines":[{"valueDeg":"x"}]}` under `sky.options.v1` with a good `.prev`): the app starts with the previous options (my lines there); Settings › Backup shows "The sky options … could not be read; it was kept as …" and the file is under Kept copies; toggling a layer does not touch the set-aside file. [Tier 2]
- Instrument readings card with a broken `instrument.session`: the card opens empty with the warning that it was kept aside; typing a value saves a new session; the old text is in the set-aside file. [Tier 2]
- Restore › Replace from a backup whose sky options differ: the sky layers and my lines change at once; toggle a layer, restart: the restored lines are still there. [Tier 2]
- Field log › Export CSV with a two-points row: the last ten columns are the points' numbers; open the file in a spreadsheet and in QGIS (Add delimited text, X = point_to_lon_deg, Y = point_to_lat_deg): the foresight lands where it should; western longitudes read as negative numbers. [Tier 2]

### ΔT uncertainty as areas (subagent W25, 2026-12-18; DeltaTSpreadTests pass; Windows build compiles; the app was not run: it would use the owner's real data; DECISIONS.md "ΔT uncertainty as areas")
- Sky view at 1000 BCE (DateFields), Moon up: a faint pale band as wide as the Moon's disc runs behind it along its path, dotted centre line, a dot at each end, labelled "ΔT −1σ" (west end) and "ΔT +1σ" (east end, ahead of the Moon) when labels are on and the band is longer than about 40 px; the disc is drawn on top. Zoomed in, the Sun has a shorter yellowish band; planets get a thin band in their colour only where it is longer than 0.5′. [Tier 2]
- Same at 3000 BCE: the Moon's band is about 2.5° long (σ ≈ 2.5 h); at 1500 CE and today no bands at all. Run time at 1 h/s: the band follows the Moon without lag or flicker (recomputed every 10 sky minutes, moved onto the disc every frame). [Tier 2]
- Layers › "ΔT uncertainty (before 1000 CE)": on by default for a fresh install and for options saved before it existed; unticking hides the bands at once; the setting survives a restart and a backup/restore (it is in sky.options.v1). [Tier 2]
- Details sheet of the Moon at 1000 BCE: a "ΔT uncertainty" section with ΔT and its σ, "Place at this clock time: … along its path from ΔT −1σ to +1σ (−1σ: …, +1σ: … from the drawn place); … disc widths", "Rises <time>: ΔT −1σ: −… · ΔT +1σ: +… · azimuth …–…", the same for Sets, and the "Why" row. The Sun's sheet shows seconds for its rise and set; today's Moon has no such section. The wording matches the altitude graph's "ΔT +1σ: …" for the same moonrise (open "Altitude graph…" from the sheet and compare). [Tier 2]
- Tools › Historical eclipses, Babylon, 136 BCE, open the total eclipse of 15 April: under the path sketch "Path on a parallel with ΔT ± σ" says the path at 32.55° N lies between about 43.68° E and 47.53° E (centre 45.63° E) and over ΔT ± σ covers about 43.2° E to 48.0° E; "This place: Inside the path for all of ΔT ± σ (… chance 96 %)", matching the central-window row. Type 40 in Latitude: the sentence changes to that parallel (busy line while it works); "The place's latitude" puts it back. A 2000 BCE eclipse (σ hours): ranges tens of degrees wide; a partial eclipse shows no such section. [Tier 2]
- Phone: the bands draw without a frame-time jump (Settings › Record performance: frameBuild stays within a millisecond or two of a modern date's); the eclipse band appears within about 2 s. [Tier 3]

### Deposit bundle (W27, 2026-12-18; Android not compiled by this worker; DECISIONS.md "Deposit bundle")
- Android build compiles with the deposit bundle (FieldLogTransfer, SurveySetsPanel, SightlinePhotoService.ExportDepositAsync). [Tier 3]
- On the phone: Field log › Deposit bundle › Export opens the share sheet with `astrotool-export-field-data-deposit.zip`; with 30 or more photos it takes no more than a few seconds and the UI stays responsive; save it to Drive and unzip on a PC: `sha256sum -c checksums.sha256` all OK, the photos byte-identical to the app's copies. [Tier 3]

### Share this view (W28, 2026-12-18; ShareViewTests pass; Windows and Android builds compile; the app was not run: it would use the owner's real data; DECISIONS.md "Share this view")
- Sky view › Layers › "Share this view ›": the panel opens with Share picture, Copy view details, Copy view link and the paste field; ‹ goes back to Layers, ✕ closes. [Tier 2]
- Windows: Share picture saves `astrotool-export-sky-view.png` in the app cache and says where; "Show the picture in its folder" opens Explorer on it. The picture is the sky as on screen with a dark strip below holding five caption lines and the view link (wrapped after & signs), legible at 100 % zoom; nothing is cut off at the right edge. [Tier 2]
- Open that PNG in a tool that lists text chunks (exiftool, `pngcheck -t`, or Python `PIL.Image.open(p).text`): Title, Description (the legend text), Software, AstroTool.* fields (lat_deg, lon_deg, ut, jd_ut, az_deg, delta_t_s …, link); the ΔT key is an iTXt chunk and reads with its Δ; `pngcheck` reports no CRC errors. [Tier 2]
- Copy view details, paste into a text editor: five lines and "View link: astrotool://sky?v=1&…"; for a date in 2500 BCE the second line says "2500 BCE (astronomical year −2499), Julian calendar" with LMT and UT. [Tier 2]
- Paste field: paste the copied link (or the whole details block) after moving time and place, press Open: the sky goes back to the place (as a visit: "Viewing from … · ↩ my site" at the top; Settings › Saved sites unchanged), the time (paused), the direction and field, and the layers; the panel says what it did. A link with lat=95 is refused with a reason and nothing changes. Restart the app: your own layers are back. [Tier 2]
- Phone: Share picture opens the share sheet with the PNG; send it to yourself (e-mail or Drive, not a messenger that re-encodes) and check the text chunks survive. In camera mode the picture shows the sky drawing only, not the camera image. [Tier 3]
- Phone: tap an `astrotool://sky?…` link in an e-mail or a note (Gmail and Keep make the scheme tappable only in some versions; else paste it in the panel) with the app closed, then with the app open on Tools: AstroTool comes forward (one copy of the app in Recents, not a second one inside the mail app), shows the sky with the Share panel saying "Opened the shared view…". Back from the app, then reopen it from Recents: the link is not applied a second time. [Tier 3]
- Phone, live sky on: opening a link leaves the live sky so the view stays where the link points. [Tier 3]
- Phone: the home-screen widget still opens the sky view (the activity is now singleTask), and the share sheet, photo capture and file picker still return to the app. [Tier 3]

### Comfort settings (W29, 2026-12-18; Core tests pass; Windows build compiles; the app was not run: it would use the owner's real data; DECISIONS.md "Comfort settings")
- On the phone, portrait and landscape: Settings › Display › Text size Larger: Settings, Tonight, Tools and the details sheet read at the larger size with nothing cut off or overlapping; the bottom tabs, the landscape rail, the time bar and the round sky buttons are unchanged; the sky view's header line is a little larger and still clear of an open panel; Normal again looks exactly as before. [Tier 3]
- On the phone: Text size Larger, sky view: star, planet, line and azimuth-scale names are larger and do not overprint each other (fewer may fit). [Tier 3]
- On the phone: Colour-blind-safe colours on, sky view with Layers › Archaeo lines, paths, ecliptic, equator and a selected body's track: solar lines orange, standstills sky blue, Sun's path yellow, ecliptic purple, track vermillion, skyline blue-grey; with night vision on, everything is red as before; off again, the usual colours. [Tier 3]
- On the phone, live sky held still against a wall: Steady keeps the names still where Normal jitters; Quick follows faster; a slow turn under Steady still follows (lag under about 0.3°). [Tier 3]

### Meteor showers (W30, 2026-12-18; MeteorShowersTests and the Core suite pass; Windows build compiles; the app was not run: it would use the owner's real data; DECISIONS.md "Meteor showers")
- Events page, 30 days from 1 December 2026 at a northern site: a "Meteors" chip (on by default) and "Geminids peak" on 14 December and "Ursids peak" on 22 December with ☄, the detail line reading "ZHR 150 · 35 km/s · (3200) Phaethon · λ☉ 262.2° · active about 4 Dec–20 Dec. Before the nearest dawn: radiant …° up, Moon …% lit, up/down."; the line wraps cleanly on a narrow phone. The chip hides them. [Tier 2]
- Press "Sky ›" on a shower: the sky opens at the pre-dawn moment (Sun 18° down), paused, with nothing selected, and the radiant's constellation (Gemini for the Geminids) is where the altitude in the detail says. [Tier 2]
- Set the time to 500 BCE (or 2300 CE) and open Events: no shower lines, and the note "Meteor showers are listed only for 1800–2200 CE…" above the list; with the Meteors chip off the note is hidden. [Tier 2]
- Settings › Data and accuracy: the Meteor showers paragraph is there and reads correctly. [Tier 2]

### Third review fixes (W31, 2026-12-18; all Core tests pass incl. LinkLayersTests; Windows and Android builds compile; the app was not run: it would use the owner's real data; DECISIONS.md "Third review fixes")
- Phone: in the sightline panel start a camera capture for a sightline photo (or "📷 Add photo" after ●), press Home, then tap the AstroTool icon: the camera is still open and the photo arrives in the field log. Again, coming back by tapping the widget. Again with the restore and field-data import file pickers. [Tier 3]
- Phone: tap an `astrotool://sky?…` link in another app with AstroTool closed, then with it open (on Tools, and with the camera open above it): AstroTool comes forward with the Share panel saying "Opened the shared view…"; one AstroTool in Recents and no blank entry; the camera case shows what happens to the capture (expected: not closed). Back, then reopen from Recents: the link is not applied again. [Tier 3]
- Phone: open a link to another place, enter the live sky, tap ●, ☉ and Match horizon: each says it is refused while viewing another place; tap ↩ at the top: "Back at … The clock still shows …, paused." with Live time, which puts the clock back on live. Then ● records with today's date (Tools › Field log). [Tier 3]
- Phone or Windows: open a link with `layers=constellations,labels`, turn on the live sky (or change any layer), restart the app: your own layers are back, refraction included. The Share panel and Layers show "Some layers are as in a shared view…"; Keep these layers makes them yours across a restart; My layers puts yours back at once. A link made with refraction off says yours is kept. [Tier 2]
- Phone: leave the widget overnight: after midnight (within about 10 minutes, screen on) it shows the new day's rows; the header reads "as of <weekday> HH:MM". [Tier 3]

### Where visible with extinction (W32, 2026-12-18; WhereVisibleTests and the Core suite pass; Windows build compiles; the app was not run: it would use the owner's real data; DECISIONS.md "Where visible with extinction")
- Tools › Where visible, Canopus, 2000 BCE, at a sea-level site: under Boundaries a "Seen by the naked eye" heading and the line "Rises south of 36.0° N; seen by the naked eye south of 34.5° N (needs ≥ 1.3° altitude at k = 0.31; 35.3° N at k 0.24, 33.4° N at k 0.42)." (k depends on the site's height and latitude); "Assumptions" opens to the model, k source, observer and the ÷/× 1.33 rule. The k box is shown for any object with a magnitude, not only with "by magnitude" ticked; typing 0.2 moves the seen edge north and the line says "k as entered". [Tier 2]
- Pick a faint star handed over from the sky view (Tycho-2, V about 8): the line says it is too faint for the naked eye from anywhere and by how many magnitudes at the zenith; no NaN. Pick M31: the Assumptions add the point-of-light caveat. A deep-sky object with no magnitude shows "No magnitude listed…". [Tier 2]
- On a narrow phone the new lines wrap under the Boundaries column without widening the card. [Tier 3]

### On-target cue (W33, 2026-12-18; OnTargetTests and the Core suite pass; Windows and Android builds compile; the app was not run: it would use the owner's real data; DECISIONS.md "On-target cue (W33)")
- Phone, live sky held up: tap a bright star › details sheet › "Guide me here": the sheet closes, a box below the crosshair reads e.g. "↑ 3.2° left, 1.0° up to Vega" with the arrow pointing the way to turn; turning that way shrinks the numbers. [Tier 3]
- Phone: bring the star into the crosshair: one short buzz and the box turns green "● On target"; hold it there, wobbling at the edge: no second buzz; move well off (more than 1.5°) and back: it buzzes again. Try 0.5° and 2°: the radius changes and the choice is remembered after a restart. [Tier 3]
- Phone: Voice on: on arrival it says "On target. Azimuth …, altitude …" once, short; Voice off is silent; Stop mid-sentence stops guiding. Check also with no speech engine installed (nothing breaks, nothing shown). [Tier 3]
- Phone: sightline panel, type azimuth 270, altitude 0, "Guide me there" (live sky off): the live sky starts and guides to "az 270.0°, alt 0.0°"; across north (target 2°, phone at 358°) it says "4.0° right", not 356° left. [Tier 3]
- Phone: lay the phone flat (table chart): the box says "Hold the phone up to aim at …"; pick it up: guiding resumes (and buzzes if already on target). Turn the live sky off: the box goes; turn it on again: no box. [Tier 3]
- Phone, while visiting another place (a link): the cue still works; ● and ☉ are still refused. [Tier 3]
- Windows (no live sky without sensors): the details sheet and sightline panel show no "Guide me" buttons; on a Windows device with sensors, arrival shows the green mark with no buzz and no error. [Tier 2]

### Qibla presets (W34, 2026-12-18; QiblaTests and the Core suite pass; Windows build compiles; the app was not run: it would use the owner's real data; DECISIONS.md "Qibla presets (W34)")
- Windows: Layers › My lines › "Qibla directions…": a list of ten conventions, each with an azimuth to 0.1°, how it was found, where it was used and a source; at London for 2026 the great circle reads about 118.9° ("4,795 km to the Kaaba; on a sphere 119.0°"), the rhumb line about 133.7°, due south 180.0°, due west 270.0°; Canopus rising and setting read "none" and their Add buttons are greyed. [Tier 2]
- Windows: set the site to Cairo and the sky's date to 1000 CE: Canopus rises near 155.4° and sets near 204.6°, winter sunrise near 117°; change the date to 2026 and back: the solar and Canopus values move by hundredths and the note under the list names the year. [Tier 2]
- Windows: type a measured axis (e.g. 127) in "Measured axis": each row shows "(axis +x.x°)" signed measured minus convention, wrapping across north; clear it: the differences go. [Tier 2]
- Windows: "Add" on one row: it becomes "Added", a line appears in My lines with "Qibla · <convention> · <az>°", "Show my lines" turns on and the sky shows a labelled azimuth line from the horizon to the zenith at that azimuth (label a little above the skyline). "Add all" adds the rest that exist here, no duplicates. [Tier 2]
- Windows: edit a qibla line: Kind "Qibla" with a Convention list; switch Kind from Azimuth to Qibla: the preview shows the great-circle value (not an error about −90 to 90); Save keeps it; restart: the lines come back (saved with the sky options, `convention` in the JSON). [Tier 2]
- Windows, with a measured skyline at the site: the solstitial and Canopus azimuths shift from the level-horizon values (the detail says "on the measured skyline") and the drawn line matches the list. [Tier 2]
- Phone: the list scrolls in the My lines panel without overflowing at the narrow width; the source lines wrap. [Tier 3]

### Sweep-traced skyline (W35, 2026-12-18; SkylineTraceTests and the Core suite pass; Windows and Android builds compile; the app was not run: it would use the owner's real data; DECISIONS.md "Sweep-traced skyline (W35)")
- Phone, live sky with Camera on: a "Trace skyline" button beside "Match horizon"; in portrait the bar wraps to two rows rather than running off the screen. Tap it: the note reads "Tracing: … 0° traced" with Pause, Undo 5°, Finish, Cancel. [Tier 3]
- Phone: keep the crosshair on the skyline and pan slowly about 30°: a sky-blue line is drawn over the picture along the path of the crosshair, sitting on the real skyline, and the count climbs by about 0.5° per half degree panned. Go back over 10° of it, aiming a little higher: the blue line there moves to the new pass (latest pass wins). [Tier 3]
- Phone: Pause, pan away and back, Resume: nothing was added while paused. Undo 5°: the last 5° of line goes (after going back over a stretch, the earlier pass comes back). Pan quickly past 5° or more: the line breaks there and is not joined across. [Tier 3]
- Phone: Finish: a small graph (grey dashed = the profile now, blue = the trace) and a note giving the traced range(s), the point count, azimuth ± (about the heading-trust value shown in the compass panel) and altitude ±0.5° and up (more on steep skyline), what it replaces inside the range and by how much the altitude changes. Nothing is saved yet: Keep tracing goes back (paused), Discard drops it, Save saves it. [Tier 3]
- Phone: Save at a site with a terrain skyline: the toast names the range; the yellow outline now follows the traced line inside it and the terrain outside it; Settings › Horizon sources lists "measured by phone sweep (camera crosshair; heading: …; azimuth ±…)" over the traced range; the Sightline panel at an azimuth inside it says the source is the phone sweep with its ±. Trace the same stretch again and save: the sources list does not grow (the earlier sweep is dropped; a theodolite source is kept). Recompute the terrain skyline: the sweep is kept on top. [Tier 3]
- Phone: at a site with no profile, trace 20° and save: outside the traced range the horizon is level (0°), not a line joining the trace's ends round the back. [Tier 3]
- Phone: Cancel after tracing more than 5°: it asks "Discard the …° traced?" first. Close the camera mid-trace: the review opens (nothing lost); close the live sky mid-trace: the toast says it was discarded and nothing was saved. [Tier 3]
- Phone, while visiting another place (a view link): Trace skyline is refused with the "you are viewing …" message, as ● is; with the gyro heading chosen but not anchored: refused with "North is not set yet"; with the gyro drifting past ±25° during a trace: the trace pauses with the drift message. [Tier 3]
- Windows: no Camera button, so no Trace skyline button. [Tier 2]

### Rise azimuth through the year (W36, 2026-12-18; RiseAzimuthYearTests and the Core suite pass; Windows build compiles; the app was not run: it would use the owner's real data; DECISIONS.md "Rise azimuth through the year (W36)")
- Windows: Tools › "Sunrise and sunset azimuth through the year" sits below the altitude graph card; at Greenwich for 2026 (level horizon) the sunrise panel runs from about 49° (21 Jun) to about 128° (21 Dec), the sunset panel mirrors it (about 231° to 311°); "Eq", "Sol" and "XQ" ticks above the plots at 20 Mar, 21 Jun, 23 Sep, 21 Dec and the four cross-quarters; month initials J F M … along the bottom. [Tier 2]
- Windows: tap a graph: the readout gives the date, day number, sunrise and sunset azimuths and δ with the sunrise time; ◀ ▶ step a day; the white mark sits on both curves. [Tier 2]
- Windows: with a saved skyline at the site the intro says "over this site's saved skyline" and the curves move (sunrise later, so further south in the north on a raised eastern skyline); with none it says "level horizon". [Tier 2]
- Windows: add an azimuth My line (e.g. 60°) and a declination line (δ +10°): they appear as dashed coloured lines on the sunrise (and for the declination also the sunset) panel, labelled, and the list below gives "sunrise there on <date>, <date>"; a saved sightline at this site appears the same way, one at another site does not. [Tier 2]
- Windows: Moon's standstill limits on: four shaded bands labelled "Moon major N" etc., the major ones outside the Sun's curve, the panel widening to take them in; off: they go and the panel narrows. [Tier 2]
- Windows: Year 1582 shows 355 days with no jump in the curve; year −2999 (3000 BCE) puts "Sol" for June in mid-July (Julian) and the solstice sunrise further north than in 2026; Svalbard (78° N) shows gaps for the midnight sun and polar night with no line drawn across them. [Tier 2]
- Windows: "Share CSV" saves sun-azimuth-year.csv: the "# " header (site, calendar, ΔT, conventions, markers, Moon bands, each line with its dates), the column row, one row per day; "Show in folder" opens it. [Tier 2]
- Phone: both panels fit the narrow width, the tap columns are wide enough to hit, the line labels do not overflow, and a year takes about 2–3 s to compute without blocking the UI ("Computing…"). [Tier 3]

### Orientation statistics (W37, 2026-12-18; OrientationStatsTests and the Core suite pass; Windows build compiles; the app was not run: it would use the owner's real data; DECISIONS.md "Orientation statistics (W37)")
- Windows: Tools › Field log › Survey sets, a set with 5+ included sightlines: "Orientation statistics (n included)" opens to the Selection line (rules before/after the first sightline, counts, open/closed), the caution, the summary line ("n = …, mean az …° (95% CI …), R̄ = …; Rayleigh z = …, p …; Rao U = …°, p …"), the rows with hover titles, and the summary can be selected. [Tier 2]
- Windows: exclude a sightline with a reason: n drops by one in the statistics and the Selection line names the reason; include it again: back. [Tier 2]
- Windows: tick "Axial data": the summary says "(axial), mean axis a°/a+180°", the rose draws each structure at both ends with two mean spokes; untick: back. [Tier 2]
- Windows: rose diagram: north up, N/E/S/W and 30° labels outside the ring, petals in orange with hover counts, rings labelled with counts, the white mean spoke of length R̄ and the white 95 % arc just outside; 5/10/15° bins change the petals; "Equal-area petals" off makes small petals visibly smaller. [Tier 2]
- Windows: declination histogram: bars in 1/2/5° bins, Sun (yellow) and Moon (blue) lines labelled and hoverable; epoch 2500 BCE moves the solstice lines outwards (ε ≈ 24.0°) compared with 2026 (23.44°). [Tier 2]
- Windows: "Copy summary" and "Copy statistics (CSV)" put the line and the statistic,value,note table on the clipboard (pastes into a spreadsheet as three columns); "Methods paragraph" now ends with "Azimuths were summarised as … Results: n = …"; the GeoJSON export has astrotool.surveySet.orientationStatistics. [Tier 2]
- Windows: a set with 0, 1, 2 included sightlines: "No included sightlines yet", or the summary with "too few for the tests" and no interval; no errors. [Tier 2]
- Phone: the rose (max 360 px) fits the width, the histogram scrolls sideways in its frame like the curvigram, and the hover titles show on a long press. [Tier 3]

### Passage and light-box illumination (W38, 2026-12-18; PassageLightTests and the Core suite pass; Windows build compiles; the app was not run: it would use the owner's real data; DECISIONS.md "Passage illumination (W38)")
- Windows: Tools › "Passage and light-box illumination" after the gnomon card: edges style shows four rows (left/right az, bottom/top alt) each with a ± field; "Compute" with the defaults (136.1–138.9°, 0.9–3.2°) at a north-European site in the current year gives a lit-days line, the graph (yellow line, pale ± band, "Sol" mark), the table with local and UT times. [Tier 2]
- Windows: switch to "passage dimensions": nine rows with ±, and the "Edges from these" line updates on each change (e.g. width 1 → 2 m widens both az edges); Compute uses those edges. [Tier 2]
- Windows: at Newgrange (53.6947 N, 6.4755 W, local mean time) year −3199 with the default window: lit 3–23 January (Julian), about 8:48 local mean time, about 16 min (14–18), disc max 100 %, "ΔT … moves the times by up to about 32 s". [Tier 2]
- Windows: an empty window (right edge anticlockwise of the left, or top under bottom) gives the "window is empty" message and no result; Moon + whole year shows "Computing…" for a few seconds and then a result, UI not blocked. [Tier 2]
- Windows: "Share CSV" saves passage-light.csv with the "# " header (site, skyline, body, criterion, window with ±, ΔT, disc model), the column row and one row per day; "Show in folder" opens it. [Tier 2]
- Phone: the input grid (label, value, ±, unit) and the five-column table fit the narrow width without horizontal scrolling; a ±20-day Sun run takes about a second. [Tier 3]

### Venus cycle (W39, 2026-12-21; VenusCycleTests and the Core suite pass; Windows build compiles; the app was not run: it would use the owner's real data; DECISIONS.md "2026-12-21 Venus cycle card (W39)")
- Windows: Tools › "Venus cycle" after "Planetary phenomena": year with ‹ ›, span select (8 / 16 / 40 / 48 / 104 years with their 5 / 10 / 25 / 30 / 65 cycles), rule select with AV field, Maya correlation select, Site skyline (disabled without a saved skyline), ΔT ± σ; "Compute" shows "Working… n %" and then the result. [Tier 2]
- Windows: at Copán (14.84 N, 89.14 W) from 750, 16 years, arcus visionis: intervals table about 266 / 43 / 266 / 9 against 263 / 50 / 263 / 8 and Dresden 236 / 90 / 250 / 8; the stations table starts 14 Jan 751, 9.15.19.12.11, 10 Chuwen 9 Kumk'u; the 8-year table gives about 2919–2920 days (−1/0 · −2/−3 cal). [Tier 2]
- Windows: the horizon-extremes figure shows four coloured dot series with dashed solstice-Sun lines and year ticks; the extremes table bolds the span's extremes (evening north about 298.4° (+28.4) on 27 Apr 757). [Tier 2]
- Windows: switching the correlation and recomputing moves the Long Count / Calendar Round by the constant's difference; "Share CSV" saves venus-cycle.csv with the "# " header and 8 rows per cycle; "Show in folder" opens it. [Tier 2]
- Windows: 104 years with ΔT ± σ takes several seconds on the PC without blocking the UI; Cancel stops it. [Tier 2]
- Phone: the stations and extremes tables scroll inside their wrapper at the narrow width; a 104-year run finishes (expect tens of seconds) or can be cancelled. [Tier 3]

### Persistence audit (W40, 2026-12-21; PersistenceAuditTests and the Core suite pass; Windows build compiles; the app was not run: it would write the owner's real data; docs/research/persistence-audit-2026-12-21.md, DECISIONS.md "2026-12-21 Persistence audit (W40)")
- Windows, on a copy of the app data only (not the owner's): start the app once, close it; `Settings\preferences.dat.good` is there beside `preferences.dat` with the same bytes. Cut `preferences.dat` in half, start again: the field-log card shows "The app's settings file on this computer could not be read … kept as preferences.dat.bad-… put back from the copy made when the app last started", the field log and sky options are those of the last start, and the .bad file holds the cut bytes. [Tier 2]
- Windows, same copy: delete `preferences.dat` (keep `.good`), start: the "was missing … put back" notice, the log is back. Delete both: a first run, no notice. [Tier 2]
- Windows: MAUI 10.0.20's unpackaged Preferences really read `FileSystem.AppDataDirectory\..\Settings\preferences.dat` (the guard's path) and, on a file that does not parse, start empty (or throw): check once against the MAUI source or by starting with a cut file on a copy; if MAUI throws instead, the guard still runs first and the start-up succeeds. [Tier 2]
- Phone: night vision on and dimmer at 0.3, then (adb, debug build only) write `ui.night` and `screen.dim` as a wrong type into the shared_prefs XML and start: night vision off, dimmer off, no crash, AppLog has "NightVision.ReadSaved" / "ScreenDimmer.ReadSaved". [Tier 3]
- Phone: Settings › Saved sites shows the SiteStore load problems; on a debug build, cut `sites.v1.json` in half via adb run-as and start: sites from the backup, the "kept as sites.v1.json.unreadable-…" warning; two more site changes later the unreadable file is still there. [Tier 3]
- Phone: a sightline photo taken just before force-stopping the app is a whole JPEG after restart (the write is flushed before the move); a backup written and then the app force-stopped re-checks OK when picked for a restore. [Tier 3]
- Phone and Windows: other settings read on demand (ComfortSettings, ScreenSettings, SensorService modes, guide cue, sightline panel defaults) with a wrong-typed stored value: the screen that reads it falls back or shows the error boundary, not a crash loop (not changed by W40; check only). [Tier 2/3]
- A restore killed mid-way (Settings › Backup › Restore, force-stop during "Restoring…") on a copy: the safety copy is listed and restores the phone's data as it was (not changed by W40). [Tier 3]

### Sun/Moon on a landmark (W41, 2026-12-21; LandmarkDatesTests and the Core suite pass; Windows build compiles; the app was not run: it would use the owner's real data; DECISIONS.md "2026-12-21 Sun/Moon on a landmark (W41)")
- Windows: Tools › "Sun or Moon on a landmark" after the rise-azimuth graph: the landmark select lists the saved sightlines at this site and "typed below"; picking one fills azimuth, ±, altitude, ±; "Find the dates" shows "Searching…" then the bold summary line and the table (Date, Time, Off ′, ±, ΔT). [Tier 2]
- Windows: Stonehenge-like site, typed az at the June-solstice sunset (about 311.8° level), alt 0, ±0.5, width 0.5, Sun, first or last gleam, year −2499: one row about 8–19 Jul (Julian), ± about −5/+5, summary "Sun last gleams at the landmark on 8–19 Jul (±5 days …) in 2500 BCE". [Tier 2]
- Windows: switching Body to Moon sets Years to 19 and moves From year back 9; at a major-standstill azimuth the table fills with dates mostly marked ◆ around the standstill; switching back to Sun restores 1 year. [Tier 2]
- Windows: Sightline panel › "When does the Sun/Moon sit here? ›" opens the card without its own azimuth fields; changing the panel's azimuth or altitude clears the old result; "Find the dates" uses the panel's true azimuth and ±. [Tier 2]
- Windows: "Share CSV" saves sun-on-landmark.csv (moon-on-landmark.csv) with the "# " header and one row per rising; "Show in folder" opens it. Distance and width in metres fill the width (10 m at 1000 m → 0.573°). [Tier 2]
- Phone: the card's grid and the five- or six-column table fit the narrow width (the table scrolls in its wrapper); a 19-year Moon run finishes in a second or two without blocking the UI. [Tier 3]

## Tier 4: needs a source or the owner

Blocked on a book, a downloaded data set or an owner decision. Queue the questions for the owner with a default and keep working.

### North type and instrument readings (subagent, 2026-12-18)
- IGRF-14 declinations against NOAA's calculator once `AstroTool.Core/Data/igrf14coeffs.txt` is fetched (`scripts/fetch-igrf14.ps1`, owner's go-ahead for the download): at least London 51.5° N 0.0° on 1900-01-01 and 1950-01-01, Cahokia 38.66° N 90.06° W on 1923-05-01, Ur 30.96° N 46.10° E on 1930-01-01, and a date in 2026; pin each to 0.01° with the NOAA value's date and source; record the file's SHA-256 in Data/IGRF-SOURCE.md. [Blocked on: owner's go-ahead for the download]
- A Sun-sight reduction against a published worked example from a surveying text (hour-angle method), when one is at hand; now checked against Meeus and on built set-ups. [Blocked on: a surveying text]

### Telescope targets: showpieces list (2026-12-09)
- Data: a second look at the double-star figures against WDS and the variable ranges and periods against GCVS/VSX (owner or a second source). [Blocked on: Data second look (owner or a second source)]

### Vondrák precession in the engine (and the refit to 9501 BCE)
- Corrections by era against DE441 as fixed test rows (now only `ReportCheckSet`, which needs the downloaded samples): a few instants per era for Sun, Moon, Jupiter, Saturn, including 5000 BCE and 8000 BCE. [Blocked on: needs the downloaded DE441 samples (ReportCheckSet)]

### Pluto deep-time correction (Fable round 3)
- SUPERSEDED (era table replaced by the README table of 'DE441 fit extended' (`ReportCheckSet`, 1,310 instants, 11 eras)). As first written: By era against DE441 (needs the samples from `scripts/data/build_pluto_fit.py`; add a `ReportPluto` to `DeepTimeDiagnostics`): heliocentric separation at most 0.004′ for each era from 9551 BCE to 4050 CE; 9990–9551 BCE at most 1.8′; 4050–5000 CE at most 2.2′. [Blocked on: needs Horizons samples]
- Geocentric apparent Pluto against a Horizons observer table (RA/Dec, astrometric) at a few instants per era, including 3000 BCE and 8000 BCE: within 0.1′ (not measured; only heliocentric vectors were compared). [Blocked on: needs Horizons observer table]

### Tycho-2 faint stars (Fable round 3)
- Deep-sky markers at limit 10 (atlas mode shows objects to limit + 4): the zoomed view is not cluttered; decide whether to cap it. [Blocked on: owner decision: cap deep-sky markers at limit 10?]

### Historical eclipse tool (Fable round 4)
- Phone: time for 100 and 500 years of both kinds (PC: 2 s and 9 s); decide whether the 500-year cap should be lower there. [Blocked on: owner decision: lower the 500-year cap on the phone?] [2026-12-11 phone, Both, seen here: 100 years 3.2 s, 500 years 12.7 s, with progress; default suggestion: keep 500] [2026-12-21 PC re-measured, W42: Babylon, both kinds, 700 BCE on: Release 1.1 s for 100 years, 5.4 s for 500; so the phone runs this at about 1.4–1.6× the PC; docs/research/perf-budget-2026-12-21.md]

### Binary motions, ΔT lunar correction, grid culling (Fable round 5)
- All S10/S11 solar records through the eclipse tool: our window minus SMH's against year; refit `LunarCorrectionEndYear` and the coefficient (now from six epochs). [Blocked on: needs the SMH S10/S11 records (book) to refit]

### DE441 fit extended (Fable round 6)
- `DeepTimeDiagnostics.ReportCheckSet` with `ASTROTOOL_DE441_DIR` set to a fresh fetch reproduces the README table (1,310 instants, 11 eras). [Blocked on: needs a fresh DE441 fetch]
- New test wanted: Moon, Sun, Jupiter and Saturn against Horizons DE441 at one fixed instant in each new era (about 9800 BCE, 9000 BCE, 4500 CE, 7000 CE, 9900 CE), tolerances from the README table. [Blocked on: needs Horizons DE441 values]

### Normal Stars and close approaches (Fable round 7)
- Modern check against a published almanac (e.g. an IOTA/USNO lunar occultation of Antares or Regulus, a Venus–Jupiter conjunction in right ascension): times within a minute, separations within 0.01°. [Blocked on: needs a published almanac (IOTA/USNO)]

### Source check 2 (Opus round 9)
- Stephenson 2007 (JAHH 10, 211) table 2 reproduced with the shí clock, Daxing 34.27° N 108.90° E: 585 Jul 31 maximum "wei 5 kè" → sundial 14.32 h; 586 Dec 16 last contact "chen after 2 kè" → 7.72 h (as a range 7.60 ± 0.12 h the card's interval). ΔT near his 10,400 and 3,700/6,900 s (his Moon differs; expect ± 100 s or so). [Blocked on: needs Stephenson 2007 table 2 (book)]

---

## Merged duplicates

These lines were exact (or near-exact) copies of a line above; their text is kept inside the line named, so nothing is lost.

- [Radial velocities and space motion] "Heliacal rising of Sirius at Memphis, 3000 BCE and 2000 BCE (existing `StandstillHeliacalT" is merged into the line under [Binary motions, ΔT lunar correction, grid culling] (Tier 1)
- [ΔT refit and eclipse extras] "Rerun the tests pinned to UT dates before 755 CE (list under round 5): they move again, by" is merged into the line under [Binary motions, ΔT lunar correction, grid culling] (Tier 1)
- [Review fixes, eclipses/curvigram/zenith/sky] "Sightline panel while visiting a place from the eclipse tool: tap "↩ My site" in the panel" is merged into the line under [Sightline warning while visiting a place] (Tier 2)

---

## Counts and effort

| Tier | Checks | Of which SUPERSEDED | Rough effort |
| --- | --- | --- | --- |
| 0 data and machine | 34 (3 added 2026-12-12) | 1 | about half a day (read-only inspection plus a few loads of old saved files) |
| 1 Core unit tests | 258 | 24 | about 3 working days: 18 groups, roughly 1.5 h each, many already specified to the digit; the first hour is the stale pins |
| 2 Windows app | 224 (7 added 2026-12-16) | 9 | about 1.5 days for one person driving the Windows app (about 2 min per check; the long cards take longer) |
| 3 phone | 43 (28 left after the 2026-12-11 night run; 3 added 2026-12-12; 2 added 2026-12-16) | 1 | about half a day on the phone (cold starts and perf runs dominate); the Android compile is done (1.18.0 runs on the phone) |
| 4 source or owner | 11 | 1 | owner dependent; about 1 h per item once the source or answer is there |
| Total kept | 570 | 36 | about 7 working days all told |
| Merged duplicates (listed above) | 14 | | |
| Total accounted for | 584 | | the 569 checks in the file before triage plus 6 added 2026-12-12 (famous deep looks) and 9 added 2026-12-16 (Roman's first images) |

The table is the count at triage. Tier 1 on 2026-12-17: 7 lines left (5 [Tier 2] card checks, the Vondrák frame-cost timing, 1 SUPERSEDED). 2026-12-21: 6 (the Vondrák timing done by the W42 performance budget).
