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
`adb mdns services` and `adb connect` it. Another session shares the phone: message it before you install, restart or load the app, and again when you are done.
Standing permission covers installing the APK on the owner's phone; it does not cover uninstalling or clearing app data.

Tier order and why: Tier 0 can lose or corrupt the owner's data, so it runs first. Tier 1 is automated and cheap and turns many later UI checks into
regression tests. Tier 2 needs the Windows app. Tier 3 needs the phone. Tier 4 waits on a book, a download or an owner decision.
Checks that mention phone width inside a Tier 2 line can be tried first in the Windows window narrowed to 411 px, then confirmed on the phone in Tier 3.

---

## Tier 0: protects the owner's data and machine

Settings and save-file compatibility, anything that writes, moves or deletes files, network and download code, licences and credits.
Run these on a copy of the owner's settings and data where the check loads an old saved file; never on the only copy.

### Milky Way layer (subagent, 2026-12-09; offline renders of the map and of sky.js's painter looked right)
- Layers > Milky Way off/on works at once and is remembered after restart; default is on for an existing install.
- Settings > Data and accuracy shows the ESA/Gaia/DPAC CC BY-SA 3.0 IGO credit.

### Telescope targets: survey photo (subagent, 2026-12-09; unit tests already run: SurveyImageTests)
- Sheet for M31, M42, M57, Sirius, a faint HIP star: button reads "Survey photo (download, ~100 KB)"; no download until tapped.
- Tap: "Downloading…" then the image, "N′ across · north up, east left · DSS2 colour", and the credit line under it.
- Second tap on the same object (after reopening the sheet): button says "saved on this device" and the image shows with no network traffic.
- Airplane mode, cached object: image shows with "saved copy, shown offline"; uncached object: short "Needs internet" message, no crash.
- Pick another object while downloading: the old image never appears on the new object's sheet.
- Credit "Terms" link opens the STScI notice in the system browser (Windows and Android), not inside the app's web view.
- Cache dir `<CacheDirectory>/survey` stays under 50 MB after browsing many objects; terrain cache (`terrarium`) untouched.

### Match my sky, fainter stars, fade sliders (1.7.0, 2026-12-08)
- Sliders: moving redraws without saving; letting go saves; options saved by 1.6.0 load with both opacities at 100 %.

### Record performance switch (1.7.1, 2026-12-09)
- perf.log (file safety, run now-ish): append-only, never truncated, stops growing past 5 MB, one "==== launch" header per launch, survives a closed app; adb can `cat` it on a release build.

### Telescope targets: showpieces list (2026-12-09)
- Settings: "Telescope targets list" off by default (also for options saved by 1.7.x); on shows the chip in Search, off hides it; kept across restarts.

### Archaeo audit fixes (subagent, 2026-12-09; nothing run, compile only)
- `Measurements.ToCsv`: header ends `…,note,declination_moon_centre_deg,pressure_hpa,temperature_c`; a log saved before this change (no pressure/temperature in its JSON) loads with 1010 and 10.

### Vondrák precession in the engine (and the refit to 9501 BCE)
- `DeepTimeDiagnostics.WriteCoefficients` run from a git worktree writes that worktree's file, not the main checkout's.

### Tycho-2 faint stars (Fable round 3)
- SUPERSEDED (star count 314,330 -> 314,300 ('Missing bright stars restored'); re-read the header of the current file). As first written: `build_tycho.py` on the same downloads writes a byte-identical `tycho2.bin` (header says 314,330 stars; length = header + 16 x 9537 + 10 x stars).
- Default settings from a cold start: `tycho2.bin` is never requested (network log), `faintState` stays 0, first frame and `catalogBuild/Send` times as before; same with Match my sky at 6.0 and no reach.
- Settings: slider reaches 10.0 and its hint reads right; the credit paragraph for Tycho-2 shows; Layers > Match my sky reach text says "to magnitude …" up to 10 and "stars listed to 10.0 only" beyond.

### Missing bright stars restored
- Rebuild check: `build_sky_data.py` then `extend_stars.py` on fresh downloads give a `stars.csv` with the same set of rows (38 more than at e4df33d, none of the old 41,057 changed), sorted by V; `build_tycho.py` gives a byte-identical `tycho2.bin`.
- Settings > Data and accuracy: the Stars line names the licence, the changes and the fallback sources and wraps cleanly on the phone.

### Radial velocities and space motion (Fable round 4)
- Settings › Data and accuracy shows the Pulkovo / Bright Star Catalogue / Kervella credit paragraph.
- `python -I scripts/data/add_radial_velocities.py <dir>` run twice leaves `stars.csv` identical (git diff empty); `extend_stars.py` after it keeps the column.

### Sky view observing aids (Fable round 4)
- Settings saved by 1.10.1 (no `moonlight`, `fov…`, `instruments` keys) load with every old value kept, Moonlight on, the two seeded instruments and no outline; saving and reloading keeps an emptied instrument list empty; the read-only `fovW/fovH/fovRot/fovName` in the saved JSON are ignored on load.

### Binary motions, ΔT lunar correction, grid culling (Fable round 5)
- `python -I -X utf8 scripts/data/apply_binary_motions.py <dir>` run twice leaves `stars.csv` identical; after `add_radial_velocities.py` is run again it must be run again too (Sirius and 61 Cyg radial velocities).
- Settings › Data and accuracy: credit paragraph names Gaia DR3, Bond et al., FK5, Brandt 2021 and the Gaia acknowledgement.

### ΔT refit and eclipse extras (Fable round 6)
- `LocationService`: `VisitAsGuest` then `ReturnHome` restores the same `ObserverLocation` object and its horizon profile; nothing is written to preferences; `Set` during a visit clears it; a second `VisitAsGuest` keeps the first home; after an app restart the saved site is back.
- While visiting: Tools heading, Events and the Time systems card name the visited place; Settings still shows and saves the own site correctly after "↩"; starting and closing a guided tour during a visit comes back to the visit.

### Eclipse record statements (Opus round 8)
- `AstronomyService.Zone` for "LMT", "LAT", "UTC+03:00" returns the stand-in zone; Settings shows "LMT (LMT)" etc. for a visited typed place and saving there keeps the id.

### Sky view: true-of-date grid, instrument cycling, field stop (Opus round 10)
- Save-file: settings saved by 1.14.x (instruments without `fieldStopMm`) load with the same list and fields, no field stop shown (checked once in a console: old JSON → same labels, 6.5° and 2.1667°; a field-stop instrument round-trips, and its saved apparent field 52.02° gives a pre-field-stop build the same 2.1677°). Confirm in the app with a real saved profile.

### MUL.APIN and decans (Opus round 12)
- Settings: an old saved `sky.options.v1` (no `mulApin` key) loads unchanged with the layer off (console check done: all fields kept, round trip and switching on save correctly); confirm in the app after an update install.
- Sky view, Layers › MUL.APIN stars: on draws the figures in warm orange (firm solid, probable fainter, uncertain dashed with "?" after the name); off draws nothing and fetches nothing (network list shows no data/mulapin.json until switched on).
- Unit: `scripts/skycultures/build_mulapin.py` rebuilds mulapin.json byte-identical; every HIP in it is in stars.csv.

---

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

### Re-running the existing suite
Test file: dotnet test AstroTool.Core.Tests (no new file; re-pin tests that move)

- [Match my sky, fainter stars, fade sliders] SUPERSEDED (star-catalogue size now 41,205 rows (see 'Castor, γ Vir, Miras'); 248 tests is the 1.6.0 count). As first written: Rerun the whole Core suite (248 tests at 1.6.0): the star catalogue grew from 9,827 to 41,057 rows.
- [Archaeo audit fixes] Rerun `ArchaeoTests`, `HorizonProfileTests`, `MeasurementTests`, `StandstillHeliacalTests`, `HeliacalVisibilityTests`: defaults changed (star at 0° for arcus visionis, inverse-Bennett refraction, new CSV columns).
- [Radial velocities and space motion] Sightline matches (`Archaeo`): rerun existing tests; a declination for Arcturus or α Cen at an ancient epoch that was pinned to the old value needs re-pinning (α Cen moves 0.5° at 3000 BCE).
- [Radial velocities and space motion] Rerun the whole Core suite: `SkySceneTests`, `ShowpieceTests`, `ObjectInfo` tests touch the changed code (Catalog_has_the_naked_eye_sky_brightest_first is known stale: leave).
- [Binary motions, ΔT lunar correction, grid culling] Rerun the whole Core suite; expected to move with ΔT (re-pin after checking the size: Moon about 0.55″ per second of ΔT, Sun 0.04″): `AncientSkyJplTests`, `DeepTimeAccuracyTests`, `ArchaeoTests`, `StandstillHeliacalTests`, `HeliacalVisibilityTests`, historical-eclipse tests, anything built from a UT date before 755 CE. Tests built from TT are unaffected. Also logged as (ΔT refit and eclipse extras): Rerun the tests pinned to UT dates before 755 CE (list under round 5): they move again, by the difference of the two terms (25 s at 763 BCE = Moon 14″; 155 s at 3000 BCE = Moon 1.4′).
- [DE441 fit extended] Whole Core suite still passes with the refitted coefficients (`DeepTimeAccuracyTests`, `AncientSkyJplTests`, `ArchaeoTests`, eclipse tests): reference values from 6501 BCE to 3000 CE should move by a few hundredths of an arcminute at most; earlier ones by up to the era's accuracy (new segments there).
- [Castor, γ Vir, Miras] Normal Stars and close-approach tests that pin α Gem or γ Vir places or passages (ancient dates) still pass, or are re-pinned by up to the shift above.

### Archaeo, Heliacal, LunarExtremes, Measurements and the existing JPL tests
Test file: ArchaeoTests.cs, StandstillHeliacalTests.cs, HeliacalVisibilityTests.cs, MeasurementSaveCompatTests.cs, SkyEngineJplTests.cs (HorizonProfileTests, MeasurementTests, ShowpieceTests and JplHorizonsTests named in the notes do not exist)

- [Archaeo audit fixes] `Archaeo.RefractionForTrue(h − RefractionFromApparent(h))` returns `RefractionFromApparent(h)` within 0.01″ for h from −1.5° to 90°; 34.5′ at h = 0; within 0.1′ of Sæmundsson above 0°.
- [Archaeo audit fixes] `RefractionFromApparent(0, 751, 10)` = 25.6′ (pressure scaling); `PressureAtHeight(0)` = 1010, `(2430)` = 751 hPa.
- [Archaeo audit fixes] `Archaeo.RiseAzimuth` June solstice 2026, flat horizon: Stonehenge centre 49.69°, upper limb 49.25° (engine: 49.70°, 49.28°); Callanish 39.56° and 38.88° (engine 39.59°, 38.91°).
- [Archaeo audit fixes] `Archaeo.RiseAzimuth` major standstill north, Moon: Stonehenge 40.97°, Callanish 26.20° (the old geometric values were 40.26° and 24.80°).
- [Archaeo audit fixes] `Archaeo.Sightline` on the engine's Moon at moonrise 2025-03-07 at Callanish (az 25.99°, apparent altitude 0): `Moon.CentreDeg` within 0.03° of the geocentric declination; `DeclinationDeg` within 0.01° of the topocentric one.
- [Archaeo audit fixes] `Archaeo.Sightline` at the engine's upper-limb sunrise azimuth, altitude 0 (Stonehenge, solstice 2026): `Sun.UpperLimbDeg` within 0.02° of the Sun's declination; `Sun.CentreDeg` 0.23° more.
- [Archaeo audit fixes] `Archaeo.Sightline`: lunar matches carry the geocentric target declination (major-n = ε + 5.145°) and offset = target − `Moon.CentreDeg`; solar ones target − `Sun.CentreDeg`; `Detail` has both limb offsets.
- [Archaeo audit fixes] `Archaeo.Sightline`: a star match at an apparent altitude below its magnitude (in degrees) says it is not visible that low; above it, no remark.
- [Archaeo audit fixes] `Archaeo.Sightline` with pressure 751 hPa, 5 °C: refraction at 0.6° altitude is 21.0′ (27.8′ standard) and the declination 0.10° higher at Stonehenge's latitude, azimuth 49.95°.
- [Archaeo audit fixes] `Archaeo.TimeMidpoints`: 2026: May +16.47°, Aug +16.42°, Nov −16.19°, Feb −16.25°, mid-solstice +0.74°; 2000 BCE: +16.63°, +16.84°, −16.70°, −16.48°, +0.48°; 3000 BCE mid-solstice +0.27°.
- [Archaeo audit fixes] `LunarExtremes.Find` 2025: north +28.72° on 7 Mar, south −28.73° on 22 Mar; `ParallaxDeg` 0.90°–1.02°; rise azimuth equals `RiseAzimuth` with that parallax; at Callanish 7 Mar rise 25.74°.
- [Archaeo audit fixes] `Heliacal.Find` Sirius, Memphis, 2000 BCE (Julian): default (AV 9.9°, star at 0°) 18 July; AV 9°, 10°, 11° give 17, 18, 19 July; with `visibilityAltitude` 1 each is one day later; Alexandria 139 CE AV 9° gives 20 July.
- [Archaeo audit fixes] `Heliacal.Find` method text names the definition (true altitude 0°), or the variant when `visibilityAltitude` ≠ 0.
- [Refraction below −1°] RefractionAngle(Normal) equals Sæmundsson at ≥ −1°, is continuous at −1°, and within 1.2′ of Archaeo.RefractionForTrue from −1° to −2.5°; JplHor unchanged.
- [Refraction below −1°] sky.js refraction() equals the engine's RefractionAngle(Normal) to 0.01′ from −10° to 90°.
- [Binary motions, ΔT lunar correction, grid culling] Heliacal rising of Sirius at Memphis, 3000 and 2000 BCE (`StandstillHeliacalTests`, `HeliacalVisibilityTests`): rerun; Sirius is 2′ from where it was, dates should not move by more than a day. Also logged as (Radial velocities and space motion): Heliacal rising of Sirius at Memphis, 3000 BCE and 2000 BCE (existing `StandstillHeliacalTests` / `HeliacalVisibilityTests`): rerun; dates may move by at most a day, re-pin only after checking the direction.
- [Binary motions, ΔT lunar correction, grid culling] `SkyEngineJplTests` Sirius row passes its own proper motion (Hipparcos): unaffected; confirm.

### Babylonian calendar, zodiac, planetary phenomena, Goal-Year, Saros
Test file: new BabylonianCalendarTests.cs, PlanetPhenomenaTests.cs, GoalYearTests.cs and SarosSchemeTests.cs

- [Lunar crescent and Lunar Six] Goal-Year SE 194 for SE 176 month I: month begun 17 Mar 136 BCE gives ŠÚ d14, na d15, ME d15, GE₆ d16 (days exact).
- [Babylonian calendar and planetary phenomena] `BabylonianCalendar.Label(-32464 + n)` for every month of P&D's table (626 BCE – 76 CE) gives P&D's year, month and VI₂/XII₂ (harness: 8,670 of 8,670).
- [Babylonian calendar and planetary phenomena] `BabylonianCalendar` (Schoch) day 1 against P&D's day 1 minus one (their Julian date follows the evening): same day in ≥ 93 % of months, never off by more than 2 (harness: 8,114 same, 439 a day early, 115 a day late, 2 by two days).
- [Babylonian calendar and planetary phenomena] `DateOf` at random instants in the table: day, month and year as P&D (harness 93.4 % of 3,000); a time 10 min after a Babylon sunset belongs to the new day, 10 min before to the old one.
- [Babylonian calendar and planetary phenomena] `DateOf`: 23 April 568 BCE noon = 1 I Nebuchadnezzar II 37; 3 April 311 BCE = 1 I SE 1; 20 Sept 331 BCE 22h = 14 VI Darius III 5 (P&D; the Diary BM 36390 says 13).
- [Babylonian calendar and planetary phenomena] `YearInfo`: SE −134, −115, −73 Addaru II, −72 none (P&D's departures from the cycle); SE 387+ basis Cycle; SE −315 basis Estimated; CycleIntercalation(1)=12, (18)=6, (2)=null.
- [Babylonian calendar and planetary phenomena] Before 626 BCE every year has 12 or 13 months and Nisannu's conjunction lies 8.4 days before to 21.1 after the equinox; across 626 BCE the months run on without a gap or a repeat.
- [Babylonian calendar and planetary phenomena] `PlanetPhenomena.Find` stations and oppositions 2024-25 (London): Mars Φ 2024-12-06 23:33, ☍ 2025-01-16 02:37, Ψ 2025-02-24 02:01 UT; Jupiter Φ 2024-10-09, ☍ 2024-12-07 20:57, Ψ 2025-02-04; Saturn ☍ 2024-09-08 04:33; Venus Φ 2025-03-02, inferior ☌ 2025-03-23 01:05, Ψ 2025-04-13; within 10 min of a published almanac.
- [Babylonian calendar and planetary phenomena] `PlanetPhenomena.Find` at Babylon, arcus visionis: Saturn Γ SE 126 on 21 XII (record 22, ideal 21); Venus Γ SE 192 within 5 days of 25 I; every outer-planet synodic period yields Ω, ☌, Γ, Φ, Θ, ☍, Ψ in that order.
- [Babylonian calendar and planetary phenomena] Mercury, physical rule: an apparition with no visible day returns a row with the "not seen" note (no time, no Babylonian date) rather than nothing.
- [Babylonian calendar and planetary phenomena] `HeliacalPhysical.Find` after the OneTwilight refactor gives the same results as before for Sirius 2025 at Alexandria and Venus 2026 (the existing heliacal tests).
- [Zodiac and Goal-Year texts] `BabylonianZodiac.Place` of Spica (hip 65474, `CloseApproaches.EclipticOfDate`) on 1 Jan −100: Britton 29°15′ ± 0.2′ of ABSIN, Huber 29°08′ (Swiss Ephemeris docs: 29°15′02″, 29°07′59″); at year 0 Britton 29°15′.
- [Zodiac and Goal-Year texts] `BabylonianZodiac.OffsetDeg`: Britton 3.20° at year 0 and 4.58° at −100; Huber 3.084° at year 0 and 4.467° (4°28′) at −100; `Place` wraps 359.9° + offset into ḪUN and returns Sign 0–11.
- [Zodiac and Goal-Year texts] `GoalYear.Phenomena` with `GoalYearCorrection.None`, goal years SE 60–120 at Babylon, arcus visionis: modal Δ Jupiter 0, Venus −4, Mercury −1, Saturn −6, Mars +6 days (Gray 2009 table 6.1: +1, −3, −1, −6, +6).
- [Zodiac and Goal-Year texts] `GoalYear.Passages`, SE 60–100: modal Δ Jupiter (83) −8, Venus −2, Mercury −1, Saturn −13, Mars (47) +13 (Gray: −7, −1, −1, −15, +14).
- [Zodiac and Goal-Year texts] Month shift share over SE 60–120: Venus and Mercury 5–6 %, Jupiter 71 years 15 %, Saturn 29 %, Jupiter 83 years about 41–44 % (Gray ch. 6: 6 %, 17 %, 28 %, 44 %).
- [Zodiac and Goal-Year texts] `BabylonianCalendar.MonthLunation`: Nisannu of SE 1 = `NisannuLunation(1)`; in an Addaru II year month 12 intercalary = month 12 + 1; asking VI₂ of a year without one gives VI.
- [Zodiac and Goal-Year texts] `BabylonianDate.Lunation` equals the lunation `DateOf` found (its MonthStart is `MonthOf(Lunation)`'s sunset).
- [Zodiac and Goal-Year texts] `PlanetPhenomena.DeltaTDayShifts` at Babylon, arcus visionis: −300…−280 (σ 119 s) no visibility moves; −1500…−1480 (σ 1,869 s) 3–5 % move by one day, none lost.
- [Goal-Year Moon sections] `GoalYear.PredictMonth` on numbers: ŠÚ 4, na 3, (ŠÚ+na 7) → ŠÚ 6;20 na 0;40, same days; na 2 (third 2;20 > na) → ŠÚ 0;20 na 8;40, both a day later; na equal to the third → both 0, "no ŠÚ or na".
- [Goal-Year Moon sections] `PredictMonth`: NAN 12 with (ŠÚ+na)₋₆ 9 → 9 < 10, so NAN 18, `NanAddition` true, every other day of the month one less; NAN 14 → 11, days kept.
- [Goal-Year Moon sections] `PredictMonth`: KUR 15 with (ME+GE₆)₋₆ 12 → 19, normal (19 − 12 < 10); KUR 25 → 29 − 12 = 17 ≥ 10, so corrected to 17, day + 1.
- [Goal-Year Moon sections] `PredictMonth.PreviousMonthDays` = old length + (this month's addition) − (previous month's addition): 29 + 1 − 0 = 30.
- [Goal-Year Moon sections] `GoalYear.Moon(194, Babylon)`: Rows run I … XII₂ SE 194; sources XII₂ SE 175 and I–XII SE 176 (as LBAT 1285); Sums VII–XII SE 175.
- [Goal-Year Moon sections] `GoalYear.Moon(194)` sums: VII 175 ŠÚ+na 16.97, ME+GE₆ 7.86 … XII 175 7.07, 13.75 (± 0.05; LBAT 1285: 15, 8 … 8;40, 14;30).
- [Goal-Year Moon sections] `GoalYear.Moon(194)` sources: I SE 176 begins the evening of 16 April 136 BCE, NAN 23.2, ŠÚ 14: 4.95, na 15: 2.68, ME 14: 14.37, GE₆ 15: 0.26, KUR 27: 15.69.
- [Goal-Year Moon sections] `GoalYear.Stats` over goal years SE 100–140 at Babylon: day 1 as predicted in 444 of 507 months; there ŠÚ/na days 96 %, ME/GE₆ 97 %, KUR 87 %; same-day median |Δ| 0.3–0.6 UŠ (PC: 15 s for the 41 years).
- [Goal-Year Moon sections] `GoalYear.Eclipses(194)`: lunar 14 XII₂ SE 175 8.7 fingers, solar 28 XII₂ SE 175 total at Babylon (15 Apr 136 BCE), lunar 14 VI SE 176 9.9 fingers dated by the night (onset before sunset); each recurs 223 lunations later in I, I, VII SE 194.
- [Goal-Year Moon sections] `GoalYear.HorizonTime`: a lunar onset 64 UŠ before sunrise reads "64 UŠ before sunrise"; a daytime instant "by day, … after sunrise".
- [Goal-Year Moon sections] `GoalYear.DateOfEclipse`: a lunar eclipse beginning by day is dated by the day that begins at the next sunset.
- [Saros scheme and text comparison] Unit: `SarosScheme.Offsets` = 0, 6 … 42, 47 … 83, 88 … 130, 135 … 171, 176 … 218, and 223 to the next row 1; group starts 1, 9, 16, 24, 31.
- [Saros scheme and text comparison] Unit: the Early phase reproduces Brack-Bernsen & Steele 2005 table 1 (912 cells: 910 same column/row, 901 same date; the rest are the slips and midnight cases in DECISIONS).
- [Saros scheme and text comparison] Unit: Early −746 … −255 at Babylon misses exactly 10 umbral lunar eclipses, 4 of them seen (−339 Sep 29, −321 Oct 11, −285 Nov 2, −281 Feb 25).
- [Saros scheme and text comparison] Unit: the Saros Canon phase gives Steele 2000 table 3 (37 of 38; its first row is −422 Sep 17, not Jul 20) and does not list −422 Aug 19 or −408 Nov 11.
- [Saros scheme and text comparison] Unit: the inferred c. −250 phase: −248 Apr 19 is row 31 (5 months), −245 Sep 11 row 38; no eclipse missed −278 … −195.
- [Saros scheme and text comparison] Unit: `SarosScheme.SolarFrom` puts solar row 1 at the new moon before lunar row 35 of the cycle before; solar cycle numbers equal the lunar ones.
- [Saros scheme and text comparison] Unit: `GoalYear.ParseSexagesimal`: "4;10" 4.1667, "1,20" 80, "1,20;30" 80.5, "4.17", "½", "-2;30"; "4;1x" null.
- [Saros scheme and text comparison] Unit: `CompareText` on the LBAT 1285 lines (scratchpad saros11/lbat1285.txt) gives the DECISIONS sums (−1.97 … +1.60 UŠ) and day Δs.
- [Saros scheme and text comparison] Unit: round trip: lines written from computed phenomena and passages of SE 176 come back with Δ 0 and day Δ 0 (harness mode roundtrip).
- [Saros scheme and text comparison] Unit: `GoalYear.FindNormalStar`: "β Gem", "beta Geminorum", "η Tauri", "#12", a part of the Babylonian name; comments "# …" and " // …" ignored, "#12" kept.
- [Review fixes, Babylonian tools] Unit: `SarosScheme.SolarFrom` gives the Babylon local Julian date of the true new moon of solar row 1 (early: −748 Mar 13; canon: −416 May 1; revised250: −264 Mar 3), not the day after; `AnchorLunation` of the result unchanged.
- [Review fixes, Babylonian tools] Compare with a text: "XII2 175 NA 11" is read as NAN (same row as "NAN 11"); "XII2 175 na 11" and "Na" stay the full-moon na.

### Curvigram
Test file: new CurvigramTests.cs

- [Curvigrams] Paste the 37 RugglesRSC declinations (skyscapeR 0.2.2 `data/RugglesRSC.rda`) as "name, dec" with ± δ 2 and latitude 57, horizon for δ rows 0, untick all saved rows, 2,000 runs, seed 1: p 0.0005, z-peaks about −30.0° (10.7σ) and −17.0° (1.1σ), as the console check.
- [Curvigrams] Paste the field log's own CSV (Copy as CSV) into the box: same rows and δ as the saved ones (rows read by header).
- [Curvigrams] Paste with semicolons and decimal commas ("A;112,5;0,5;1,2;0,2") and with tabs from a spreadsheet; a bad row gives "Line n: …" and the rest still load.
- [Curvigrams] Target lines at 2026 and 2500 BCE (lat 57, horizon 0, centre): June solstice +23.44 / +23.97, mid-points +0.74 / +0.38, major standstill N geocentric +28.58 / +29.12 and seen +27.68 / +28.21 (console values).
- [Review fixes, eclipses/curvigram/zenith/sky] Curvigram paste: tab-separated rows with decimal commas ("Temple 1<TAB>112,5<TAB>0,5<TAB>1,2<TAB>0,2", as a spreadsheet copies on a German or French system) give az 112.5, alt 1.2; comma-separated and semicolon lists unchanged.

### DeltaT and DateReliability
Test file: DeltaTTests.cs (new DateReliabilityTests.cs for `DateReliability`)

- [Date-range warning] SUPERSEDED ('0 from −720' and '3,900–4,100 s' replaced by 'Source check of from-memory values' (0 from −500; 3,700–3,760 s)). As first written: `DeltaT.ExtrapolationSigmaSeconds`: 0 from −720 to 2019; 1,500 years out gives 3,900–4,100 s (Huber's "1 h"); grows with distance on both sides.
- [Date-range warning] `DeltaT.CautiousSigmaSeconds` equals `SigmaSeconds` inside −720…2019 and is never smaller outside; both ΔT models; continuous at −720 and 2019.
- [Date-range warning] SUPERSEDED (values replaced by 'Source check of from-memory values' (−1000 → 622 s, −3000 → 8,978 s ...)). As first written: Values by year (SMH): −1000 → 700 s, −2000 → 3,000–3,150 s, −3000 → 8,200–8,600 s, −5000 → 7.1–7.5 h, 3000 → 1,800–2,100 s.
- [Date-range warning] SUPERSEDED (Outside levels at −9501 and 3001 replaced by 'DE441 fit extended' (Outside only beyond −9998 / 9999)). As first written: `DateReliability.Describe(year)` levels: 2026 Ok, 1 BCE (0) Ok, −1000 Ok, −1500 Caution, −3000 Caution, −9500 Caution, −9501 Outside, 3000 Caution, 3001 Outside.
- [Date-range warning] SUPERSEDED (caution start now about 1130 BCE and 2600-2700 CE ('Source check of from-memory values')). As first written: The caution starts between 1350 and 1250 BCE and between 2550 and 2700 CE (σ crosses 900 s once on each side).
- [Date-range warning] SUPERSEDED (the 9501 BCE boundary is gone after 'DE441 fit extended'). As first written: `Describe(SkyTime)` uses the calendar year shown to the user: 31 Dec 9501 BCE and 1 Jan 9502 BCE (Julian) fall on different sides.
- [Date-range warning] SUPERSEDED (σ at −3000 is now 8,978 s: about 37.5° and 1.4°). As first written: RotationDeg = σ h × 15.041 and MoonDeg = σ h × 0.549 (−3000: about 35° and 1.3°).
- [Date-range warning] Wording: years print as BCE through `AstroCalendar.YearText` ("9501 BCE", "3000 CE" in the span text); numbers use invariant culture under a comma-decimal culture.
- [Date-range warning] σ ≥ 12 h (before about 6300 BCE): the detail says the time of day is not known and gives no rotation figure.
- [Date-range warning] Pluto: the caveat appears for years < 1 only, and nowhere when `PlutoCaveat` is null.
- [Date-range warning] Ok dates: `Badge` and `Message` empty; Details still filled.
- [Date-range warning] `Describe(new SkyTime(NaN))` does not throw.
- [Date-range warning] `DateReliability.Span`: 0.05 → "0.05 s", 40 → "40 s", 1500 → "25 min", 8400 → "2.3 h", 100000 → "1.2 days".
- [Source check of from-memory values] `DeltaT.ExtrapolationSigmaSeconds` reproduces NASA's Table 3 (Espenak & Meeus after Huber) for the past: −1000 → 622 s, −1500 → 1,900, −2000 → 3,732, −2500 → 6,094, −3000 → 8,978, −3500 → 12,378, −4000 → 16,291 (± 1 s); 0 from −500 to 2019; 3000 → 1,841 s.
- [Source check of from-memory values] Supersedes under "Date-range warning (Fable round 3)": "0 from −720 to 2019" (now 0 from −500; 173 s at −720) and "1,500 years out gives 3,900–4,100 s" (now 3,700–3,760 s).
- [Source check of from-memory values] `DeltaT.CautiousSigmaSeconds` still equals `SigmaSeconds` from −720 to 2019 for both ΔT models (Huber's figure between −720 and −500 stays below each).
- [Source check of from-memory values] Supersedes the values by year (SMH): −1000 → 700 s, −1500 → 1,900 s, −2000 → 3,732 s, −3000 → 8,978 s, −5000 → 7.0–7.2 h, 3000 → 1,800–1,900 s.
- [Source check of from-memory values] `DateReliability.Describe(year)` levels: −1100 Ok, −1150 Caution, 2600 Ok, 2700 Caution (SMH model); the levels listed under "Date-range warning" are unchanged (−1000 Ok, −1500 Caution).
- [Binary motions, ΔT lunar correction, grid culling] SUPERSEDED (values replaced by 'ΔT refit and eclipse extras' (33.3, 89.9, 96.7, 164.2, 591.9 s)). As first written: `DeltaT.LunarEphemerisCorrection`: 0 at 755 and after, 0 for NaN; 42.0 s at −135, 113.4 s at −708, 122.0 s at −762, 207.2 s at −1222, 746.9 s at −2999; continuous with zero slope at 755.
- [Binary motions, ΔT lunar correction, grid culling] `DeltaT.Seconds(m, ut)` = `PublishedSeconds(m, ut)` + correction for both models; `StephensonMorrisonHohenkerk(year)` unchanged (`SMH_matches_the_published_table`, one line edited, still passes).
- [Binary motions, ΔT lunar correction, grid culling] TT→UT inversion converges across 755 CE and at −3000 for both models (`AstroTime` round trip, existing DeltaTTests).
- [DE441 fit extended] New test wanted: `DateReliability.Describe(-9998)` and `Describe(9999)` are not `Outside`; `Describe(-9999)` and `Describe(10000)` are; the details for −9998 quote Moon 2.4′ and Jupiter and Saturn 4.8′, for 9000 quote 0.4′ and 1.5′.
- [ΔT refit and eclipse extras] `DeltaT.PublishedSeconds` unchanged for both models at −2000, −708, 0, 755, 1600, 2000; `ExtrapolationSigmaSeconds` and `CautiousSigmaSeconds` unchanged (compare with 1.11.1).

### Historical eclipses (HistoricalEclipses)
Test file: new HistoricalEclipsesTests.cs (fixtures from DECISIONS; ΔT shift checks beside DeltaTTests.cs)

- [Historical eclipse tool] SUPERSEDED (window now 11,256–12,179 ('ΔT refit and eclipse extras')). As first written: `HistoricalEclipses.Find` at Babylon (32.542°N, 44.421°E), 136 BCE: one solar eclipse on 15 Apr, total at nominal ΔT, one central window 11,258–12,181 s (± 5 s), probability over 0.95, maximum at 08:26 sundial time with the Sun 35° up.
- [Historical eclipse tool] Same at Nineveh (36.36°N, 43.15°E), 763 BCE: 15 Jun eclipse partial 0.983 at nominal, central window 21,868–23,686 s; summary says "not total unless ΔT is 2.3σ".
- [Historical eclipse tool] SUPERSEDED (Qufu window now 20,266–21,200 ('ΔT refit and eclipse extras')). As first written: Ugarit 1223 BCE (window 30,857–31,702 s), Qufu 709 BCE (20,282–21,217 s), Chang'an 181 BCE (11,828–12,751 s), Carbondale 2017 (total, 2 min 42 s ± 2 s, magnitude 1.0315).
- [Historical eclipse tool] Sign of the ΔT shift: for δ = −2000, 0, +1500 s, `SolarAt(site, t, δ)` and the engine's `SearchLocalSolarEclipse` inside `DeltaT.ShiftOnThisThread(δ)` give the same type, first/last contact within 1 s, Sun altitude within 0.02°.
- [Historical eclipse tool] `DeltaT.ShiftOnThisThread`: `Seconds(ut)` rises by the shift inside the scope and returns to the model after dispose; nested scopes restore in order; another thread sees no shift; `Seconds(model, ut)` and the sigma functions are unchanged.
- [Historical eclipse tool] Each variant's `DeltaTSeconds` = nominal + n σ and `SiteShiftDeg` = −0.0041781 × shift; every moment's UT is the nominal UT minus the shift; mean time − sundial time = minus the equation of time at that date.
- [Historical eclipse tool] Magnitude and obscuration: partial case against `SearchLocalSolarEclipse` (obscuration within 0.001); total gives obscuration 1 and magnitude > 1; annular magnitude < 1 and obscuration = magnitude².
- [Historical eclipse tool] Sunrise/sunset case: 585 BCE at 40°N 34.5°E has a Sunset row between maximum and last contact at nominal ΔT; an eclipse with maximum below the horizon reports `Seen` partial with `SeenMagnitude` below `Magnitude` and the row "Largest phase seen".
- [Historical eclipse tool] An eclipse wholly at night at the site: `Type` not None, `Seen` None, summary "Sun below the horizon"; hidden by "Seen here only".
- [Historical eclipse tool] Central window clipped by the horizon carries "sunrise" or "sunset" and the Sun's airless altitude at mid-eclipse at that end is −0.83° ± 0.05°.
- [Historical eclipse tool] A narrow path (a hybrid eclipse, width under 10 km) still yields a window (the 20 s scan plus refinement does not step over it).
- [Historical eclipse tool] Lunar: 721 BCE 19 Mar at Babylon is total, umbral magnitude 1.53, U1 19:47 and U4 23:33 mean time, all contacts up at all five ΔT; 2025 Mar 14 at New York: greatest 06:58:46 UT, umbral 1.184.
- [Historical eclipse tool] Lunar eclipse in progress at moonrise: summary says "Moon rises eclipsed, between …", altitude cells of the contacts before moonrise are in brackets, and `MaxUpWindows` ends where the Moon's airless altitude at maximum is −0.83°.
- [Historical eclipse tool] Moon's altitude at a lunar maximum for ± 2σ equals the altitude computed inside `DeltaT.ShiftOnThisThread` at the true site to 0.001°.
- [Historical eclipse tool] `Find` returns eclipses sorted by time, none outside [from, to]; cancelling the token throws `OperationCanceledException` promptly; progress rises to 1.
- [Historical eclipse tool] No exception for a century at 89.9°S, at 78°N, at longitude 179.99°, at 9500 BCE and at 3000 CE (ran clean in the harness; make it a test).
- [Source check of from-memory values] Historical eclipses: 1223 BCE at Ugarit, σ = 1,119 s (was 700); central window 30,857–31,702 s unchanged, so total lies between +1.2σ and +2.0σ and not at exactly +2σ.
- [ΔT refit and eclipse extras] Refit regression (as a test): central windows of the 14 printed-site records of SMH 2016 (DECISIONS table, rows marked *) within 25 s of the "Ours" column; e.g. 761 Chang'an 1,710–3,282, 1124 Novgorod 977–2,703, 1361 Songjiang 514–1,774.
- [ΔT refit and eclipse extras] `HistoricalEclipses.Constrain`, 136 BCE Babylon (32.55° N 44.42° E): Total → 11,256–12,179 (± 2 s, equals `CentralWindows`); NotCentral → below 11,256 and above 12,179, open at both ends of the search; MagnitudeAtLeast 0.9 → 9,639–14,242 (± 5 s).
- [ΔT refit and eclipse extras] Same eclipse, Timed: first contact 1.6 h after sunrise ± 1 min → 12,562–12,675; ± 0.25 h → 11,784–13,473; maximum at sundial 8.43 h ± 0.1 h → 11,679–12,285; widths = 2 × allowance × 3,600 s within 8 %.
- [ΔT refit and eclipse extras] `Intersect`: 1133 Reichersberg (48.34, 13.37) total ∩ Augsburg (48.37, 10.90) total = 535–1,157 s; an empty set with anything is empty; open flags survive only where the open end is the surviving end.
- [ΔT refit and eclipse extras] Solar RoseEclipsed/SetEclipsed: Babylon −321-09-26 set eclipsed 13,401–18,010; −280-01-30 rose eclipsed 12,379–17,263; the other of the pair gives no range.
- [ΔT refit and eclipse extras] Lunar RoseEclipsed/SetEclipsed: Babylon −694-05-01 set eclipsed up to 19,920 s (open below); −189-08-23 rose eclipsed up to 13,230 s; a penumbral eclipse uses P1/P4.
- [ΔT refit and eclipse extras] Lunar Timed: U1 at N hours after sunset ± t gives a range 2 t × 3,600 s wide whose centre moves about 3,600 s per hour of N; a contact the eclipse lacks (U2 of a partial eclipse) gives no range.
- [ΔT refit and eclipse extras] A kind that does not apply (Total for a lunar eclipse; anything central for a partial solar eclipse) returns an empty list, no exception; cancelling mid-sweep throws `OperationCanceledException`.
- [ΔT refit and eclipse extras] A timed statement checked against `DeltaT.ShiftOnThisThread`: with the shift set to a value inside the returned range the engine's own contact and sunrise at the true site differ by the stated hours within the allowance; just outside, not.
- [ΔT refit and eclipse extras] `HistoricalEclipses.CentralPath`: 136 BCE around Babylon, the left/right limits' longitudes at latitude 32.55° give ΔT 12,179 and 11,256 through `RotationDegPerSecond` (± 2 s); the point at t = 0 is 46.845° N 58.923° E (engine's central point ± 0.001°); 1133 Reichersberg 535 and 1,736; a partial eclipse gives an empty list; a path crossing the 180° meridian has continuous longitudes.
- [Lunar crescent and Lunar Six] A caller's own `DeltaT.ShiftOnThisThread` is kept: `Find` inside a +600 s scope gives q values that differ from the unshifted ones, and the scope's shift is still set afterwards.
- [Eclipse record statements] `Constrain`, Babylon, flat horizon, ± 1 min (SMH 2016 table S4): −620 Apr 22 U1 at 11 seasonal night hours → 17,795–17,915; −382 Dec 23 U1 at 11.5 → 17,681–17,801; −381 Dec 12 U1 at 3.5 → 16,019–16,139; −381 Jun 18 U1 at 0.5 → 16,390–16,510; −490 Apr 25 maximum at 5.5 → 13,830–13,950 (all ± 5 s).
- [Eclipse record statements] Same: −719 Mar 8 maximum at sundial 0 → 18,952–19,071; −522 Jul 16 maximum at sundial 23 → 19,232–19,352, as mean time 23 → 19,258–19,378; −720 Mar 19 U1 1.5 h after moonrise → 21,617–21,733.
- [Eclipse record statements] Horizon: −382 Dec 23 Moon set eclipsed, flat → from 15,698; eye 12.5 m (dip 0.104°) lower limb → from 15,847. S13 with eye 12.5 m lower limb: −701 Mar 20 set eclipsed from 18,460; −694 May 1 up to 20,057; −79 Apr 11 up to 11,851; −189 Aug 23 rose eclipsed up to 13,088.
- [Eclipse record statements] Flat horizon + upper limb gives exactly the round-6 numbers (TESTS-DEFERRED "ΔT refit and eclipse extras"), i.e. `HorizonRule.Engine` path unchanged.
- [Eclipse record statements] 136 BCE Babylon solar: first contact at 1.2 seasonal day hours ± 0.05 → 13,507–13,880; Sun 15° ± 1° rising → 13,532–14,086, setting → none; magnitude at sunrise → none (Sun already up).
- [Eclipse record statements] Lunar magnitude at rising/setting: at SMH's ΔT the umbral magnitude is −536 Apr 23 0.50 at moonrise, −352 Nov 22 0.75 at moonset, −189 Feb 28 0.80 at moonset (± 0.05); a statement whose allowance spans that value returns a range containing SMH's ΔT.

### Instrument
Test file: new InstrumentTests.cs

- [Sky view observing aids] `Instrument.Field()`: binoculars 6.5° gives a 6.5° circle; 600 mm + 25 mm eyepiece of 52° gives 24× and 2.17°; 135 mm lens with a 23.5 × 15.6 mm sensor gives 9.95° × 6.61°; zero, negative, NaN or over-170° inputs give null; `Label()` and `Angle()` read "49′", "1.25°", "6.5°".

### LunarCrescent, CrescentSighting, LunarSix, MonthStarts
Test file: new LunarCrescentTests.cs (fixtures from DECISIONS)

- [Lunar crescent and Lunar Six] `LunarCrescent.YallopClass`: 0.217 A, 0.216 B, −0.014 C, −0.160 D, −0.232 E, −0.293 F, −0.5 F; `OdehZone`: 5.65 A, 5.64 B, 2 B, 1.99 C, −0.96 C, −0.97 D.
- [Lunar crescent and Lunar Six] Yallop TN 69 Table 4 No. 86 (Cape Town −33.9, 18.5; evening 1913-11-28): ARCL 10.3, ARCV 10.3, DAZ 0.0, age 16.4 h, lag 53.1 min, π 58.7′, W′ 0.26′, q −0.001 (± 0.1 in the angles, ± 0.002 in q).
- [Lunar crescent and Lunar Six] Same table: No. 159 (29.7, −82.4; 1979-01-28) q +0.034, lag 46.9; No. 274 (15.6, 35.6; 1984-10-26) q +2.409, DAZ 16.7; No. 266 (1984-06-01) q +2.100; No. 270 (1984-08-28) q +2.143; No. 71 (38.0, 23.7; 1879-05-23) q +2.182; No. 72 (1879-06-22) q +2.359; No. 75 (1879-12-15) q +2.433.
- [Lunar crescent and Lunar Six] Odeh V for those rows (harness values, not published ones): No. 86 V 3.41 (B), No. 159 V 3.68 (B), No. 274 V 27.3 (A).
- [Lunar crescent and Lunar Six] `CrescentSighting`: Maunder at DAZ 0 passes above ARCV 11.0, at DAZ 20 above 6.0; Indian at DAZ 0 above 10.37, DAZ 20 above 6.22; Bruin at W 0.5′ above 8.58°; lag rules pass at exactly 48 and 40 min.
- [Lunar crescent and Lunar Six] `LunarCrescent.Find`, Babylon (32.55, 44.42), 1990–2019: 371 lunations; each has at least 3 evenings and 3 mornings in time order; ages of evenings positive, of mornings negative; a first evening exists for every rule.
- [Lunar crescent and Lunar Six] Same run: Schaefer margin ≥ 0 for every evening with q > 0.05 and < 0 for every twilight with q < −0.232; first evening by Schaefer equals Yallop A–B in 347 lunations (± 5), earlier in about 23.
- [Lunar crescent and Lunar Six] Schaefer margin rises with a smaller k (0.2 against 0.4) and falls with observer age 70 against 25; with a 5° skyline to the west a thin first crescent that passed on a level horizon fails.
- [Lunar crescent and Lunar Six] `Lunation.Minus/Plus`: null in 2000 CE; present at 500 BCE and 2000 BCE with the same number of evenings as nominal; `FirstEveningShift` is (0, 0) for most months and (0, −1) for the month beginning 23 June 2001 BCE at Babylon.
- [Lunar crescent and Lunar Six] `MonthStarts`, Babylon, March 568 BCE on, Yallop A–B: starts on the evenings of 22 Apr, 22 May, 20 Jun, 19 Jul, 18 Aug, 16 Sep, 16 Oct, 15 Nov, 15 Dec 568 and 14 Jan, 12 Feb, 14 Mar, 12 Apr 567 BCE; lengths 30, 29, 29, 30, 29, 30, 30, 30, 30, 29, 30, 29.
- [Lunar crescent and Lunar Six] Month names for that run: 22 Apr 568 BCE = I Nisannu … 14 Mar 567 = XII Addaru, 12 Apr 567 = I Nisannu; the month beginning 24 Mar 568 (before the equinox) is unnamed; a year with 13 months between two Nisannus marks the 13th.
- [Lunar crescent and Lunar Six] 29-or-30-day rule: with a strict rule (Odeh A) no month is longer than 30 or shorter than 29 days and moved starts have `Forced`; without the rule 31-day months occur.
- [Lunar crescent and Lunar Six] `LunarSix`, Babylon, month of 22 Apr 568 BCE, defaults: NA day 1 15.92 UŠ, ŠÚ day 13 3.60, na day 14 3.76, ME day 14 9.91, GE₆ day 15 3.58, KUR day 27 14.02, length 30 (± 0.05 UŠ).
- [Lunar crescent and Lunar Six] Huber's GN 10767 (Brack-Bernsen): month of conjunction 18 Jul 131 BCE at Babylon, Yallop A–B, upper limbs: month before 29 days, NA d1 12.8, ŠÚ d12 13.3, na d13 2.0, ME d13 7.9, GE₆ d14 1.4, length 30 (Huber 12.8; 13.1, 2.2, 8.0, 1.3; ± 0.3 UŠ, days exact).
- [Lunar crescent and Lunar Six] VAT 4956 records: month of 20 Jun 568 BCE NA 22.82 UŠ (recorded 20°), na on day 15 8.25 (recorded 7°30′); month of 12 Feb 567 BCE NA 17.15 (recorded 14°30′); month of 14 Mar 567 BCE na on day 12 0.57 (recorded 1°30′).
- [Lunar crescent and Lunar Six] Centres instead of upper limbs: NA and KUR change by under 0.05 UŠ; ŠÚ and GE₆ grow and na and ME shrink by 0.6–0.8 UŠ; in the month of 14 Mar 567 BCE the change-over moves a day (ŠÚ 0.06 on day 12, na 7.79 on day 13).
- [Lunar crescent and Lunar Six] Skyline 2° all round, month of 22 Apr 568 BCE: NA 15.77, ŠÚ day 14 1.87, na day 15 5.88, ME day 14 4.25, GE₆ day 15 9.31; skyline 3° between azimuth 240° and 300° only: NA 15.70, ŠÚ day 14 0.38, na day 15 7.34; a body that never crosses the skyline within 4 hours falls back to the level-horizon time.
- [Lunar crescent and Lunar Six] Refraction: 35 °C and 1000 hPa change ŠÚ, na, ME, GE₆ of that month by 0.12–0.13 UŠ and NA by under 0.02.
- [Lunar crescent and Lunar Six] Lunar Six ΔT spread: ± 0.03 UŠ at 568 BCE; larger at 2000 BCE (σ 62 min), with "another day" where the change-over moves; none shown for modern dates.
- [Lunar crescent and Lunar Six] ŠÚ + na and ME + GE₆ are each between 5 and 25 UŠ at Babylon through 568/567 BCE; every interval is positive; the days of ŠÚ and na differ by 1, of ME and GE₆ by 1 (both dated by the day beginning at their sunset).
- [Lunar crescent and Lunar Six] High latitude (65° N, 2000–2005) and southern (−45°, 3001 BCE): `Find` and `LunarSix` return without exception; midsummer months with no sunset give fewer evenings, not a crash; `MonthStarts` skips a lunation without evenings.
- [Lunar crescent and Lunar Six] Cancelling `Find` mid-run throws `OperationCanceledException`; progress reaches 1.
- [Babylonian calendar and planetary phenomena] `LunarSixOptions.ObserverHeightM`: 0 m gives the round-7 values; GN 10767 at 30 m: ŠÚ 12.78, na 2.47, ME 8.42, GE₆ 0.85 UŠ (NA and KUR change < 0.02); a skyline ignores the height.
- [Babylonian calendar and planetary phenomena] `LunarCrescent.DipDeg`: 10 m = 5.6′, 30 m = 9.6′, negative or NaN height = 0.

### MulApin
Test file: new MulApinTests.cs

- [MUL.APIN and decans] Heliacal table at 1000 BCE, 32.54°: RMS fixed 21.8 d (mean +20.8), free 6.6 d, n 31 (console values); "never" for no group at these latitudes.
- [MUL.APIN and decans] Scan: progress and Cancel; result at AV 0 without uncertain: anchor free 625 BCE, 31.5°, RMS 6.5; fixed at the edge (2500 BCE) with "(at the scan's edge)"; ~68 % 1250 BCE – 1 CE, 29.3°–33.8°. "Use" sets epoch and latitude. Time on the phone (PC 0.47 s).
- [MUL.APIN and decans] Ziqpu table at 1000 BCE, 33°: hour angles as DECISIONS (Leopard rows −14.9, −6.7, +9.4, +33.3°); tooltips show the Oracc line and the stand-in note.
- [MUL.APIN and decans] Unit: `MulApin.RisingDay` agrees with `Heliacal.Find` within 1 d (Babylon; Sirius, Capella, Aldebaran, Spica, Antares, Vega, Fomalhaut, Arcturus, Alcyone, Betelgeuse; −1400, −1000, 0).
- [MUL.APIN and decans] Unit: `MulApinRising.IdealDaysFromEquinox`: I 1 = −14, VI 25 = +160, XII 15 = −30; `MulApin.Wrap` keeps ±182.6.

### NormalStars, CubitMeasure and CloseApproaches
Test file: new CloseApproachesTests.cs

- [Normal Stars and close approaches] `NormalStars.All` has 37 rows, `SachsHunger` 32, `Core` 28; every row's `Star` is found in stars.csv; numbers unique and rising in longitude at −300 (except within the Cancer and Scorpius groups).
- [Normal Stars and close approaches] `CubitMeasure.Format`: 2.3° → "1 cubit" (2.3°/24), "1 cubit 4 fingers" (2°/24), "28 fingers" (2½°/30); 5° at 2½°/30 = "2 cubits"; 0.25° at 2.3° = "2½ fingers"; 3.45° at 2.3° = "1½ cubits"; 0.02° = "less than ¼ finger"; a negative input gives the same text as its absolute value.
- [Normal Stars and close approaches] `CloseApproaches.EclipticOfDate` at −300 and 0 for η, γ, δ Cnc, β, δ Sco within 0.06° of Sachs & Hunger's values (DECISIONS table source: Gray 2009 tables 3.1a, 3.2a).
- [Normal Stars and close approaches] Mars and Spica at −270 Oct 22 00:00 LMT Babylon, geocentric (`At`): Mars 172.065° / +1.099°, dLon −0.262°, dLat 3.006° ± 0.005 (Jones via Bremner table 2: −0.264°, 3.005°).
- [Normal Stars and close approaches] `Find` Moon × α Sco at Babylon over −79 Sep 22–25: one passage, `Occultation.Occulted`, disappearance 18:24 LMT ± 3 min, reappearance 19:24.
- [Normal Stars and close approaches] Same for the other eleven Gonzalez 2017 cases in DECISIONS (dates, in/out times, the −123 Saturn near miss of 0.8′ ± 0.3′).
- [Normal Stars and close approaches] −132 Oct 28 Regulus: `NightViews` has a dawn row with the Moon behind (DLon > 0) by 0.3–0.4°; evening rows before the passage have DLon < 0.
- [Normal Stars and close approaches] `DeltaTVariants` at −79 Sep 23: + σ variant is earlier by σ within 20 s, − σ later; both still occulted; with σ = 0 the list is empty.
- [Normal Stars and close approaches] `Find` is cancellable (token cancelled mid-run throws OperationCanceledException) and reports progress rising 0 → 1.
- [Normal Stars and close approaches] No duplicate passages: Moon × 32 stars over 10 years gives each star 133–135 passages; no two rows of one star within 20 days.
- [Normal Stars and close approaches] Planet turning points: Mars × 32 stars over 100 years in longitude mode: every star with a retrograde loop over it shows 3 passages, never 2 within a loop; least-separation mode ≥ longitude mode in count.
- [Normal Stars and close approaches] Turning point with a double crossing between two daily samples (a planet stationary within ~0.1° of a star's longitude): both passages found, a day or less apart, opposite `Eastward`; a station that stops just short gives none (fixed 2026-12-10: was a search on |difference|).
- [Normal Stars and close approaches] Topocentric off for the Moon moves a passage by up to about 2 h and the latitude offset by up to 1°; for Jupiter by under 1 s / 0.001°.
- [Normal Stars and close approaches] Right-ascension mode: at each row DRaDeg ≈ 0 (|x| < 1e-4°); longitude mode: DLonDeg ≈ 0; least separation: SeparationDeg ≤ separation 5 min either side.
- [Normal Stars and close approaches] `Find` with the mover among the targets, an empty target list, or to ≤ from returns an empty list; southern and polar sites do not throw (NightViews may be empty).

### Pluto deep-time series
Test file: PlutoDeepTimeTests.cs (add `ReportPluto` to DeepTimeDiagnostics.cs; SystemSceneTests.cs for the two scene checks)

- [Pluto deep-time correction] SUPERSEDED (4190 CE is now inside the series, expect about 1e-5 AU ('DE441 fit extended')). As first written: Run `PlutoDeepTimeTests` as rewritten (never run): `MatchesDe441` rows within 5e-5 AU of Horizons DE441 inside the series (measured 5e-6 to 1e-5), 4190 CE within 0.03 AU (measured 0.007).
- [Pluto deep-time correction] `PlutoDeepTimeTests.ReadyCheckReportsTheCrawlWithoutDoingIt`: `PlutoReadyAt` is true at J2000 and 8130 BCE without any crawl, false at tt −4,500,000.5 until `WarmPluto`; confirm no other test asks for Pluto earlier than that first.
- [Pluto deep-time correction] SUPERSEDED (edge list changed ('DE441 fit extended'): ends at tt −4,382,159.925 and +2,921,926.95). As first written: `PlutoDeepTimeTests.ContinuousAcrossSegmentEdges`: one-day steps across both ends of the series (tt −4,218,637.5 and +748,762.5) and three inner edges stay between 1e-4 and 5e-3 AU.
- [Pluto deep-time correction] Tighter continuity: position predicted one day across each series end from the state before it is within 1e-6 AU of the state after it (measured 1e-7); across inner century edges within 5e-5 AU (measured 3e-6 to 1e-5).
- [Pluto deep-time correction] `HelioState(Pluto)` and `HelioVector(Pluto)` give the same position (measured identical) and the velocity equals a central difference of positions over ±1 day to 1e-9 AU/day, inside the series and in the crawl beyond it.
- [Pluto deep-time correction] `BaryState(Pluto)` minus `BaryState(Sun)` equals `HelioState(Pluto)` to 1e-12 AU.
- [Pluto deep-time correction] `RawEngineOnThisThread` still gives the stock Pluto: equals the previous build's values at J2000 and 1000 CE (inside the stock table), and differs from the series by about 0.7° at 1000 BCE.
- [Pluto deep-time correction] Existing JPL present-day checks for Pluto (`JplHorizonsTests` or equivalent, limit 1′) still pass; expected error now a few arcseconds or less.
- [Pluto deep-time correction] `SystemSceneTests.Pluto_outside_the_engine_table_does_not_depend_on_what_was_asked_before` and `Bronze_age_frame_has_every_orbit_including_Pluto` still pass (both instants are now inside the series; the comment about the crawl is out of date).
- [Pluto deep-time correction] SUPERSEDED (series span is now about 9998 BCE to 9999 CE ('DE441 fit extended')). As first written: Speed: `FrameBenchmark` at 2500 BCE: first frame no slower than before (the 470 ms cold crawl is gone), steady frames no slower; `SkyEngine.PlutoReady` returns true at once for any date in 9551 BCE – 4050 CE with `DeferSlowPluto` on.
- [Pluto deep-time correction] Speed: 20,000 `HelioVector(Pluto)` calls at random deep-time instants average under 15 µs on the PC (measured 10–11; was 14–15).
- [Pluto deep-time correction] SUPERSEDED (9900 BCE and 4500 CE are now inside the series; only dates beyond the date fields still crawl). As first written: Outside the span: Pluto at 9900 BCE and 4500 CE appears after the background warm-up (`DeferSlowPluto`), within 30–50 AU of the Sun; first call cost under 0.2 s (measured 11 ms and 34–110 ms).
- [Pluto deep-time correction] SUPERSEDED (9800 BCE is now inside the series; use a date before tt -4,500,000.5 to exercise the crawl). As first written: Thread safety: two threads asking for Pluto at 9800 BCE at once get the same position as a single-threaded call.
- [DE441 fit extended] `PlutoDeepTimeTests.MatchesDe441`: all eight rows within tolerance; the 4190 CE row is now inside the series (expect about 1e-5 AU, tolerance still 0.03).
- [DE441 fit extended] `PlutoDeepTimeTests.ContinuousAcrossSegmentEdges` with the new edge list (ends at tt −4,382,159.925 and +2,921,926.95): steps of 1e-4 to 5e-3 AU.
- [DE441 fit extended] `PlutoDeepTimeTests.ReadyCheckReportsTheCrawlWithoutDoingIt`: tt −4,500,000.5 is still before the series (it now starts at −4,382,159.9), so the crawl is still reported and then done.

### Precession, LongTermFit and the deep-time fit
Test file: PrecessionTests.cs and DeepTimeAccuracyTests.cs (tolerances also in AncientSkyJplTests.cs)

- [Vondrák precession in the engine] `Precession.SiderealAdvanceArcsec`: equals the IAU 2006 polynomial within 0.0015" for 1800-2200, and a direct integration of the rate at -70, -12, +8 and +150 centuries within 0.00001".
- [Vondrák precession in the engine] Engine `Rotation_EQJ_EQD` without nutation equals `Precession.Matrix` (and its transpose for EQD to EQJ) at 3000 BCE; `Iau2006PrecessionOnThisThread` restores the stock matrix, obliquity and sidereal time.
- [Vondrák precession in the engine] Hour angle: a star on the meridian by the engine (sidereal time = RA of date) has azimuth 180° or 0° from `Rotation_EQJ_HOR` at 3000 BCE and 5000 BCE.
- [Vondrák precession in the engine] Corrections are continuous across segment edges (T = -90, -65, -40, -15 centuries): Moon and Saturn step by less than 0.05' over one hour.
- [Vondrák precession in the engine] SUPERSEDED (9600 BCE is now inside the fitted span (see 'DE441 fit extended'); use a date beyond 9999 BCE / 9999 CE). As first written: Outside the span: Jupiter and Saturn at 9600 BCE and 3100 CE stay within 20° of the raw engine (the old runaway was over 100°); Sun and Moon corrections stay bounded at 20000 BCE.
- [Vondrák precession in the engine] `LongTermFit` throws a clear error when the coefficient file does not match the basis (it used to return zero silently).
- [Vondrák precession in the engine] Speed: one `SkyScene` frame at 3000 BCE costs no more than 10% over the build before this change (planet corrections now evaluate up to 125 terms each).
- [Vondrák precession in the engine] SUPERSEDED (tolerances to be set from the refit (see 'DE441 fit extended'); the 3000 BCE errors changed). As first written: Tighten the tolerances of `DeepTimeAccuracyTests` and `AncientSkyJplTests` to the new errors (now Moon 0.2', Jupiter 0.5' at 3000 BCE; limits are still 2.5' and 3.5').
- [DE441 fit extended] New test wanted: `LongTermFit.Sun/Moon/Planet` continuous across each of the eight inner edges and their blend limits (difference over 1e-7 century below 1e-3′).
- [DE441 fit extended] New test wanted: `LongTermFit.Segments.Length == SegmentEdges.Length - 1` and every coefficient array matches its basis length (a mismatch silently turns the corrections off or throws).

### Showpieces, FindDarkWindow, Tonight
Test file: new ShowpiecesTests.cs

- [Telescope targets: showpieces list] showpieces.csv: every id resolves (SkyCatalog.DeepSky / SkyCatalog.Star), no duplicates, category and equipment from the allowed sets, all 110 Messier objects present (221 rows).
- [Telescope targets: showpieces list] `Showpieces.Find`: "M42", "NGC 1976" and "hip:95947" resolve; a deep-sky object not on the list (IC 10) gives null.
- [Telescope targets: showpieces list] `FindDarkWindow`, 51.5° N on 2026-12-21: at 12:00 UT the window runs from nautical dusk to nautical dawn (match `EventEngine` twilight events within 1 min), DarkNow false.
- [Telescope targets: showpieces list] Same place at 23:00 UT: DarkNow, Start = now, End = nautical dawn; at 07:00 UT (after dawn) the next evening's window.
- [Telescope targets: showpieces list] 60° N at the June solstice: no −12° darkness, falls back to −6° with its note; 66° N: horizon fallback; 70° N: midnight sun, 6 h around the Sun's lowest point, SunLimitDeg NaN.
- [Telescope targets: showpieces list] 78° N in December (polar night): window is the next 24 h with the polar-night note; southern site (−33.4°) in December: short summer night.
- [Telescope targets: showpieces list] `Tonight`: for an object transiting in the window, max altitude equals the transit altitude within 0.1° and the best time is within 5 min of transit; for one setting at dusk, best time = window start.
- [Telescope targets: showpieces list] `Tonight`: 47 Tuc from 51.5° N has a negative max altitude, sorts at the bottom and reads "does not rise in the dark"; order is reaching 10° first, then by max altitude.
- [Telescope targets: showpieces list] `Tonight` at 3000 BCE and 5000 CE: no exception, altitudes sane (stars with proper motion, deep sky precessed).

### SkyCatalog, CatalogStar, FaintStars, tycho2.bin
Test file: SkySceneTests.cs (the stale count) plus new SkyCatalogTests.cs and FaintStarsTests.cs

- [Match my sky, fainter stars, fade sliders] SUPERSEDED (star counts: now 41,205 rows, 9,904 bright (see 'Castor, γ Vir, Miras'); the 248 tests figure is also old). As first written: Catalogue file: brightest first, no duplicate HIP, every V < 8.0, 8,870 stars at V <= 6.5 as before, names only on the old rows.
- [Catalogue start-up] Core: `SkyCatalog.BrightStars` is exactly the first rows of `SkyCatalog.Stars` (same records), all V < 6.6, next star V >= 6.6; `Stars` still has 41,057 rows, brightest first, field for field what the old parser gave (incl. rows with a quoted cell).
- [Catalogue start-up] Core: `BuildCatalogHead` + `BuildCatalogRest` unpacked (float32 RA, Dec, V, B-V columns, then int32 HIP) equal `BuildCatalog`'s arrays element for element at 2026, 1 CE and 3000 BCE; names carry whole-list indices; `BuildCatalogDeep` has no stars and the same deep-sky list as `BuildCatalog`.
- [Catalogue start-up] Core: `Stars` and `BrightStars` first touched from two threads at once load once each and agree.
- [Tycho-2 faint stars] No star of `tycho2.bin` has a Hipparcos number that is in `stars.csv` (re-read the VizieR rows by TYC name); none is fainter than V 10.00 or brighter than 4.90.
- [Tycho-2 faint stars] Unpacked RA/Dec of 1,000 random stars are within 0.2″ of the catalogue's RAmdeg/DEmdeg; V within 0.005 of VT − 0.090 (BT − VT); B−V within 0.01 of 0.850 (BT − VT) (clamped ones excepted); proper motion within 6 % or 1 mas/yr.
- [Tycho-2 faint stars] Spot values: TYC 1-13-1 is RA 1.12558°, Dec +2.26739°, V 8.51, B−V 1.54; TYC 4745-785-1 is RA 74.54917°, Dec −5.25168°, V 9.48, B−V 0.12.
- [Missing bright stars restored] Every line above that quotes 41,057 / 9,827 / 31,230 stars or a 314,330-star `tycho2.bin` now reads 41,095 / 9,859 / 31,236 and 314,300 (3,296,332 bytes).
- [Missing bright stars restored] `SkyCatalog.Stars`: ids unique; ξ UMa (hip:55203) at RA 169.5455°, Dec +31.5292°, V 3.79, proper motion −453.7, −591.4 mas/yr, named Alula Australis; ξ Sco (hip:78727) V 4.16, no proper name, designation "ξ Sco"; "Grafias" belongs to one star only.
- [Missing bright stars restored] `CatalogStar` for γ¹ Vel: `Hip` = 1533489176, `HasHip` false, `TychoName` "TYC 8140-6534-1", `DisplayName` "γ1 Vel", `CatalogueIds` "TYC 8140-6534-1 · HD 68243"; `PackTycho(8140, 6534, 1)` gives the same number; a Hipparcos star still reads "HIP n · HD n".
- [Missing bright stars restored] A star with no designation and no HIP number shows as "HD 108250" (the star beside Acrux); one with no HD number as "TYC 8745-250-1".
- [Missing bright stars restored] No stars.csv star lies within 3″ of another (no star twice); Mizar A and B are 14.4″ apart with V 2.23 and 3.95; γ² and γ¹ Vel 41″ apart.
- [Missing bright stars restored] `tycho2.bin`: no star brighter than V 6.6; none whose packed TYC id is in `stars.csv`; none within 3″ of a `stars.csv` star of equal or greater brightness; TYC 3732-1027-1 (1 Cam B, V 6.81) is in it although HIP 21148 is in `stars.csv`.
- [Radial velocities and space motion] SUPERSEDED (41,095 rows -> 41,205; Sirius RV -5.5 -> -7.7 ('Binary motions' round 5)). As first written: `SkyCatalog.Stars`: 41,095 rows, same ids and order as before; 23,431 have `RadialVelocityKms`; Sirius −5.5, Arcturus −5.2, Spica +1 (Bright Star Catalogue), a V 7.9 star with none is null.
- [Radial velocities and space motion] Star row parser: a 14-cell row (old layout), a 15-cell row with an empty last cell and one with a value all parse; also for a quoted row (the general splitter path).
- [Source check of from-memory values] stars.csv: HIP 71683 and 71681 both carry −3619.90, 693.80, 747.17, −22.39 (Kervella et al. 2016, confirmed; no change).
- [Binary motions, ΔT lunar correction, grid culling] SUPERSEDED (row count 41,095 -> 41,205). As first written: `SkyCatalog.Stars`: still 41,095 rows, same ids and order; Sirius pm −544.25, −1202.31, RV −7.7; Procyon −710.29, −1022.90; 61 Cyg A and B identical pm 4134.48, 3203.90, parallax 286.00, RV −65.2.
- [Castor, γ Vir, Miras] Castor (HIP 36850) pm −172.93, −98.17 and Porrima (HIP 61941) −568.48, +10.17 mas/yr in `SkyCatalog.Star`; `PositionAt(−5000 y)` moves 4.2′ / 5.7′ from the Hipparcos-pm place (scripts/data/binary_motions.csv).
- [Castor, γ Vir, Miras] `CatalogStar` parses the var column: ο Cet `VMag` 2.0, `HipparcosVMag` 6.47, `VariableName` "ο Cet", `VariabilityText` "ο Cet: Mira type (GCVS M), V 2.0 to 10.1, period 332 days".
- [Castor, γ Vir, Miras] A row with a quoted cell (χ Cyg, sptype "S7,1e:") parses var through `SplitCsv`; rows without a var cell (older files) give "".
- [Castor, γ Vir, Miras] `DisplayName` of HIP 48036 is "R Leo"; search "R Leo" finds it; search "Mira" still finds ο Cet first.
- [Castor, γ Vir, Miras] stars.csv: 41,205 rows; bright list (V < 6.6) 9,904; no star both in stars.csv and tycho2.bin (R Leo, R Cas, U Ori now only in stars.csv).

### SkyScene and SkyQuality
Test file: SkySceneTests.cs

- [Match my sky, fainter stars, fade sliders] SUPERSEDED (now 92 entries, the last the zenith extinction (see 'Sky view observing aids')). As first written: `SkyScene.ExtinctionByAltitude`: 91 values, 0 at the zenith, rising steadily to the horizon, about 0.2-0.4 mag at 30 deg.
- [Match my sky, fainter stars, fade sliders] `SkyQuality.BortleClass` and `Describe` at the class edges (8.0, 7.5, 6.0, 4.0, 2.5).
- [Catalogue start-up] SUPERSEDED (same check, newer number in 'Missing bright stars restored' (41,095) and now 41,205 per 'Castor, γ Vir, Miras'). As first written: `SkySceneTests` catalogue test still asserts 9,000-10,000 stars: bring it up to 41,057 (it predates this change).
- [Missing bright stars restored] `SkySceneTests.Catalog_has_the_naked_eye_sky_brightest_first` (already stale: asserts 9,000-10,000 stars): the count is now 41,095 (`BrightStars` 9,859); bring it up to date.
- [Sky view observing aids] `SkyScene.ExtinctionByAltitude` has 92 entries, the last the zenith extinction (0.2 to 0.35 at sea level); `PrecessionOfDate` at J2000 is the identity and equals `Precession.Matrix` elsewhere; `EpochYear` is 2000.0 at J2000.
- [Sky view: true-of-date grid, instrument cycling, field stop] `SkyScene.TrueOfDate(t)` equals `Precession.Matrix(EpochYear(t))` times the engine's nutation: for 2026.9 the pole row differs from the precession-only row by 6–10″ (≤ 17.2″ in the equinox), and applying it to a J2000 star gives the same RA/Dec as `AE.Equator(..., EquatorEpoch.OfDate, ...)` to 0.1″ (aberration off).

### StarMotion and StarProjector
Test file: new StarMotionTests.cs (pins against SOFA starpm)

- [Telescope targets: showpieces list] `StarProjector.Altitude` equals `Project(...).AltDeg` for stars with proper motion and parallax (61 Cyg, Barnard's Star) at 2026 and 3000 BCE.
- [Radial velocities and space motion] `StarMotion.Propagate` against SOFA iauStarpm reference values (e.g. the t_sofa.c starpm case, and α Cen, 61 Cyg, Groombridge 1830 at −5,000 and −12,000 years): within 0.5″ at 3000 BCE, 3″ at 10,000 BCE.
- [Radial velocities and space motion] `StarMotion.Propagate`: radial velocity changes nothing when years = 0, when parallax ≤ 0, and reverses its shift's sense with the sign of years × velocity; result finite for parallax 0.01 mas with 500 km/s over ±12,000 years.
- [Radial velocities and space motion] α Cen A and B: 15″ apart at J2000, still under 20″ apart at 3000 BCE and 10,000 BCE; A's J2000-frame place at 3000 BCE is 24′ from the place computed with radial velocity 0.
- [Radial velocities and space motion] α Cen closest approach from the catalogue values: 0.95–0.98 pc, 27–28 thousand years after J2000.
- [Radial velocities and space motion] SUPERSEDED (binary-motion round: about 1.7' ('Binary motions, ΔT lunar correction, grid culling')). As first written: Sirius at 3000 BCE: `PositionAt` differs from the zero-velocity place by 1.2′ ± 0.1′; Canopus by under 1″.
- [Binary motions, ΔT lunar correction, grid culling] Round-4 check "Sirius −5.5" (radial velocity) is now −7.7; "Sirius at 3000 BCE differs from the zero-velocity place by 1.2′" becomes about 1.7′.
- [Binary motions, ΔT lunar correction, grid culling] 61 Cyg A and B: 31″ apart at J2000 and within 1″ of that at 3000 BCE and 10,000 BCE (were 9′ and 17′ apart).
- [Binary motions, ΔT lunar correction, grid culling] 70 Oph at 3000 BCE: 15.6′ ± 0.2′ from the place the Hipparcos proper motion gives; η Cas 3.5′; Sirius 2.2′; Procyon 1.2′ (values of `binary_motions.csv` reproduced by `StarMotion.Propagate`).
- [Binary motions, ΔT lunar correction, grid culling] No row other than the 135 listed in `binary_motions.csv` differs from commit ba541a1 in any cell; in those rows only pm, parallax, radial velocity differ.
- [Binary motions, ΔT lunar correction, grid culling] Node: scratchpad `r5/scripts/gridbench.js` before/after segment lists identical (72 views).

### Time zones, observer clock, Chinese time
Test file: TimeSystemsTests.cs (ChineseTime and LocalTimeZones in a new EclipseRecordTests.cs)

- [Eclipse record statements] `LocalTimeZones`: `FixedId(3)` = "UTC+03:00", `FixedId(-5.5)` = "UTC-05:30", `ParseFixed` inverts it, rejects "UTC+3", "UTC+15:00", null; `KindOf("LMT")`/`("LAT")`/fixed/`"Europe/Rome"`/null give MeanSolar/ApparentSolar/FixedOffset/Zone/Zone.
- [Eclipse record statements] SUPERSEDED (96 kè result (16.625, 0.125) replaced by 'Source check 2' (n kè is the middle of the n-th kè)). As first written: `HorizonDipDeg(12.5)` = 0.1037°; `ChineseTime.Shi(8, Zheng, 2)` = (16.60, 0.12), with 96 kè (16.625, 0.125) (changed in Source check 2: n kè is the middle of the n-th kè); `Shi(0, Whole)` = (0, 1); `Watch(2, 3)` = (1.5, 0.1); `Watch(3)` = (2.5, 0.5).
- [Source check 2] `ChineseTime.Shi(8, Zheng, 2)` = (16.60, 0.12); with `song: true` (17.60, 0.12); `Shi(0, Whole, song: true)` = (1, 1); `ShiStart(0)` = 23, `ShiStart(0, song: true)` = 0; `KeInterval(5)` = (5.5, 0.5).

### ZenithPassages and Gnomon
Test file: new ZenithGnomonTests.cs

- [Zenith passages and gnomon] Unit: `ZenithPassages.Find` at 19.692° N, −98.844°, 2025: zenith days 18 May and 24 Jul (LMT), nadir 22 Jan and 19 Nov; interval 67 d.
- [Zenith passages and gnomon] Unit: at 14.70° N, years 2023–2026: zenith 29 Apr and 12/13 Aug; Aug→Apr interval 260 d each year.
- [Zenith passages and gnomon] Unit: Syene 24.09° N, year −239: no zenith passage; closest noon offset −0.369° (±0.002).
- [Zenith passages and gnomon] Unit: Lima −12.046°: zenith days 16 Feb and 24 Oct 2025; offsets carry the right sign (north = positive).
- [Zenith passages and gnomon] Unit: horizon calendar at Teotihuacan 2025, level 0°, centre: the "same azimuth" date of the May sunrise is the July passage ±1 d; opposite-azimuth dates lie near the nadir passages.
- [Zenith passages and gnomon] Unit: `Gnomon.Tip`: alt 45° az 180° horizontal → (0, +1); south wall square to it → (0, −1); plumb on a wall → null; equinox points at y = tan φ, x = tan H / cos φ.
- [Zenith passages and gnomon] Unit: `Gnomon.Seasons` lengths equal h·cot(apparent altitude); upper limb shorter, lower limb longer.
- [Zenith passages and gnomon] Unit: `ZenithPassages.Calendrical`: 260 → "260 (tzolk'in), 13 × 20, 20 × 13"; 65 → "5 × 13"; 67 → "".

---

### Review-doubt fixes (Opus round 14)
- Core: CentralWindows on an eclipse whose window has the Sun up only off-centre (or up at both ends, down between) gives the Sun-up stretch(es) with sunrise/sunset edges; windows of ordinary cases unchanged.
- Core: Constrain with a Timed AfterSunset record of 17.3 h (2010 Dec 21 lunar U1, 60° N 25° E) contains the nominal ΔT.
- Core: GoalYear.ComputeMonth with a calendar at 68° N gives a null NAN (never NaN) on evenings without a moonset.

## Tier 2: needs the app on Windows

UI behaviour per card and page. Build and start the Windows app, then work through one heading at a time; record anything odd in the heading's DECISIONS or PROGRESS entry.
Sky-view checks assume the default site unless a line names another.

### Milky Way layer (subagent, 2026-12-09; offline renders of the map and of sky.js's painter looked right)
- Dark site, Daylight off: a soft band under the stars, brighter towards Sagittarius; no grey wash away from it; stars and lines on top.
- Features sit on the stars: Great Rift from Deneb through Aquila; Coalsack beside alpha/beta Crucis; Pipe/dark horse east of Antares; Scutum cloud by M11; LMC and SMC where the labels are.
- Every camera: all-sky dome, horizon view, pinch zoom 5-180 degrees, window (hold up), flat chart on a table (mirrored) and overhead, camera mode: the band stays glued to the stars while panning and rolling.
- Southern site (Cusco) and northern (52 N), and a date around 3000 BCE: band still passes through the same stars.
- Horizon: fades in the last ~10 degrees, nothing over the ground or a measured skyline; Ground off without Match: whole sphere shown.
- Daylight on: gone by day, absent in civil/nautical twilight, returning between Sun -12 and -18 degrees; no band over the twilight arch.
- Match my sky: NELM 6.6+ full; 6.0 patchy Cygnus, clear Sagittarius; 5.5 only the brightest clouds; 5.0 traces; 4.5 nothing.
- Night vision: the band is red like everything else.
- Time running at speed and live sky: the band turns with the stars with no lag or stepping.

### Telescope targets: survey photo (subagent, 2026-12-09; unit tests already run: SurveyImageTests)
- Planets, Sun, Moon, Galilean moons: no survey photo button.
- Orientation: M31's photo shows M110 upper right and M32 below the core (north up, east left); M42 shows the Trapezium.
- Field size: M57 is 10′ across, M31 3° across, a star 12′ across; the object is centred.
- Night-vision mode: the photo is tinted like the rest of the UI (no bright white flash).

### Match my sky, fainter stars, fade sliders (1.7.0, 2026-12-08)
- Sky view, match on: number of stars above the horizon at limit 3, 5, 6.5 and 8 against the catalogue's own count.
- Sky view, match on: a star at 5 deg altitude disappears before the same star overhead as the limit slider falls.
- Sky view, match on, reach 2: stars between the eye limit and limit + 2 are rings, can be tapped, and open their info.
- Sky view, match on: Uranus hidden at limit 5, a ring with reach 1, and kept when it is the selected object.
- Sky view, match on: deep-sky markers hide and dim by the same limit (M31 stays at 5, M33 goes).
- Sky view, match off: the same stars as 1.6.0 at fields of 110 and 30 degrees with the chart limit at 6.5.
- Names-and-lines slider at 0, 50 and 100 %: labels, constellation lines, grid, ecliptic, paths, deep-sky markers and the azimuth scale fade; stars, planets, Sun, Moon and the selection mark do not.
- Skyline slider: only the skyline (and the camera-mode outline) fades; the ground still hides what is below it.

### Record performance switch (1.7.1, 2026-12-09)
- Windows: the same lines land in %TEMP%\AstroTool.log with the PERF prefix.

### Sky updates send only what changed; live sky eased (1.7.3, 2026-12-09)
- First update after opening the sky page carries everything (no `same`); later ones list unchanged parts in `same`.
- Skyline, Sun/Moon paths, track, solstice lines and extinction still draw after many updates (kept from before).
- Changing site, skyline profile, selected planet (track), archaeo switch, or crossing midnight sends the new part.
- A failed setFrame call (page reloading) makes the next update send everything.
- Real time: one update every 5 s, no visible jump of the Moon or planets, sky colour follows the Sun at dusk.
- Fast time (x60 and more), reverse time and paused: update rates as before (1 s / 0.1 s / on change, 30 s).
- Live sky: no lag that feels sluggish (60 ms easing), no spin through 360 deg when azimuth wraps at north, steady at the zenith; flat (table) mode turns smoothly; matching the horizon still freezes the view.
- Live sky off: the view stops following at once (no leftover easing).

### Catalogue start-up (subagent, 2026-12-09)
- Cold start, default settings: first frame shows the same stars as before; start line reads `catalogBuild(9827 stars)` and `catalogSend` before `firstFrame`, then `catalogRestBuild(31230 stars)` and `catalogRestSend`; `catalogStars` reaches 41057.
- Cold start with Match my sky at a binocular limit (or Settings limit above 6.6): faint stars and deep-sky markers appear a moment after the first frame, bright stars do not jump; tap and search of a V > 6.6 star (by HIP number) select and centre it.
- `/sky?select=M31` and `/sky?select=hip:<a V 7 star>` from a cold start centre the object (rest is sent before selecting).
- Leave the sky page and come back: nothing re-sent when complete; if left before the fainter part arrived, it arrives then.
- Time travel 2026 -> 3000 BCE and animating at 100 yr/s with faint stars shown: bright stars and figures follow the epoch as before, faint stars follow within one update and never vanish; paused, faint positions equal a fresh start at that date (Barnard's Star, 61 Cyg, Groombridge 1830 and a V 7.5 fast mover).
- A star exactly at the display limit (V 6.50, limit 6.5) is drawn as before; star colours match a screenshot of the last build.
- Deep-sky layer, figures and star names unchanged once the fainter part is in; a window minimised at start still gets the whole catalogue (500 ms fallback in `afterNextPaint`).

### Telescope targets: showpieces list (2026-12-09)
- `Tonight`: altitude now equals the details sheet's altitude for the same object and instant within 0.01°.
- Details sheet: M13, Albireo, the LMC (ESO056-115) and NGC 2239 show an "Observing" section (equipment, note); IC 10 and Sirius do not.
- Panel: the dark-window line and any fallback note; equipment (exact match) and kind filters combine; "Show the N that stay below 10°" lists the rest, dimmed; an empty filter says so.
- Panel: tapping a row selects and centres the object (stars and NGC/ESO/Mel/C/Cl ids too) and closes the panel; reopening keeps the filters.
- Panel: changing the place or jumping the time recomputes; the clock running at 1 h/s recomputes at most every 2 s; the list does not flicker.
- Panel at phone size: fits left of the button column, rows wrap without overflow; at desktop width matches the Search and Layers panels.
- deepsky.csv: the 8 added rows (NGC 281, 1851, 2359, 2362, 2808, 3201, 6541, 6723, no magnitude) draw in the deep-sky layer like other magnitude-less rows (Hyades, NGC 4755) and are found by Search.

### Archaeo audit fixes (subagent, 2026-12-09; nothing run, compile only)
- Sightline panel: pressure and temperature boxes (blank = 1010 hPa, 10 °C) change the refraction line and δ; "Pressure for site height" appears only above 150 m and fills the box; rows "Sun here" and "Moon here" show three values each; lunar matches read e.g. +28.58°.
- Sightline panel at phone width: the six inputs and the longer notes fit; tooltips are not needed to read the conventions.
- Tools › Epoch: each target shows "rises az centre (upper limb)"; at Stonehenge 2026 June solstice 49.7° (49.3°), major standstill N 41.0° (40.5°); "never" where a declination does not rise; Year row reads e.g. "2500 BCE = astronomical year −2499 (Julian calendar)".
- Tools › Epoch: "The Sun by counting days" rows appear for 2026, 2000 BCE and 3000 BCE without delay or error (the solstice search runs once per page load).
- Tools › Lunar extremes: intro shows ε ± i for the epoch; "Smallest northern monthly extreme" has a rise azimuth; scan time unchanged (one extra Moon position per extreme).
- Tools › Heliacal, arcus visionis: Sirius at Memphis 2000 BCE with AV 10° reads 18 July; the note states the definition; the tour action `toolsHeliacal` still works.

### Earlier, still not seen on screen
- Tools › "Time here, several ways" card: layout on the phone and that it ticks each second.

### Vondrák precession in the engine (and the refit to 9501 BCE)
- In the app at 4500 BCE: Jupiter and Saturn sit on the ecliptic among the right constellations, the Moon's phase matches its elongation, and stepping time across 3000 BCE shows no jump in any planet.

### Refraction below −1° (engine + sky.js, 1.9.0)
- A declination line over a skyline at −1.5° apparent meets the horizon where the Sightline panel's reading says.

### Date-range warning (Fable round 3)
- SUPERSEDED (σ at 3000 BCE is 2.5 h, not 2.3 h; no 'outside checked range' at 9600 BCE after 'DE441 fit extended'). As first written: App, sky view at 3000 BCE: time bar third line reads "<rate> · ΔT ± 2.3 h" in the dim colour; at 9600 BCE "⚠ outside checked range" in red; at today's date nothing added.
- App, phone width (360 and 411 px): the time bar line with the flag fits or ends in "…" without pushing the buttons; the flag stays readable at each rate label (Live, Paused, −10 min/s, 1 yr/s).
- SUPERSEDED (flag now appears across about 1130 BCE; 9501 BCE no longer a boundary). As first written: App: animating by years across 1300 BCE and across 9501 BCE, the flag appears and changes without a visible stall.
- App: tapping the time bar opens the Time panel with the DateNotice line under the date fields; "Why" opens the paragraphs in place and the panel scrolls; closing works by a second tap.
- SUPERSEDED (9600 BCE is no longer Outside ('DE441 fit extended')). As first written: App: typing 9600 BCE into the date fields shows the Outside notice before Go; a range 2000 BCE to 1990 BCE shows a caution under the range fields.
- SUPERSEDED (3000 BCE σ is now 2.5 h). As first written: App: the Time panel's ΔT line and the Tools "Epoch" ΔT row show the same ± as the notice (2.3 h at 3000 BCE), in both ΔT models.
- App: Tools and Events pages at 3000 BCE show the notice under the heading; at today's date there is no gap or empty box.
- App: solar-system view shows the same time-bar flag and Time panel notice.
- App: changing the ΔT model in Settings changes the flag's figure on return to the sky.

### Pluto deep-time correction (Fable round 3)
- SUPERSEDED (series edges moved: now step across 9501 BCE, 8501 BCE, 6501 BCE, 3000 CE, 5500 CE, 8000 CE ('DE441 fit extended')). As first written: Pluto's drawn orbit in the solar-system view at 3000 BCE and 8000 BCE closes on itself and Pluto sits on it; no jump when time is stepped across 9551 BCE, year 0 (old table edge), 4000 CE and 4050 CE.

### Tycho-2 faint stars (Fable round 3)
- Every tile's box holds its stars, including tiles that cross RA 0h and the two polar regions; a star just inside each edge of the screen is drawn (no tile dropped early) at fields of 1°, 12°, 60° and 150°, looking at the zenith, the horizon and both poles.
- Raising Settings > Faintest stars to 10 and zooming to a 10° field: faint stars appear a moment after the limit passes 6.6 (one fetch only), bright stars do not move, and the count grows smoothly from 27° to 12°.
- The picture at limit 8 (old maximum) and a 20° field is pixel-identical to the previous build apart from the few Tycho-only stars brighter than 8 (cone test drops nothing that was drawn): compare `starsDrawn` and a screenshot.
- Cone test with time running fast (1 day/s and 100 yr/s) and during a slew: no star or tile missing at the screen's edge; very wide fields (150° to 200°) and camera mode draw everything they did.
- Match my sky 6.0 with reach 4 at a 110° field: rings stay near 6,000, the limit steps down in 0.1 mag, no flicker of single stars while panning; at a 12° field every star to V 10 has a ring; nothing is drawn under the ground or skyline; with the ground off stars below the horizon show.
- Extinction: a V 9.9 star near the horizon drops out before one overhead in Match my sky (limit 10).
- Tap a faint star: sheet shows "TYC R-N-C", V, B−V, RA/Dec of date and J2000, rise/set/highest, proper motion, source line; the selection mark sits on the star and follows it as the sky turns; tapping where a Hipparcos star and a Tycho companion coincide picks the brighter.
- Search "TYC 4745-785-1" (also "tyc 4745 785 1"): one result; choosing it from a cold start (file not loaded) centres and describes the star; a well-formed name that is not in the file selects nothing and shows no error; "TYC 0-1-1" and "TYC 1-1-9" give no result.
- `FaintStars.TryParse` accepts ids and typed names and rejects out-of-range numbers; `Remember` rejects a record with a non-finite value, a wrong id or fewer than six numbers; `ObjectDescriber.Describe("tyc:…")` is null before `Remember` and a full sheet after; B−V 99 gives no colour row.
- Survey photo on a faint star's sheet asks for its J2000 position at the star field size.
- Time travel to 3000 BCE with a 5° field and limit 10: faint stars shift by their proper motion (a fast one, about 1″/yr, lands within 5 % of the rigorous position), re-done only when the date moves 20 years; animating at 100 yr/s stays smooth.
- Leave the sky page and come back: the file is not fetched again; live sky and camera mode draw faint stars in place over the picture.

### Missing bright stars restored
- Sky view at default settings (limit 6.5), no faint file loaded: ξ UMa closes the Great Bear's hind foot (figure line ends on the star), ξ Sco, γ¹ Vel beside γ², the star 90″ south-west of Acrux, η Car in the nebula, Mizar B beside Mizar at a 1° field; first frame time as before.
- Tap γ¹ Vel: sheet shows magnitude 4.27, type B1IV, Catalogue "TYC 8140-6534-1 · HD 68243", the Source row, no distance rows, rise/set; the selection mark follows the star; survey photo opens at its position.
- Tap ξ UMa: sheet shows HIP 55203 · HD 98230, no distance (no parallax), proper motion 0.745″ per year; at 3000 BCE the star has moved about 1° and the figure line follows it.
- Search: "xi UMa"/"ξ UMa" and "Alula" find ξ UMa; "HD 68243" finds γ¹ Vel; "TYC 8140-6534-1" returns the main-list star (id hip:1533489176), "TYC 4745-785-1" still returns the faint-file star; "HIP 1533489176" finds nothing.
- Tools page star picker and Showpieces still resolve every "hip:" id (none of the old ids changed).
- Limit 8 at a 20° field: the only differences from the previous build are the restored stars and the 14 wide companions now drawn from the faint file; no pair of discs on one star.
- Deep-sky marks: Atlas with Settings > Faintest stars at 10, 10° field in Virgo: galaxies to magnitude 12 only (none of 12.1 to 14), Messier objects all present; default settings at 110°, 60° and 10° fields, and limit 8 at 27°: the same marks as the previous build; Match my sky unchanged.

### Radial velocities and space motion (Fable round 4)
- `StarProjector.Project(CatalogStar)` equals `Project(ra, dec, pm, pm, plx, rv)`, and its RA/Dec of date agrees with `PositionAt` precessed (the details sheet's two routes agree).
- `StarProjector.Altitude(..., rv)` equals `Project(...).AltDeg` for α Cen at 3000 BCE (telescope targets list and details sheet agree).
- SUPERSEDED (Sirius RV now -7.7 km/s). As first written: Details sheet in the app: Sirius shows "Radial velocity −5.5 km/s (approaching)"; a star without one has no such row; α Cen A and B show the same proper motion (3.686″) and distance (4.37 light-years).
- Sky view at 3000 BCE and 10,000 BCE: α Cen A and B drawn as one close pair (not two stars half a degree apart); constellation figures unbroken; no star jumps when the date crosses a 0.1-year step.

### Sky view observing aids (Fable round 4)
- Settings › Instruments: add one of each kind (the form's fields change with the kind), bad numbers show the error line and add nothing, Remove works, removing the shown instrument turns the outline off and removing an earlier one keeps the outline on the same instrument.
- Layers › Field of view: Off / each instrument; the circle at the view centre has the right size against two stars of known separation (10×50 on the Pointers of the Plough: Dubhe to Merak 5.4° fits inside 6.5°) at fields of 110°, 20° and 3°, in the all-sky view, in live sky and in camera mode.
- "Field of view on the selected object": the outline sits on the tapped object and follows it as the sky turns; with nothing selected it is at the centre; off-centre near the edge of a wide view the circle is still a circle of the right size.
- Camera frame: long side level with the horizon near the horizon and at 60° altitude; a turn of 90° stands it upright; looking at the zenith it follows the screen; the text beside the outline stays on screen and off the header and button column.
- Moonlight, full Moon 40° up, Match my sky at 6.5: stars thin towards the Moon and towards the horizon, to about magnitude 4.3 at 90° from it; the Milky Way is gone; the sky has a blue tint, strongest round the Moon; Layers › Moonlight off restores the dark-sky view exactly.
- Moonlight by phase: nothing visible from a 2-day crescent low in twilight; quarter Moon loses about 0.7 mag at 90°; `AstroTool.sky.moonlightState()` matches a hand calculation of Krisciunas & Schaefer's formula for one direction (Moon altitude 50°, phase angle 0, k 0.25, ρ 90°, altitude 45°: about 3.6 mag/arcsec² brighter).
- Moonrise and moonset with time running at 1 min/s: no jump in the star count or the sky colour as the Moon crosses the horizon; with a terrain skyline the same.
- Atlas mode (Match off): quarter Moon at a 110° field leaves the stars as they were; full Moon thins them; at a 12° field with the limit at 10 the faint (Tycho-2) stars thin too; deep-sky marks and planets do not change in the atlas, and do in Match my sky.
- Moonlight with Daylight on: no change by day; in twilight the Moon adds little; under Match my sky at 4.0 (city) the full Moon costs well under a magnitude.
- Milky Way with a quarter Moon in Match my sky 6.6: fainter near the Moon, Sagittarius clouds last to go; panning and time running fast leave no blocky edges or flicker.
- Grid › RA / Dec (equinox of date): today it lies on the J2000 grid to within 0.4°; at 1500 BCE its pole is about 19° from the J2000 pole and sits on the point the sky turns about (the Celestial equator layer coincides with the grid's 0° circle); 0h on the grid's equator is on the ecliptic.
- Grid of date against a catalogue: for a tapped bright star at −128 (Hipparchus) and +137 (Ptolemy) the RA/Dec read off the grid agree with the sheet's "RA/Dec of date" to the grid's reading accuracy; Spica at −128 is about 6° west of the autumnal equinox.
- Grid labels: hours along the equator, degrees down the hour circle nearest the centre, the tag "· J2000" or "· equinox of date (−1499.3)" on the degree label nearest the centre; the option text in Layers shows the same epoch; labels hide with Labels off and never sit under the header or buttons; the J2000 grid's lines are where they were.
- Idle redraw responsiveness: after a minute idle at a wide field the first touch, pinch, wheel, button zoom, search-and-centre and live-sky start all draw on the next display frame; the header's azimuth read-out, the clock and the selected object's sheet keep updating.
- Idle redraw with time at 10×, 60× and 1 h/s: motion as smooth as before (rates above 30× unchanged); paused: no redraws at all until something changes.

### Historical eclipse tool (Fable round 4)
- Tools page: the card shows after the heliacal card; default years are the clock's year ± 25; BCE/CE selects work (1 BCE = astronomical 0); swapping from and to still searches the right span.
- "Other place" shows lat/lon/height fields prefilled with the site; a latitude of 95 gives the message and no search.
- A span over 500 years is cut to 500 with the message naming the years searched.
- Find eclipses: the button shows "Searching… n %", the page stays responsive (scrolls) meanwhile, Cancel stops it with "Search cancelled", leaving the page mid-search does not throw.
- Results: count line "n of m eclipses · place"; "Seen here only" and "Penumbral" filter without a new search; more than 200 rows shows "Show more".
- Tap a solar row: greatest eclipse, kind, ΔT, window rows with percentages, the five-row ΔT table (tap a row: contacts table follows it), totality duration; text wraps and the tables scroll sideways on the phone.
- Tap a lunar row: contacts table with five altitude columns and the Sun column; P/U notes readable on the phone.
- "Sky ›" on a solar row opens the sky view paused at the local maximum with the Sun selected, and the Sun is visibly eclipsed for a place inside the path; on a lunar row the Moon is selected at greatest eclipse.
- With "Other place" the note under the list says the sky is drawn for the app's site.
- SUPERSEDED (threshold now about 1130 BCE). As first written: DateNotice under the buttons warns for a span centred before about 1300 BCE and is silent for modern years.
- Changing the ΔT model in Settings and searching again changes the nominal ΔT and σ on the card (model name shown).

### Source check of from-memory values
- App: the caution flag now appears when animating across about 1130 BCE (not 1300 BCE); DateNotice warns for a span centred before about 1130 BCE.

### Binary motions, ΔT lunar correction, grid culling (Fable round 5)
- SUPERSEDED (values replaced by 'ΔT refit and eclipse extras' (12,001 s in 11,256–12,179; Qufu 20,259 s; 97 s)). As first written: Historical eclipses card: 15 Apr 136 BCE Babylon nominal ΔT 12,010 s inside 11,258–12,181; 4 Mar 181 BCE 12,565 s inside its window; 17 Jul 709 BCE Qufu nominal 20,282 s at the lower limit (was 20,169); Espenak–Meeus column 42–122 s higher than before at these dates.
- SUPERSEDED (97 s, not 122 s; description sentence per 'ΔT refit and eclipse extras'). As first written: Settings › ΔT model: description ends with the sentence about the term before 755 CE; Time systems card at 763 BCE shows ΔT 122 s larger than 1.11.0.
- Sky view, grid alt/az, RA/Dec (J2000) and RA/Dec of date at fields 185°, 110°, 60°, 20°, 5°, 1°, rolled and at the zenith and horizon: lines and labels look as in 1.11.0, no missing segment at a screen edge, no gap where a line crosses the horizon.
- Grid with refraction switched off and on, and with the clock running fast: lines follow the sky (no stale grid after a time jump or a site change).
- All-sky view (fov 185) and camera/live mode with a grid: complete.

### DE441 fit extended (Fable round 6)
- Time bar and Time panel at 9600 BCE (Göbekli Tepe) and at 9999 BCE: no "outside checked range" flag; the ΔT caution shows ± 1.1 to 1.2 days and the "half a day or more" wording.
- Time panel at 3500 CE and 9999 CE: no "outside checked range"; ΔT caution only.
- Sky view at 9600 BCE and 9999 BCE: Moon, planets and Pluto drawn, no stall when stepping the date (Pluto needs no crawl anywhere the date fields reach).
- Solar-system view at 9999 BCE and 9999 CE: all planets and Pluto on their orbits, no jump when animating across 9501 BCE, 8501 BCE, 6501 BCE, 3000 CE, 5500 CE, 8000 CE.
- Tools › Historical eclipses: year fields accept 9999 BCE and 9999 CE; a search over 9620–9580 BCE runs and lists eclipses.
- Settings › Data and accuracy: the long-term accuracy paragraph shows the new span and figures.

### ΔT refit and eclipse extras (Fable round 6)
- Supersedes under "Binary motions, ΔT lunar correction, grid culling (Fable round 5)": `DeltaT.LunarEphemerisCorrection` is 33.3 s at −135, 89.9 s at −708, 96.7 s at −762, 164.2 s at −1222, 591.9 s at −2999 (0 at 755 and after, 0 for NaN, zero slope at 755).
- Supersedes there: card values are now 136 BCE Babylon nominal 12,001 s inside 11,256–12,179; 181 BCE Chang'an 12,556 s inside 11,828–12,751; 709 BCE Qufu (35.53° N 117.02° E) nominal 20,259 s, 7 s below the window 20,266–21,200; Time systems card at 763 BCE shows ΔT 97 s (not 122 s) above the published value.
- Settings › ΔT model: both descriptions end "0.42 s × centuries before 755, squared: 97 s at 763 BCE".
- Card: search with "Other place" (Babylon 32.55, 44.42; 140–130 BCE; Solar), tap "Sky ›" on 15 Apr 136 BCE: the sky view shows the Sun totally eclipsed about 35° up in the east-south-east, the place label is the amber button "Viewing from 32.55° N, 44.42° E · ↩ <site>"; tapping it returns to the own site and the label is plain again.
- Sky labels keep clear of the amber button (sky.js measures `.sky-loc`); on the phone it sits under the heading line and does not cover the buttons at the right.
- Card, open a solar eclipse: "What a record says" row; kinds list for the Sun has nine entries, for the Moon three; choosing "A timed contact…" shows contact, value, unit, reference and ± fields on one wrapping row; "At another place" shows lat/lon.
- Card: add "Total here", then "A timed contact" (first contact, 24 ° (UŠ), after sunrise, ± 2): two rows with ΔT ranges, an "All 2 together" row, and the sentence saying whether the nominal ΔT agrees or how many seconds and σ it is off; ✕ removes a row; opening another eclipse clears the list.
- Card: a statement that cannot hold says "no ΔT within … of nominal"; invalid latitude or time shows the message and adds nothing; "Working… n %" and Cancel appear on the phone for a sweep at 3000 BCE.
- Card, path sketch: amber band through or beside the white dot as the window table says (inside the band exactly when the nominal row says total/annular); blue dashes west and pink dashes east by the stated degrees; grid labels readable; for a modern eclipse (σ under a second) only the band and the note "less than the line's width"; for a partial eclipse no sketch.
- Path sketch at 3000 BCE (σ over 2 h): the view widens (up to ± 70° of longitude) and the three bands stay inside it; at latitude 65° the scale stays true (band not stretched).

### Sightline warning while visiting a place (main session, 2026-12-10)
- Open a place from the eclipse tool's "Sky ›" at a typed site, open Sightline: amber line names the visited place and says results/saved measurements are for it.
- Its "↩ my site" button returns home; the line disappears and latitude in the result changes back. Also logged as (Review fixes, eclipses/curvigram/zenith/sky): Sightline panel while visiting a place from the eclipse tool: tap "↩ My site" in the panel; δ, the Sun/Moon rows and the matches change to the home latitude shown in the line below them.
- At the own site (no visit) the line is absent; the panel layout is unchanged on a 411 px wide phone.

### Lunar crescent and Lunar Six (Fable round 7)
- Card: Tools shows "Lunar crescent and Lunar Six" between the lunar extremes and heliacal cards; default From is the current month and year, 13 months; "Find crescents" lists 13–14 months with the month in progress first.
- Card: Babylon chip sets 32.55, 44.42; From Mar 568 BCE, 14 months, names ticked: a row reads "Sat 22 Apr 568 BCE · I Nisannu · 30 days" (weekday as the app gives it) with sunset, lag in min and UŠ, age, q, V, Schaefer; DateNotice shows the ΔT caution.
- Card: tapping a month opens conjunction, the evenings table (first passing evening highlighted) and the mornings table; columns scroll sideways on a 411 px phone; the "q at ΔT ∓ σ" column only for ancient dates; hover or long-press on the q, V and Schaefer cells gives the wording.
- Card: "Lunar Six of this month" fills the table (six rows: day, date, from–to, min, UŠ, ΔT ± σ), the two sums and the month length; switching to Centres or Site skyline and pressing again changes the heading and the values.
- Card: 2000 BCE, 26 months from Jan: the month of 23 Jun 2001 BCE shows the amber "Hangs on ΔT" line.
- Card: "Sky ›" on a month row opens the sky at the best moment with the Moon selected, as a visit when the place was typed (amber "Viewing from" button).
- Card: 1300 months runs with a moving percentage and Cancel works; 1301 is cut to 1300 with the message; an invalid latitude gives the message and no search.
- Card: a site without a skyline, or "Other place", has the Site skyline box disabled; with Old crescent unticked there is no mornings table and KUR says why.
- Card: the "Sky and horizon settings" fold opens and closes and reads well in the dark theme (it borrows the DateNotice style).

### Normal Stars and close approaches (Fable round 7)
- Card: opens on the Tools page after Historical eclipses; body chips switch the span to 1 month (Moon) or 1 year (planet); Babylon chip fills 32.55 / 44.42; "Find passages" shows progress and Cancel.
- Card at 360–411 px: the five-column table fits or scrolls sideways without breaking the page; tapping a row opens the detail under it and tapping again closes it; "Show more" appears past 300 rows.
- Card detail: Normal Star line (number, written name, meaning), time with LMT/zone label and UT, above/below in cubits and degrees, altitudes, occultation lines with dark/bright limb, the four night rows (grey when one is down), the ΔT table for the Moon.
- Card: changing the cubit preset and running again changes the cubit columns only; "Other…" accepts 2.2; the source line under the row changes with the preset.
- Card: "Seen here only" and "Occultations" filter without a new search; the count line reads "n of m passages".
- Card: "Or a star" finds "Sirius", "δ Sgr", "HIP 85927", shows the chip with magnitude, ✕ removes it; an unknown name shows the message.
- Card: the Normal Stars list (details element) shows 37 rows with longitudes for the typed year; changes when the year changes.
- "Sky ›" from a Babylon search: sky view at the passage (or the disappearance), amber "Viewing from Babylon" label, Moon selected; own site unchanged afterwards. From the current site: no visit.
- DateNotice under the button follows the typed year (caution before about 1130 BCE).

### Eclipse record statements (Opus round 8)
- `ObserverClock` with `LocalClock.ApparentSolar` at 44.42° E: offset − LMT offset = equation of time (−4.9 min on 2026-01-04, −0.2 min on 2026-04-14); label "LAT"; `FromLocal(Local(t))` returns t within 1 s; FixedOffset uses the offset at −135 and 2026 alike.
- Card: Other place, Clock = Standard time UTC+3, search, open an eclipse: an extra "UTC+3" column in the contacts table = UT + 3 h; "Sky ›": the time bar shows UTC+3 at a 136 BCE date and at a 2017 date; with Sundial it shows LAT; with Local mean time LMT; the device zone never appears for the typed place.
- Card, What a record says: kinds list has "rose/set eclipsed by…" with magnitude, unit (fraction, fingers/digits, fēn 10, fēn 15) and ±; Timed shows contact and a grouped "Counted" list (moonrise, gēng and Moon altitude only for lunar; Sun altitude only for solar); each clock shows its own inputs (shí: branch with hours, half, kè, ±; gēng: watch, point, dusk kè; seasonal: "in hour no." / "hours passed"; altitude: unit, cubit size, side) and kè-day select for the Chinese ones.
- Card: the Horizon row (Flat / Skyline ° / Eye height m with the dip shown, limb select) appears for horizon statements and not for sundial, mean time, kè and shí; the added row's text ends "horizon −0.10°, lower limb" when not flat.
- Card: switching an open solar eclipse's "Counted" to gēng and then opening a solar eclipse falls back to "after sunrise"; invalid entries (kè over the day, hour 13, altitude 100°, skyline 20°) show a message and add nothing.

### Castor, γ Vir, Miras (Opus round 8)
- Star sheet of Mira: Magnitude row says "at its brightest, as drawn (GCVS maximum; Hipparcos measured 6.47 on average)"; "Variable star" row present; Algol shows "β Per: Algol-type eclipsing binary (GCVS EA/SD), V 2.12 to 3.39, period 2.867 days".
- Sky view at default limit: Mira, R Leo, R Hya, χ Cyg drawn; nothing new at R Leo's place in the faint layer (no double dot).

### Babylonian calendar and planetary phenomena (Opus round 8)
- Planetary phenomena card: on the Tools page after Close approaches; planet chips toggle; Babylon is the default place; Arcus visionis is the default rule; AV box blank = Ptolemy; physical rule shows k, humidity, skyline.
- Card: "Find phenomena" shows progress and Cancel; 5 planets × 100 years finishes (PC est. 15–20 s with dates); the table scrolls sideways at 360 px; "Show more" past 300 rows.
- Card: Babylonian column off hides the column; missing apparitions show the note and "—"; "Sky ›" opens the sky at the phenomenon with the planet selected and the Babylon visit label.
- Normal Stars card: "Babylonian dates" adds a column and a detail line; Moon × 32 stars for 20 years with dates still finishes (est. +1–2 s on a PC); progress reaches 100 %.
- Crescent card: "Babylonian calendar" names each month as P&D (e.g. VAT 4956 year: "I Nisannu · Nbk II 37" on 22 April 568 BCE); the Lunar Six table gets a Babylonian column; Eye height 30 m changes ŠÚ/na/ME/GE₆ by about ±0.5 UŠ and the subtitle shows the dip.

### Zodiac and Goal-Year texts (Opus round 9)
- Planet card, Years mode: "Babylonian zodiac" on by default adds a Zodiac column (e.g. "3.9° ḪUN"), the select switches Britton/Huber, hover shows the offset and a boundary warning within 2°.
- Planet card: "ΔT ± σ" adds a column, blank for most rows, "−1 d / 0" style where a day moves; the run takes about three times as long; note gives σ.
- Planet card, Goal-Year mode: SE 100 with all planets and passages finishes (PC est. 1–2 s); sections in the texts' order Jupiter 71, Jupiter 83, Venus, Mercury, Saturn, Mars 79, Mars 47; "m" marks a month shift; "not predicted" rows dim; Moon line names SE 81/82; Saturn Γ SE 41 7 I → predicted 1 I SE 100, computed 30 XII₂ SE 99.
- Planet card: switching Years ↔ Goal-Year keeps each mode's inputs; Run in one mode clears the other's results; the DateNotice follows the goal year (SE − 311).
- Normal Stars card: "Babylonian zodiac" (on by default) adds a column on rows, a Zodiac column in the Normal Stars list (e.g. Regulus in A, Spica near 29° ABSIN around −100), and a detail line for mover and star.

### Source check 2 (Opus round 9)
- Card: open a Song-dynasty eclipse (e.g. 1059 or 1221): "Song count" is ticked and the shí list reads zǐ 00:00–02:00; open a Tang or Ming eclipse: unticked, zǐ 23:00–01:00.
- Card: "kè after midnight" 25 with ± 0.5 at Chang'an gives the same ΔT range as a sundial time of 6.12 h ± 0.24 h (6:07 ± 14 min); 100 is rejected ("0 to 99").
- Card: the kè select reads "100 kè (to 1628)", "96 kè (Liang 507–544; from 1628, Qing)", "108 kè (Liang 544 – Chen c. 560)", "120 kè (5 BCE; Wang Mang)"; the note under the statements cites Suishu, Stephenson 2007, Sôma et al. 2004 and Huber and De Meis 2004.
- Lunar crescent card: the rules legend names Bruin 1977 and Fatoohi 1998 for L12 and "his rough formula" for F; no verdict changes against the round-7 numbers.
- Eclipse card: the eye-height dip for 12.5 m still reads 0.10° (formula unchanged, comment only).

### Round 9 follow-ups (main session)
- Normal Stars and eclipse cards: the cubit select lists "2.2° · 24 fingers" second; picking it gives finger 0.092° and the selection survives a rerun.
- Planet phenomena card: the note under the results says almanacs list stations in right ascension.

### Sky view: true-of-date grid, instrument cycling, field stop (Opus round 10)
- Grid "RA / Dec (true equinox of date)" at 2026: a star's apparent RA/Dec in the info card sits on the grid within a pixel at a 0.5° field; the degree label reads "true equinox of date (2026.9)".
- Grid of date at −2999 and −9499: label "true equinox of date (−2999.x)", lines shifted from the mean-of-date ones by under 20″ (not visible above a 1° field); still rebuilt only when the date moves 0.05 yr.
- Sky view, phone: with the two seeded instruments a ◎ button sits under ☰ (44 px, same as the others); taps go off → binoculars (button reads "6.5°", highlighted) → telescope (its field, e.g. "49′") → off; the choice survives a restart and Layers › Field of view shows the same pick.
- Instrument cycling skips an instrument whose numbers give no field; with no instruments the button is absent; star and grid labels never sit under the taller button column (live sky with record/calibrate buttons too).
- Settings › Instruments › Add: Telescope, "Field from" = Field stop, 600 mm, 25 mm eyepiece, stop 22.7 mm → listed as "… · 24× · 2.2° (field stop 22.7 mm)"; the sky view's circle is 2.17° (22.7 / 600 × 57.2958°); switching "Field from" back shows the apparent-field box again.

### Goal-Year Moon sections (Opus round 10)
- Planet card, Goal-Year mode: a "Moon" chip appears (on by default); with no planet and Moon on, Compare runs; with neither, "Choose at least one planet or the Moon."
- Planet card, Goal-Year SE 194, Babylon, Moon only: progress runs to 100 % and Cancel stops it; three tables (sums, Lunar Six, eclipses) under "Moon · goal year SE 194".
- Planet card: Lunar Six cells show dim source, bold predicted (with "c"), computed and "Δ …, day …"; day 1 column reads "30" or "1"; the stats line under the heading lists six names.
- Planet card: switching to Years mode and running clears the Moon tables; running Goal-Year with Moon off shows the "(not chosen)" note.
- Planet card on the phone: the Lunar Six table (8 columns of stacked cells) scrolls sideways inside its frame; Moon run time on the phone.

### Curvigrams (Opus round 11)
- Tools › Curvigram: with saved sightlines, the list (inside "Choose sightlines") shows each with its altitude, ± values and δ; All/None and single ticks change the curve at once; deleting a field-log row updates the card.
- Run the test: button shows "Testing… n %", Cancel stops it with "Test cancelled."; same seed twice gives the same p and peaks; another seed differs slightly.
- Changing the epoch, limb, lunar lines or stars keeps a finished test; changing the structures or the horizon option drops it.
- Plot: white curve, orange ticks, grey 95 % band and dashed mean after a test, z panel below with peak labels; yellow/blue/pink target lines with rotated labels not overlapping the curve badly; hover (Windows) or long-press (phone) on a line shows its title.
- Plot range "all targets" widens to every line; "the data" keeps at least 20°; the SVG fits the phone's width and the text stays readable.
- Stars box: "Sirius, Capella, xyz" draws two pink lines and says "Not found: xyz".
- Horizon option "this site's skyline" appears only when a skyline is set, and the test then runs on it (compare p with "own altitude").
- Copy table: pasted into a spreadsheet gives the '#' header lines, then one row per structure with δ, σ, nearest target and distance in σ.
- Sightline panel: "Save to log" message mentions the curvigram.

### Saros scheme and text comparison (Opus round 11)
- Windows app, Tools › Historical eclipses › "Babylonian Saros scheme": the default (Early, Lunar, −440 … −400) lays out with rules at group openings; Cancel works.
- Same, Both, −300 … −240, phase "After the c. −250 revision": solar rows interleave with lunar ones; missed eclipses in amber with onsets.
- Same, "Your own": row 1 = −746 Feb 6 gives the same rows as Early; a bad row or day gives the message; the 300-year limit message.
- Windows app, Tools › Planet phenomena › Goal-Year text: "Compare with a text" with the LBAT 1285 lines; bad lines in amber with the reason; the cubit select changes passage fingers.

### Zenith passages and gnomon (Opus round 12)
- Windows app, Tools › Zenith passages: default year and site, Compute shows the progress text, Cancel says "Cancelled."; a site at 40° N gives the outside-the-tropics note.
- Same card: passage tables (±4 days, the passage row highlighted, "disc over the zenith" on 2–3 days); interval rows with 13/20 marks; BCE year (e.g. 500 BCE) gives Julian dates and the DateNotice.
- Same card: horizon calendar with a saved skyline vs level horizon; the limb select changes azimuths by about 0.3°; nadir checkbox adds rows; hover titles show miss and step.
- Gnomon: height, slope, facing, square-to-surface tick update the numbers and plot at once; a vertical wall with a plumb gnomon shows the message; "Sky's time" copies the sky's instant.
- Gnomon plot: N at top on a horizontal plane, yellow/white/blue curves, white equinox line straight, hour labels readable, orange shadow and thick penumbra; southern-hemisphere site curves on the south side.

### MUL.APIN and decans (Opus round 12)
- Labels read "APIN Plough", "MUL.MUL Bristle", "KAK.SI.SA₂ Arrow" etc. (subscript digits render on Windows and the phone); they give way to star and constellation names, not to deep-sky labels.
- Figures sit on the right stars at 1000 BCE and today: Plough on α, β Tri + γ And; Field on the Square; Bow ε–σ–δ–ω CMa with κ Pup ringed; Pleiades ringed; region-only names (Ewe, Dog, Stag, Zababa, Eridu, Harrow) are labels without lines.
- Layer works with the time travel (precession moves the figures with the stars), mirror/table chart, camera mode, and after the fainter catalogue part arrives (18 And ringed).
- Tools › MUL.APIN: the star list table fills (65 rows) on Windows and the phone; columns scroll sideways on the phone.
- Changing epoch, latitude, place, AV offset and "count uncertain" recomputes at once; AV offset clears an old scan.

### Review fixes, eclipses/curvigram/zenith/sky (Opus round 13)
- Gnomon: set slope 90, facing 90 (east wall), then slope back to 0: the plot keeps north at the top (June noon shadow points north at 50 N), "On the surface" up = north, and the solstice φ/ε line gives the site latitude and about 23.4°.

### Review follow-ups (main session, round 13)
- Alerts: visit a place from the eclipse card, then change the ΔT model in Settings (which reschedules): the scheduled alerts stay for the saved site (AlertService uses LocationService.Saved), and a tour place doesn't move them either.
- Alerts with no saved site yet (first run, before a place is chosen): Upcoming still uses the shown place.
- Settings while visiting a place: an amber note says it is a visited place; "↩ My site" returns home and refreshes the Observer card and the prefilled coordinates.
- Sky view with data/mulapin.json missing or broken: one console error, no fetch per frame; the rest of the sky draws normally.

---

### Review-doubt fixes (Opus round 14)
- App: visit a guest place, open Tools > Curvigram: latitude = own site's, note and skyline option name the own site.
- App: open the Sightline panel at a guest place, tap the top-bar guest label: δ and matches change to the own site.

### Medicine wheels (2026-12-11; Core tests MedicineWheelTests.cs pass; the card was compiled, never opened)
- Tools › Medicine wheels: the card renders below Zenith passages; "About these sites" opens and reads correctly; the plan shows O and
  cairns A–F with orange (solstice), blue (star) and grey lines and a dashed F–D.
- Lines table at 1700 CE: Eddy δ column matches the data (EO +23.6 … EB +14.1); the "here" δ within 0.25° of it; F→D has "*".
- Change the epoch (e.g. 1000 CE, 2000 CE, 3000 BCE via the era select): Δδ and target azimuths change smoothly; tolerance field works.
- "Compute the wheel's skyline": shows tile counts, progress, Cancel works; afterwards the horizon switches to "Skyline profile" and the
  message lists the skyline altitude along each line beside Eddy's dips (do they agree within ~0.5°? FO should be clearly positive).
- With the app's site set to the Bighorn preset and a saved skyline, "use this site's saved skyline" appears and works.
- Heliacal "Compute": Aldebaran about +6 d, Rigel +34 d, Sirius +57 d at 1700 CE (published horizon, AV 11°); no UI freeze.
- Scan 1000–1900 every 50: progress and Cancel; the Aldebaran line reads about 1190 CE; table columns line up; 400-epoch limit message.
- Pole and zenith table (−9000 to 2000 every 1000): Thuban near the pole about −2800 if the step hits it, Polaris at 2000; Capella column.
- "Copy the lines for the Curvigram card", then paste into the Curvigram card: 10 rows parse with latitude 44.83 and no problems.
- Narrow (phone-width) window: tables scroll inside data-wrap; nothing overflows the card.

## Tier 3: needs the phone

Performance, sensors, Android-only behaviour. Follow the phone notes in the header and tell the other session first.

### Milky Way layer (subagent, 2026-12-09; offline renders of the map and of sky.js's painter looked right)
- Start-up: first picture of the sky is not delayed; `data/milkyway.bin` is fetched once, after it (Android and Windows).
- Perf (Record performance, S24 Ultra 411x755): phase "milkyway" well under 1 ms average while panning, near 0 when still; total p50 still about 2.5 ms.
- Low-end phone: panning stays smooth with the layer on (if not, lower MW_TEXELS in sky.js).

### Telescope targets: survey photo (subagent, 2026-12-09; unit tests already run: SurveyImageTests)
- Phone at dpr 3.5: image sharp at sheet width, sheet still scrolls smoothly; memory steady after 20 photos.

### Match my sky, fainter stars, fade sliders (1.7.0, 2026-12-08)
- SUPERSEDED (star count now 41,205). As first written: Phone: time to draw one frame with match on at limit 8 in the whole-sky view (41,057 stars).
- Phone: start-up time and the 5-year catalogue resend now that the catalogue is four times larger.
- Match-my-sky strip on the phone: does not cover the live-sky buttons or the object sheet's close button.

### Record performance switch (1.7.1, 2026-12-09)
- Switch off: no AstroToolPerf lines in logcat and no extra JS-to-.NET calls every 10 s.
- Switch on: one summary every 10 s while the sky view is open; first summary has the device and start lines.
- Summary numbers are sane: draws, p50 <= p95 <= max, fps only from draws under 250 ms apart, phases add up to about p50.
- Start lines after a restart with the switch on: mauiBuilt < skyPageRendered < skyInit < catalogBuild/Send < firstFrame.
- Measuring build (`build-apk.ps1 -Measure`): switch shown on with "always on in this test build", even if saved off; a normal build keeps the saved value and the device line has no "measuring-build".
- Going to the background writes a summary within 2 s (Window.Stopped); a paused web view gives "view {}" not a hang.

### Sky updates send only what changed; live sky eased (1.7.3, 2026-12-09)
- Phone: frameSend p50 well below the 30-40 ms seen before; live sky fps near 60.

### Catalogue start-up (subagent, 2026-12-09)
- Phone (S24 Ultra, measuring build, three cold starts): `catalogBuild` + `catalogSend` against 180 ms + 240 ms before; time to first full draw; no long frame when the fainter part lands.

### Telescope targets: showpieces list (2026-12-09)
- Phone: `Tonight` for a 24 h polar window off the UI thread, no stall in the sky view; time it.

### Date-range warning (Fable round 3)
- Looks: notice colours against app.css surfaces (contrast of the dim text on the tinted background ≥ 5:1); the ⚠ glyph renders on Android.

### Tycho-2 faint stars (Fable round 3)
- Phone (S24 Ultra, measuring build): cold start unchanged at defaults; perf.log `faint` phase and `faintMax` at a 10° field with limit 10, and in Match my sky with reach 4 at a wide field; frame rate while panning both; memory after the file loads (file 3.3 MB + 3.8 MB of unpacked directions).
- Android: `fetch('data/tycho2.bin')` works from the APK's assets (as `milkyway.bin` does) and the APK grew by about 2.9 MB.

### Compile check (every round)
- Android build compiles (only the Windows target and the tests project were compiled so far). One build of the Android target covers all rounds; logged identically under: Compile check; Pluto deep-time correction; Historical eclipse tool; Binary motions, ΔT lunar correction, grid culling; ΔT refit and eclipse extras; Normal Stars and close approaches; Eclipse record statements; Babylonian calendar and planetary phenomena; Zodiac and Goal-Year texts; Goal-Year Moon sections; Saros scheme and text comparison; MUL.APIN and decans. Pluto's `stackalloc`/`Span<double>` in `PlutoFit.State` is the one spot to watch.

### Radial velocities and space motion (Fable round 4)
- Sky view frame rate on the phone unchanged (110–120 fps live); `catalogBuild` / `catalogRest` start-up marks in perf.log unchanged within noise (file is 121 KB larger).

### Sky view observing aids (Fable round 4)
- Animating at 100 yr/s with the grid of date on: the grid glides (rebuilt every 0.05 yr) and the frame time stays under 5 ms on the phone.
- Idle redraw: at real time, still, 110° field, perf.log shows about 12 draws a minute (was about 120); at a 20° field about 48; at 1° about 16 a second with stars drifting smoothly (no visible steps); below 0.5° as before.
- Left open three hours on the charger at a wide field: perf.log draws per 10 s stay at about 2 and the phone stays cooler than on 1.10.1.
- Perf log on the phone: new phase `fov` appears only with an outline on; `sky`, `milkyway`, `stars`, `faint` with a full Moon up are within 0.3 ms of the same view with Moonlight off; panning stays at the display's rate.

### Binary motions, ΔT lunar correction, grid culling (Fable round 5)
- Phone perf.log with a grid on: `lines` phase within 0.3 ms of grid off at fov ≤ 110 while panning (was +2–3.5 ms).

### DE441 fit extended (Fable round 6)
- Timing on the phone: sky redraw at 9600 BCE no slower than at 5000 BCE.

### ΔT refit and eclipse extras (Fable round 6)
- Phone: time for one statement of each kind and for the sketch (PC: 4–125 ms and 22 ms).

### Lunar crescent and Lunar Six (Fable round 7)
- Phone: time for 13 months and for 1300 months today and at 2000 BCE (PC: 0.1 s, 8 s, 29 s); Lunar Six of one month (PC 25–155 ms).

### Normal Stars and close approaches (Fable round 7)
- Speed on the phone: Moon × 32 stars for 1 year and 20 years; Saturn × 32 stars for 500 years (PC: 0.1 s, 2 s, 3 s).

### Eclipse record statements (Opus round 8)
- Phone: time for a seasonal-hour and a night-watch statement (PC 130–530 ms) with progress and Cancel.

### Castor, γ Vir, Miras (Opus round 8)
- Start-up time on the phone with the larger stars.csv (+146 kB): bright-list load not slower than before (perf.log).

### Curvigrams (Opus round 11)
- "Paste from clipboard" on Windows and on the phone (Android clipboard permission prompt, if any).
- Speed on the phone: 50 sightlines × 5,000 runs (PC 0.12 s).

### Saros scheme and text comparison (Opus round 11)
- Phone: Saros mode on a narrow screen (the table scrolls sideways); time for 300 years, Both.
- Phone: typing in the compare box (keyboard, the ; of sexagesimal values) and the time for 85 lines.

### Zenith passages and gnomon (Opus round 12)
- Phone: the card's tables scroll sideways; year scan time on the phone (PC 0.3–0.5 s).

### MUL.APIN and decans (Opus round 12)
- Phone: frame time with the layer on, wide view (Node timing 0.09 ms/frame on the PC).

---

## Tier 4: needs a source or the owner

Blocked on a book, a downloaded data set or an owner decision. Queue the questions for the owner with a default and keep working.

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
- Phone: time for 100 and 500 years of both kinds (PC: 2 s and 9 s); decide whether the 500-year cap should be lower there. [Blocked on: owner decision: lower the 500-year cap on the phone?]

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

- [Pluto deep-time correction] "Android build still compiles with `stackalloc`/`Span<double>` in `PlutoFit.State` (only th" is merged into the line under [Compile check] (Tier 3)
- [Radial velocities and space motion] "Heliacal rising of Sirius at Memphis, 3000 BCE and 2000 BCE (existing `StandstillHeliacalT" is merged into the line under [Binary motions, ΔT lunar correction, grid culling] (Tier 1)
- [Historical eclipse tool] "Android build compiles (only the Windows target and the tests project were compiled)." is merged into the line under [Compile check] (Tier 3)
- [Binary motions, ΔT lunar correction, grid culling] "Android build compiles (only the Windows target and the tests project were compiled)." is merged into the line under [Compile check] (Tier 3)
- [ΔT refit and eclipse extras] "Rerun the tests pinned to UT dates before 755 CE (list under round 5): they move again, by" is merged into the line under [Binary motions, ΔT lunar correction, grid culling] (Tier 1)
- [ΔT refit and eclipse extras] "Android build compiles (only the Windows target and the tests project were compiled)." is merged into the line under [Compile check] (Tier 3)
- [Normal Stars and close approaches] "Android build compiles (only the Windows target and the tests project were compiled)." is merged into the line under [Compile check] (Tier 3)
- [Eclipse record statements] "Android build compiles (only the Windows target and the tests project were compiled)." is merged into the line under [Compile check] (Tier 3)
- [Babylonian calendar and planetary phenomena] "Android target compiles (only Windows and the tests project were compiled)." is merged into the line under [Compile check] (Tier 3)
- [Zodiac and Goal-Year texts] "Android target compiles (only Windows and the tests project were compiled)." is merged into the line under [Compile check] (Tier 3)
- [Goal-Year Moon sections] "Android target compiles." is merged into the line under [Compile check] (Tier 3)
- [Saros scheme and text comparison] "Android target compiles." is merged into the line under [Compile check] (Tier 3)
- [MUL.APIN and decans] "Android target compiles." is merged into the line under [Compile check] (Tier 3)
- [Review fixes, eclipses/curvigram/zenith/sky] "Sightline panel while visiting a place from the eclipse tool: tap "↩ My site" in the panel" is merged into the line under [Sightline warning while visiting a place] (Tier 2)

---

## Counts and effort

| Tier | Checks | Of which SUPERSEDED | Rough effort |
| --- | --- | --- | --- |
| 0 data and machine | 31 | 1 | about half a day (read-only inspection plus a few loads of old saved files) |
| 1 Core unit tests | 258 | 24 | about 3 working days: 18 groups, roughly 1.5 h each, many already specified to the digit; the first hour is the stale pins |
| 2 Windows app | 217 | 9 | about 1.5 days for one person driving the Windows app (about 2 min per check; the long cards take longer) |
| 3 phone | 38 | 1 | about half a day on the phone (cold starts and perf runs dominate), plus one Android compile |
| 4 source or owner | 11 | 1 | owner dependent; about 1 h per item once the source or answer is there |
| Total kept | 555 | 36 | about 7 working days all told |
| Merged duplicates (listed above) | 14 | | |
| Total accounted for | 569 | | equals the 569 checks in the file before triage |
