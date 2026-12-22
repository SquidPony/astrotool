# Performance budget, 2026-12-21 (W42)

What the hot paths cost at five epochs, the limits now held by `AstroTool.Core.Tests/PerformanceBudgetTests.cs`, and
the answer to the open timing items of TESTS-DEFERRED.md. All numbers are from the development PC (16 threads,
Windows 11), wall time, median of the repetitions after one warm-up call.

## The budget tests

`PerformanceBudgetTests` (xUnit `Trait("Category", "Slow")`, in `AloneCollection`, so they run after the parallel tests
with nothing else on the test host) time each path at 9000 BCE, 3000 BCE, 2026, 3000 CE and 9000 CE. The engine's fitted
span is 9999 BCE to 9999 CE (`DateReliability.FirstYear/LastYear`), so 9000 CE is inside it. Each test asserts

- every epoch's median under the path's ceiling (about 4× the slowest epoch's median on a quiet PC), and
- every deep-time epoch within the path's factor of the 2026 median (the 2026 value floored at 1 ms; factors about 2×
  the largest ratio measured, at least 3).

A path over either limit is timed once more and fails only if it is over again, so one burst of load from another
program does not fail the suite. Plain `dotnet test AstroTool.Core.Tests` runs them (about 18 s of test time in all);
`dotnet test AstroTool.Core.Tests --filter Category!=Slow` leaves them out. `dotnet test` builds Debug: the medians below
are Debug, which for the eclipse search and the Moon landmark search is 1.7 to 3.5 times slower than Release here (the
app runs Release).

## Measured medians (ms), Debug, quiet PC

| Path (what one call does) | 9000 BCE | 3000 BCE | 2026 | 3000 CE | 9000 CE | Ceiling | Deep time ≤ |
|---|---|---|---|---|---|---|---|
| Sky frame, steady (`BuildFrame`: horizon matrices, bodies, Sun; paths, track, lines kept) | 0.6 | 0.6 | 0.7 | 0.9 | 0.7 | 5 | 3× |
| Sky frame, new day (also daily paths, Mars track) | 7.8 | 8.1 | 8.2 | 10.4 | 8.4 | 50 | 3× |
| Star catalogue at the epoch (`SkyScene.BuildCatalog`, 41,205 stars) | 11.1 | 8.9 | 9.8 | 8.7 | 9.2 | 60 | 3× |
| Where visible (Sirius, one year) | 0.4 | 0.5 | 0.5 | 0.6 | 0.5 | 5 | 3× |
| Curvigram card refresh (30 sightlines, 300-run test, epoch lines with 6 stars) | 110 | 96 | 89 | 89 | 88 | 500 | 3× |
| Rise azimuth through the year (Sun, Stonehenge, 365 days) | 176 | 176 | 175 | 198 | 178 | 1000 | 3× |
| Sun on a landmark (due east, 1 year) | 26.6 | 12.6 | 11.7 | 14.5 | 22.6 | 150 | 5× |
| Moon on a landmark (due east, 1 year) | 466 | 94 | 44 | 70 | 388 | 2500 | 30× |
| Venus cycle (Copán, 2 synodic cycles, ΔT shifts) | 310 | 298 | 291 | 371 | 280 | 1800 | 3× |
| Passage light (meridian slot, December solstice ± 5 days, ΔT runs) | 163 | 175 | 186 | 184 | 95 | 1000 | 3× |

Across four runs (two with the CPU at 77–100 % from another program) the medians moved by up to 30 % and the busy runs
were the slower ones; the ceilings leave room for that. Sizes chosen to keep the added test time near 18 s: the card's
own defaults cost more, linearly (Curvigram 1000 runs: about 3.3×; Venus 5 cycles: 2.5×; Passage ± 20 days: 3.7×).

### Old dates against today

Nothing in the sky view or the cards costs more in deep time except the landmark search:

- **Moon on a landmark** is 10 to 13 times slower at 9000 BCE and 9000 CE than today. This is the work asked for, not a
  slow path: ΔT σ is 23 h at 9000 BCE and 16 h at 9000 CE (cautious σ), the Moon moves 0.55° an hour against the stars,
  so the declination band searched widens by degrees and 353 and 304 risings a year are timed (23 today), each again at
  ΔT − σ and + σ. A whole 19-year run in Release: 0.5 s today, 0.7 s at 3000 BCE, 3.6 s at 9000 BCE (6,705 risings);
  Debug 0.9, 1.9 and 11.1 s. DECISIONS W41 says "19 years of the Moon take about half a second": true near the present.
- **Sun on a landmark** is about 2.2× slower at 9000 BCE (wider band for the ΔT motion, more days searched).
- 3000 CE is 10–25 % slower than 2026 in several paths (frame, Venus, rise azimuths); not a deep-time effect and well
  inside the factors.

## Vondrák precession: frame cost against the build before it

The deferred check: "one `SkyScene` frame at 3000 BCE costs no more than 10% over the build before this change"
(cbb007a before, 5963e45 after). Both builds, the current one (86f4a14) and the current one with this round's fix were
extracted with `git archive` and given the same benchmark (medians of 201 frames, 41 rebuilds, Debug). Quiet PC
(9–12 %), two rounds each, 3000 BCE:

| ms at 3000 BCE | cbb007a (before) | 5963e45 (Vondrák) | W42 fix |
|---|---|---|---|
| SkyScene per update (2 horizon matrices + bodies) | 0.57, 0.62 | 0.53, 0.72 | 0.61, 0.61 |
| `BuildFrame`, steady | 0.53, 0.62 | 0.54, 0.73 | 0.60, 0.63 |
| `BuildFrame` with paths and track rebuilt | 6.1, 6.6 | 6.9, 8.8 | 8.3, 7.0 |
| `DailyPaths` | 3.3, 3.9 | 5.1, 5.1 | 4.7, 4.8 |
| `Track("mars")` | 1.8, 1.5 | 2.8, 2.8 | 2.6, 2.6 |

At 2026 the same pattern (Vondrák per update 0.72 against 0.55–0.61 before; rebuilt frame 8.5–8.8 against 6.4–6.6).
So the precession change raised the cost equally at every date: it is the cost of the new precession and the richer
long-term corrections, not a deep-time slowdown. Per update it was about +15–20 %, over the 10 % allowed.

**Fix (W42).** `LongTermFit.Build` (the basis of the Sun, Moon and planet corrections) took the sine and cosine of every
argument once per power of the segment time (4 times); it now takes them once. The values are the same to the last bit
(`LongTermFitSpeedUpTests` compares Sun, Moon and seven planets at six instants with the build before, tolerance 0 on
this PC, 1e-12 relative in the test). With it the per-update cost is back at the old build's (0.61 against 0.57–0.62 ms),
and the rebuilt frame is about +20 % (paths +25 %, track +50 %: the planet corrections still evaluate up to 125 terms).
A rebuild happens after 20 sky minutes or on a time jump, at 7–8 ms on the PC: left as it is.

## Other timing items

- **Historical eclipses, 500-year cap.** Babylon, solar and lunar, 700 BCE onward, this PC: Release 1.1 s for 100 years
  (455–508 eclipses) and 5.4 s for 500 (2,410); Debug 3.6–4.0 s and 18.9 s. The note of 2026-12-11 had the PC at 2 s and
  9 s and the phone at 3.2 s and 12.7 s, so the phone runs this kind of work at about 1.4–1.6× the PC's Release time.
  500 years on the phone stays near 13 s with progress shown; nothing here changes the default suggestion (keep 500).
  Still the owner's decision.
- **Phone frame timings** (sky redraw at 9600 BCE against 5000 BCE, ΔT bands, grid) remain deferred: they need the
  phone. From the factor above, a steady frame's Core part (0.7 ms Release here) would be about 1–1.2 ms on the phone,
  the same at 9600 BCE as at 5000 BCE (no path in the table grows in deep time).

## How to re-measure

`dotnet test AstroTool.Core.Tests --filter Category=Slow --logger "console;verbosity=detailed"` prints one line per path
with the five medians. `FrameBenchmark` (`ASTROTOOL_BENCH=1`) still gives a per-part breakdown of a frame, with means of
few calls (noisy). If a ceiling is raised, give the new measurement and the reason in DECISIONS.md.
