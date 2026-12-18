# Next queue (coordinator; refill from docs/research/feature-gaps-2026-12.md and TESTS-DEFERRED.md)

Started 2026-12-17 night. Numbers = gap report §4 rank. Workers run in their own worktrees; merge after review.

## Merged (2026-12-17 night)
- W1 sightline methods + notes + methods paragraph (0e9f8b8) · W2 time stepping (5f62eb0) · W4 calendars (5a52dfe)
  · W3 compass trust (7d35b89) · W5 my lines, bearings, which-days (4b7626b) · W6 saved sites + horizon exchange (607e921).
- APK 1.23.0 built at c507ef1 (before W5/W6); rebuild after checks. Not on the phone yet.

## Running
- [W7] #14 survey-set mode (isolation worktree).
- [W8] #9 gyro-only heading fallback (manual worktree .claude/worktrees/w8-gyro, branch w8-gyro-heading).

## Next
1. Phone checks of 1.22.0: cutout strip in full-screen landscape, bars after keyboard, mode lock, camera remembered,
   keep-awake. Then #6 rest: in-app dimmer below system minimum, tap empty sky to hide controls, mode label kept
   visible when hidden, sky edge to edge (SafeAreaEdges.None + CSS insets).
(done) 2. #11 User-defined sky lines (declination/azimuth/altitude, labelled, saved) and bearings with distance to places.
(done) 3. #4 Saved sites list, each with its own horizon; KML/CSV import/export.
(done) 4. #10 Horizon/site exchange: Stellarium landscape, HeyWhatsThat, PeakFinder in; Stellarium + skyscapeR CSV out.
5. #8 North type on typed azimuths (true / magnetic+date / UTM / national grid); IGRF for old surveys.
6. #7 Instrument mode: theodolite / total station / compass readings reduced with a Sun sight.
(done) 7. #14 Survey-set mode (inclusion rules up front, keep every structure, feed the curvigram).
(done) 8. #9 Gyro-only fallback after one-tap alignment, drift shown.
9. #12 Mixed-source horizon with per-segment source and ±.
10. #3 photos on sightlines (in-app, in exports).
11. TESTS-DEFERRED Tier 2 (Windows app) checks, 54 lines; Tier 3 phone checks when the phone is reachable.
12. Release 1.22.x once phone-checked (standing release permission; needs full tests + APK verified).
13. Near misses: .ics export of site events; home-screen widget; parapegma builder; where-visible world map.

## Owner questions (defaults applied; from the gap report §6)
Instruments as well as phone (yes) · dozens of sites (full list) · photos inside the app (yes) · calendars: Maya and
Egyptian civil first · grids: UTM + British/Irish · no network forecast yet · uses Stellarium (yes) · file export +
"export everything" backup · not teaching · methods paragraph in plain English close to JSA style.
