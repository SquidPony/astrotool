# Next queue (coordinator; refill from docs/research/feature-gaps-2026-12.md and TESTS-DEFERRED.md)

Started 2026-12-17 night. Numbers = gap report §4 rank. Workers run in their own worktrees; merge after review.

## Merged (2026-12-17/18 night)
W1 methods+notes · W2 time stepping · W3 compass trust · W4 calendars · W5 my lines/bearings/which-days ·
W6 saved sites + horizon exchange · W7 survey sets · W8 gyro heading · W9 instrument + north type · W10 mixed-source
horizons. 1279 tests. Last APK built 1.23.0 at c507ef1 (before W5–W10); nothing on the phone since 1.21.0.

## Running
- [W11] photos on sightlines + ZIP bundle export (.claude/worktrees/w11-photos)
- [W12] night basics: dimmer, red completeness, tap-sky to hide, mode label in clean view, edge to edge (.claude/worktrees/w12-night)

## Next
1. When the phone answers: install the newest APK; run the Tier 3 checks (screen work, compass, gyro, camera).
2. Tier 2 Windows checks of tonight's features (one app instance at a time; start-app.ps1 snapshots data).
3. IGRF-14 file (owner OK needed) then pin declinations vs NOAA (Tier 4 lines).
4. (done, W13) .ics export of site events (solstice sunrise, standstill moonrise, heliacal risings) for a site and year range.
5. Android home-screen widget: tonight's Moon/twilight/next site event (offline).
6. (done, W15) Parapegma builder: heliacal/acronychal star phases for a latitude and epoch vs Geminus/Ptolemy Phaseis.
7. (done, W16) Where-visible latitude bands for a star at an epoch (Stellarium Object Visibility idea).
8. (running, W17) Star-name view across cultures (WGSN + sourced sets; licences in cultural-teaching.md).
9. Release 1.2x once phone-checked (standing permission; full tests + APK verified).
10. (done 2026-12-18) Removed 74 clean worktrees of merged branches; branches kept; agent-a3b91cc… (unmerged) kept.

## Owner questions (defaults applied; from the gap report §6)
Instruments as well as phone (yes) · dozens of sites (full list) · photos inside the app (yes) · calendars: Maya and
Egyptian civil first · grids: UTM + British/Irish · no network forecast yet · uses Stellarium (yes) · file export +
"export everything" backup · not teaching · methods paragraph in plain English close to JSA style.

## 2026-12-18 morning
- Done: W14 Windows checks (+9 fixes), W17 star names, W18 review fixes, W19 backup/restore, W20 polish + flaky test.
- Running: W21 curvigram per-site skylines, two-point azimuth with ±, "a few steps away".
- Next: Android home-screen widget (builds without phone); phone install + Tier 3 when it answers; IGRF (owner);
  release 1.25.x after phone checks; Tier 2 picker checks need a -Visible run when the owner is away.

## 2026-12-18 afternoon (after the usage-limit reset; owner: "a more measured pace") -- 1-2 workers at a time
- Merged since morning: W21 geometry, W22 widget, W23 fixes, W24 altitude graph, W25 dT areas, W26 device-bound
  backup rules, W27 deposit bundle. 1.26.0 at 165c5b2, 1537 tests, APK built (not on the phone: unreachable).
- Merged: W28 share a view, W29 comfort settings. Running: third review (W22-W28), W30 meteor showers.

### Next (in order)
1. [W29] Comfort settings: text size (whole app), colour-blind-safe line colours, adjustable live-sky steadiness
   (smoothing + dead band). (Sun-shot reduction already exists: InstrumentReduction.cs, W9.)
2. Third review of W22-W27 (resume agent a2f0dc714b4eea330) once W28 lands.
5. (done, W33) Haptic buzz (and optional spoken readout) when the live view centre reaches a chosen target or azimuth/altitude.
6. (done, W30) Meteor showers: small IMO table (dates, radiant, ZHR) into events; enum MeteorShower exists, check data.
7. (done, W34) Bearings to Mecca with historical qibla conventions, as presets of W5 bearings-to-places.
8. (done, W35) Sweep-trace horizon in camera mode (fast near-field skyline), source-tagged for W10 mixed horizons.
9. (done, W32) First visibility with extinction for any star/latitude (extend the heliacal Schaefer code).
10. Cloud forecast for a site via Open-Meteo, network, behind a default-off switch.
11. (1.28.0 installed 2026-12-18 18:32) Phone: install newest APK, Tier 3 checks; then release 1.26.x (standing permission).
12. IGRF-14 file (owner OK needed) then pin declinations vs NOAA.

## 2026-12-18 evening refill (read-only scout; each grepped as missing; re-grep before starting)
1. (done, W36) Rise/set azimuth through the year graph (Sun, Moon extremes) with skyline and sightline overlaid (S).
2. (done, W37) Orientation statistics for survey sets: circular mean, Rayleigh, Rao spacing, rose diagram, declination histogram (S/M).
3. (done, W38) Passage / light-box illumination: aperture geometry -> dates and minutes the beam reaches the back (S/M; Newgrange check).
4. (done, W39) Venus 8-year / 5-fold cycle card: synodic events grouped, azimuth extremes, 2920-day return (S/M).
5. (done, W41) Sun/Moon on a landmark: date list for a hill at distance/bearing/size with skyline and compass +- (S/M).
6. (done, W40) Atomic-write and corruption audit of every settings/data writer (S).
7. (done, W42) Old-date performance budget test at 9000 BCE / 3000 BCE / 9000 CE (S).
8. (running, W44) Chinese calendar and sexagenary dates with stated +- (M).
9. Easter / Passover: Julian and Gregorian computus vs astronomical paschal full moon (S).
10. (running again: measurements first; W43 branch w43-logscale: storage moved but measurements not written; review before merge) Field-log scale test (5,000 records) and, if slow, move off Preferences to GuardedJson files (S).
11. IGRF-14 checks (blocked on owner OK to download).
12. Cloud forecast via Open-Meteo behind a default-off switch (M).
