# Astronomy Engine (vendored)

Source: https://github.com/cosinekitty/astronomy, tag `v2.1.19`, file `source/csharp/astronomy.cs`
(the same code as NuGet `CosineKitty.AstronomyEngine` 2.1.19). MIT licence, see `LICENSE`. Copyright Don Cross.

Why vendored (2026-12-03): AstroTool needs accurate skies thousands of years back. Measured against JPL DE441, the
stock engine drifts far from the present (2000 BCE: Moon 54', Sun 4.5', Jupiter 21'; 3000 BCE: Moon 98'), its
precession is a polynomial good for a few centuries, and its ΔT model cannot be changed from outside. Patching the
single source file lets every calculation (positions, rise/set, phases, eclipses) use corrected orbits and frames.

Changes (all marked `AstroTool patch` in `astronomy.cs`):
1. `#nullable disable` / `#pragma warning disable` at the top (the project enables nullable).
2. `Astronomy` made `partial`, so `AstronomyCorrections.cs` can extend it.
3. `MoonContext.CalcMoon` applies `Astronomy.CorrectMoon` to the Moon's longitude and latitude of date.
4. `CalcVsop` / `CalcVsopPosVel` apply `CorrectEarth` / `CorrectPlanet` to VSOP87 heliocentric coordinates
   (longitude, latitude and radius; Earth's radius too since 2026-12-09).
5. `CalcPluto` (2026-12-10): from 9551 BCE to 4050 CE Pluto is read from a Chebyshev series fitted to DE441
   (`PlutoFit.cs`, see "Pluto" below) instead of the engine's state table (years 0–4000) and integrator. Outside that
   span `CalcPlutoCrawl` integrates in the stock 146-day steps, starting from the series' end state and remembering
   its steps (stock `CalcPlutoOneWay` repeats the whole crawl from the table on every call: about a second per Pluto
   position in 2500 BCE, which froze the solar-system view). `HelioVector(Pluto)` skips the giant planets'
   velocities. With `RawEngineOnThisThread` the stock table and a remembered crawl from its ends are used; those
   remembered steps are computed with whichever planet corrections are active on first use, so raw comparisons of
   Pluto outside the table are not meaningful.
6. The `DeltaT` delegate is `readonly` and points at `AstroTool.Core.Sky.DeltaT.Seconds` (model choice: Stephenson,
   Morrison & Hohenkerk 2016/2020 by default, or Espenak & Meeus; see `Sky/DeltaT.cs`). For "what if ΔT were
   different" runs, `DeltaT.ShiftOnThisThread(seconds)` adds a constant on one thread (2026-12-10; it lives in
   `DeltaT.cs`, nothing changed in `astronomy.cs`).
7. Precession (2026-12-09): `precession_rot`, `mean_obliq` and the precession part of `SiderealTime` use the long-term
   model of Vondrák, Capitaine & Wallace (2011, corrigendum 2012) in `Sky/Precession.cs`, instead of the IAU 2006
   polynomials. Everything derived follows: equator and ecliptic of date, horizontal coordinates, hour angles, the
   Moon's path from its ecliptic of date to J2000, seasons. The stock code is kept as `precession_rot_iau2006` /
   `mean_obliq_iau2006` and comes back on one thread with `Astronomy.Iau2006PrecessionOnThisThread` (to measure).

## Precession and sidereal time

Vondrák minus IAU 2006 (pole of the equator / obliquity / Greenwich mean sidereal time − Earth rotation angle):

| Year | Pole | Obliquity | Sidereal time |
|---|---|---|---|
| 1900–2100 | ≤ 0.0006″ | ≤ 0.0006″ | ≤ 0.0003″ |
| 1800, 2200 | 0.002″ | 0.002″ | 0.001″ |
| 1000 CE | 0.03″ | 0.01″ | 0.05″ |
| 1 BCE | 0.3″ | 0.2″ | 0.3″ |
| 1000 BCE | 2.0″ | 1.3″ | 1.2″ |
| 3000 BCE | 30″ (0.5′) | 12″ | 10″ |
| 5000 BCE | 217″ (3.6′) | 51″ | 44″ |

So nothing changes near the present, and a star's place of date moves by up to 0.5′ at 3000 BCE and 3.6′ at 5000 BCE
(mostly in declination, so in rising and setting azimuth). Sidereal time: `Precession.SiderealAdvanceArcsec` is the
integral of the equinox's motion along the moving equator relative to the non-rotating origin, taken from the same
matrix (tabulated per century, cubic interpolation, checked against a direct integration to 0.000005″), minus
0.0038087″ per century (the nutation term of the CIO locator, which the IAU expression contains). With it the
non-rotating origin implied by matrix + sidereal time turns about the pole by less than 0.00002″ per century at any
epoch, so hour angles are consistent with the frame. Not checked against an outside source: Vondrák et al. state a
few arcseconds over the historical period; JPL Horizons' own frame of date (IAU 1976/80 based) differs from Vondrák
by 0.2′ (declination part 0.1′) at 3000 BCE and 0.8′ (0.4′) at 5000 BCE, against 0.5′ and 3.6′ for IAU 2006.

## Long-term corrections

`AstronomyCorrections.cs` (ours): correction formulas and `RawEngineOnThisThread` (to measure the stock engine).
`LongTermFit.Coefficients.cs` is generated: `python -I scripts/data/fetch_de441_samples.py <dir>`, then
`ASTROTOOL_DE441_DIR=<dir> ASTROTOOL_WRITE_COEFFS=1 dotnet test AstroTool.Core.Tests --filter WriteCoefficients`
(from a git worktree it writes that worktree's file); `--filter ReportCheckSet` prints the table below.

Fit (2026-12-09): DE441 at 4,800 random instants from 9501 BCE to 3000 CE (Horizons serves DE441 from 9999 BCE), in
five segments of 2,500 years blended over ±250 years. Per segment: a polynomial of degree 4 in time plus time^0…3
times sine and cosine of a list of arguments (Moon: 16 in longitude, 12 in latitude; Sun: 3 harmonics of the year
and the lunar month; Mercury, Venus: 5 harmonics; Mars: 4 harmonics and 4 Jupiter terms; Jupiter, Saturn: 15
including the great inequality and its combinations; Uranus, Neptune: 9). Targets: Sun = geocentric direction and
Earth–Sun distance; Moon = geometric geocentric vector (the engine uses its geometric Moon as the apparent Moon; the
astrometric direction is 20″ from both); planets = heliocentric vectors.

Accuracy on 800 other random instants (geocentric Sun and Moon, heliocentric planets; longitude RMS / worst, then
latitude RMS / worst, arcminutes):

| Body | 9501–7001 BCE | 7001–5001 BCE | 5001–3001 BCE | 3001–1001 BCE | 1001 BCE–1000 CE | 1000–3000 CE |
|---|---|---|---|---|---|---|
| Sun | 0.06/0.15, 0.01/0.02 | 0.05/0.14, 0.01/0.02 | 0.04/0.12, 0.01/0.02 | 0.03/0.10, 0.01/0.02 | 0.02/0.05, 0.01/0.02 | 0.01/0.03, 0.01/0.02 |
| Moon | 0.66/2.68, 0.44/1.68 | 0.35/1.19, 0.24/0.90 | 0.20/0.63, 0.10/0.27 | 0.07/0.19, 0.04/0.14 | 0.02/0.08, 0.01/0.03 | 0.01/0.05, 0.00/0.01 |
| Mercury | 0.27/0.67, 0.24/0.53 | 0.24/0.74, 0.18/0.31 | 0.20/0.59, 0.13/0.28 | 0.17/0.40, 0.12/0.23 | 0.15/0.47, 0.07/0.15 | 0.13/0.44, 0.06/0.13 |
| Venus | 0.06/0.15, 0.01/0.02 | 0.05/0.17, 0.01/0.02 | 0.05/0.16, 0.01/0.02 | 0.05/0.14, 0.01/0.02 | 0.04/0.12, 0.01/0.02 | 0.04/0.11, 0.01/0.02 |
| Mars | 0.30/0.94, 0.02/0.04 | 0.23/0.62, 0.02/0.04 | 0.18/0.57, 0.02/0.05 | 0.11/0.37, 0.02/0.04 | 0.07/0.24, 0.02/0.06 | 0.02/0.08, 0.02/0.06 |
| Jupiter | 1.28/2.96, 0.05/0.12 | 0.83/2.13, 0.05/0.15 | 0.59/1.41, 0.05/0.15 | 0.32/0.79, 0.05/0.14 | 0.19/0.71, 0.05/0.13 | 0.08/0.26, 0.05/0.14 |
| Saturn | 1.12/2.87, 0.07/0.18 | 0.76/2.05, 0.08/0.22 | 0.57/1.41, 0.11/0.25 | 0.41/1.25, 0.12/0.28 | 0.22/0.54, 0.11/0.32 | 0.08/0.24, 0.14/0.35 |
| Uranus | 0.31/0.76, 0.04/0.13 | 0.27/0.73, 0.05/0.11 | 0.19/0.52, 0.04/0.12 | 0.15/0.41, 0.04/0.09 | 0.11/0.33, 0.03/0.07 | 0.05/0.14, 0.02/0.09 |
| Neptune | 0.10/0.26, 0.02/0.05 | 0.13/0.28, 0.02/0.06 | 0.10/0.34, 0.02/0.06 | 0.11/0.32, 0.02/0.04 | 0.12/0.31, 0.02/0.04 | 0.09/0.22, 0.01/0.03 |

The stock engine on the same instants, 5001–3001 BCE: Sun 2.0/4.9, 9.4/16.6; Moon 161/280, 7.5/23; Jupiter 34/79;
Saturn 86/173. Earth–Sun distance: 5 ppm RMS after correction (245 ppm before, which moved Venus by up to 2′).
Seen from Earth a planet's error is its heliocentric error times (distance from the Sun / distance from Earth), so
up to 2–3 times larger for Venus and Mars when they are near.

History: the first fit (2026-12-03) was one polynomial over 3000 BCE – 3000 CE with fewer arguments (worst cases
there: Moon 1.1′, Mercury 4.7′, Jupiter 4.6′, Saturn 13.5′), and it broke down outside that span: only the polynomial
was held at the edge while slow resonant terms kept turning, which put Jupiter and Saturn tens of degrees off by
3050 BCE and up to 126° and 173° off near 5000 BCE (Moon 2.8°, Venus 1°).

Outside 9501 BCE – 3000 CE the polynomial and the size of each periodic term are held at the edge values; the terms of
the Sun, Moon and inner planets keep turning, those of Jupiter–Neptune are held still (see `LongTermFit.MinT`).
Measured against DE441 for 9990–9510 BCE (RMS / worst): Sun 1.9′/4.2′, Moon 62′/138′, Venus 1.9′/4.4′,
Mars 5′/15′, Jupiter 3.6°/8.4°, Saturn 8°/17° (the giant planets are no better than the stock engine there).
After 3000 CE not measured.

Not corrected: the Galilean moons. The corrections are functions of TT, fitted to DE441 at TT instants, so they do not
depend on the ΔT model (ΔT only maps UT to TT before they are applied).

## Pluto

`PlutoFit.Coefficients.cs` is generated: `python -I scripts/data/build_pluto_fit.py <dir> --write` (needs numpy;
21 Horizons requests; without `--write` it only prints what each degree would leave).

Fit (2026-12-10): DE441's Pluto system barycentre, geometric ICRF position from the solar-system barycentre, at 32
Chebyshev nodes in each of the 136 centuries from T = −115.5 to +20.5 (9551 BCE – 4050 CE); a series of 16 terms
per century and coordinate, stored as integers in units of 1e-7 AU (48 KB of source). Barycentric because that
path is smooth; the heliocentric one carries the Sun's 12-year wobble. Velocity is the derivative of the series.
The heliocentric position subtracts the Sun's barycentric place from the engine's corrected Jupiter–Neptune.

Accuracy on 2,000 other random instants (`HelioVector(Pluto)` against DE441 heliocentric vectors; arcminutes,
RMS / worst), with the stock engine's integrator (as it was until 2026-12-10, giant planets corrected) for comparison:

| Era | Before: longitude | Before: latitude | Now: longitude | Now: latitude | Now: distance (ppm) |
|---|---|---|---|---|---|
| 9501–7001 BCE | 29 / 53 | 6.0 / 14 | 0.001 / 0.003 | 0.000 / 0.001 | 0.2 / 0.6 |
| 7001–5001 BCE | 32 / 78 | 6.0 / 17 | 0.001 / 0.003 | 0.000 / 0.001 | 0.2 / 0.8 |
| 5001–3001 BCE | 46 / 89 | 9.7 / 20 | 0.001 / 0.004 | 0.000 / 0.001 | 0.2 / 0.8 |
| 3001–1001 BCE | 39 / 86 | 8.0 / 20 | 0.001 / 0.003 | 0.000 / 0.001 | 0.2 / 1.1 |
| 1001–1 BCE | 16 / 43 | 3.3 / 10 | 0.001 / 0.002 | 0.000 / 0.001 | 0.2 / 0.9 |
| 1–1000 CE | 2.5 / 4.9 | 0.6 / 1.3 | 0.001 / 0.003 | 0.000 / 0.001 | 0.2 / 1.2 |
| 1000–3000 CE | 1.1 / 3.0 | 0.2 / 0.7 | 0.001 / 0.003 | 0.000 / 0.001 | 0.2 / 0.9 |
| 3050–4050 CE | not measured | | 0.001 / 0.003 | 0.000 / 0.001 | 0.2 / 0.7 |

The "before" columns come from a slightly different random set (seeded the same way, ending at 3050 CE). The series
alone is within 0.25″ of DE441 as seen from the barycentre; pieces meet to 1e-5 AU (0.07″). In 9551–9501 BCE, where
the giant planets are no longer corrected, the Sun's barycentric place adds up to 0.05′.

Beyond the series (integrator from its end states; 60 and 56 instants): 9990–9551 BCE 0.6′ RMS, 1.8′ worst;
4050–5000 CE 1.1′ RMS, 2.2′ worst, growing with distance from the series.

Cost per call (microseconds, this PC, Release, 20,000 random instants before year 0): `HelioVector(Pluto)` 14–15
before, 10–11 now (Neptune: 1.6); `GeoVector(Pluto, Aberration.Corrected)` 42–48 before, 32–36 now;
`BaryState(Pluto)` 14.5 before, 0.3 now. First call at 9400 BCE: 470 ms before (the crawl from year 0), 3 ms now.

These figures are agreement with DE441. DE441 rests on about a century of observations of Pluto, under half of one
orbit, so Pluto's true place thousands of years back is less certain than that agreement.
