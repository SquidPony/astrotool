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
