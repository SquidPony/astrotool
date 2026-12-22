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
5. `CalcPluto` (2026-12-10): from April 9999 BCE to December 9999 CE Pluto is read from a Chebyshev series fitted to DE441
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
(from a git worktree it writes that worktree's file; `ASTROTOOL_REPO=<checkout>` names the checkout when the
method is called from a program outside it); `--filter ReportCheckSet` prints the table below.

Fit (2026-12-10; first made 2026-12-09 for 9501 BCE – 3000 CE): DE441 at 8,600 random instants from April 9999 BCE
to December 9999 CE (T = −119.977 … +79.998 centuries from J2000), in nine segments blended over ±250 years: edges at
T = −119.977, −105, −90, −65, −40, −15, +10, +35, +60, +79.998 (1,500 years each before 8001 BCE, where the stock
engine's errors grow fastest, 2,500 after, 2,000 at the far end). The span is what JPL Horizons serves: it answers
"No ephemeris for target ... prior to B.C. 9999-MAR-21" and "after A.D. 9999-DEC-30" for every body, although DE441
itself runs from 13,200 BCE to 17,191 CE. Going further needs the DE441 kernel itself (`de441_part-1.bsp` and
`de441_part-2.bsp`, about 1.5 GB each, from JPL's ftp area) and a reader for it; not done.
Per segment: a polynomial of degree 4 in time plus time^0…3
times sine and cosine of a list of arguments (Moon: 16 in longitude, 12 in latitude; Sun: 3 harmonics of the year
and the lunar month; Mercury, Venus: 5 harmonics; Mars: 4 harmonics and 4 Jupiter terms; Jupiter, Saturn: 15
including the great inequality and its combinations; Uranus, Neptune: 9). Targets: Sun = geocentric direction and
Earth–Sun distance; Moon = geometric geocentric vector (the engine uses its geometric Moon as the apparent Moon; the
astrometric direction is 20″ from both); planets = heliocentric vectors. Sampling: about 38 instants per century,
77 before 8001 BCE. Coefficients are written with 12 significant digits (313 KB of source for nine segments; the
five segments of 2026-12-09 took 220 KB with 17).

Accuracy on 1,310 other random instants (geocentric Sun and Moon, heliocentric planets; longitude RMS / worst, then
latitude RMS / worst, arcminutes):

| Body | 9999–9501 BCE | 9501–8501 BCE | 8501–7001 BCE | 7001–5001 BCE | 5001–3001 BCE | 3001–1001 BCE |
|---|---|---|---|---|---|---|
| Sun | 0.06/0.13, 0.01/0.02 | 0.06/0.13, 0.01/0.02 | 0.05/0.11, 0.01/0.02 | 0.05/0.14, 0.01/0.02 | 0.04/0.12, 0.01/0.02 | 0.03/0.10, 0.01/0.02 |
| Moon | 0.94/2.37, 0.61/1.23 | 0.75/2.55, 0.50/1.54 | 0.52/1.35, 0.37/1.15 | 0.35/1.19, 0.24/0.90 | 0.20/0.63, 0.10/0.27 | 0.07/0.19, 0.04/0.14 |
| Mercury | 0.27/0.65, 0.23/0.42 | 0.28/0.73, 0.23/0.46 | 0.26/0.59, 0.23/0.45 | 0.24/0.74, 0.18/0.31 | 0.20/0.59, 0.13/0.28 | 0.17/0.40, 0.12/0.23 |
| Venus | 0.06/0.17, 0.01/0.02 | 0.07/0.15, 0.01/0.02 | 0.05/0.13, 0.01/0.02 | 0.05/0.17, 0.01/0.02 | 0.05/0.16, 0.01/0.02 | 0.05/0.14, 0.01/0.02 |
| Mars | 0.26/0.77, 0.01/0.04 | 0.27/0.63, 0.02/0.04 | 0.21/0.60, 0.01/0.04 | 0.23/0.62, 0.02/0.04 | 0.18/0.57, 0.02/0.05 | 0.11/0.37, 0.02/0.04 |
| Jupiter | 1.78/4.76, 0.04/0.10 | 1.41/2.87, 0.04/0.13 | 1.25/3.03, 0.05/0.13 | 0.84/2.14, 0.05/0.15 | 0.59/1.41, 0.05/0.15 | 0.32/0.79, 0.05/0.14 |
| Saturn | 1.07/3.13, 0.06/0.11 | 1.08/2.60, 0.06/0.16 | 1.05/2.37, 0.07/0.18 | 0.76/2.05, 0.08/0.22 | 0.57/1.41, 0.11/0.25 | 0.41/1.25, 0.12/0.28 |
| Uranus | 0.24/0.68, 0.05/0.13 | 0.32/0.86, 0.05/0.11 | 0.25/0.68, 0.04/0.12 | 0.27/0.73, 0.05/0.11 | 0.19/0.52, 0.04/0.12 | 0.15/0.41, 0.04/0.09 |
| Neptune | 0.03/0.07, 0.01/0.03 | 0.03/0.06, 0.01/0.03 | 0.04/0.13, 0.01/0.03 | 0.13/0.28, 0.02/0.06 | 0.10/0.34, 0.02/0.06 | 0.11/0.32, 0.02/0.04 |

| Body | 1001 BCE–1000 CE | 1000–3000 CE | 3000–5500 CE | 5500–8000 CE | 8000–9999 CE |
|---|---|---|---|---|---|
| Sun | 0.02/0.05, 0.01/0.02 | 0.01/0.03, 0.01/0.02 | 0.02/0.04, 0.01/0.02 | 0.04/0.11, 0.01/0.02 | 0.04/0.12, 0.01/0.02 |
| Moon | 0.02/0.08, 0.01/0.03 | 0.01/0.06, 0.00/0.01 | 0.03/0.10, 0.01/0.03 | 0.08/0.19, 0.02/0.08 | 0.17/0.40, 0.05/0.14 |
| Mercury | 0.15/0.48, 0.07/0.15 | 0.13/0.41, 0.06/0.13 | 0.16/0.69, 0.07/0.19 | 0.21/0.49, 0.12/0.28 | 0.29/0.61, 0.18/0.42 |
| Venus | 0.04/0.12, 0.01/0.02 | 0.04/0.10, 0.01/0.02 | 0.04/0.12, 0.01/0.02 | 0.05/0.13, 0.01/0.02 | 0.06/0.17, 0.01/0.02 |
| Mars | 0.07/0.24, 0.02/0.06 | 0.02/0.07, 0.02/0.04 | 0.08/0.35, 0.02/0.04 | 0.15/0.63, 0.02/0.05 | 0.21/0.77, 0.01/0.02 |
| Jupiter | 0.19/0.71, 0.05/0.13 | 0.08/0.29, 0.05/0.13 | 0.17/0.51, 0.05/0.15 | 0.40/1.09, 0.05/0.12 | 0.66/1.47, 0.05/0.15 |
| Saturn | 0.22/0.54, 0.11/0.32 | 0.08/0.22, 0.14/0.31 | 0.19/0.55, 0.13/0.29 | 0.34/0.82, 0.14/0.34 | 0.47/1.28, 0.14/0.31 |
| Uranus | 0.11/0.33, 0.03/0.07 | 0.05/0.14, 0.03/0.09 | 0.08/0.29, 0.03/0.07 | 0.11/0.29, 0.03/0.07 | 0.13/0.30, 0.02/0.05 |
| Neptune | 0.12/0.31, 0.02/0.04 | 0.11/0.27, 0.02/0.05 | 0.08/0.22, 0.02/0.06 | 0.12/0.34, 0.02/0.05 | 0.04/0.12, 0.01/0.04 |

The eras from 9501 BCE to 3000 CE changed by at most a few hundredths from the 2026-12-09 fit (same instants there),
except 9501–8501 BCE, which gained from the shorter segments. The worst cases of all are in the first five
centuries, at the edge of the data: Jupiter 4.8′, Saturn 3.1′, Moon 2.4′ (60 instants).

The stock engine on the same instants (longitude RMS / worst, arcminutes):

| Era | Sun | Moon | Venus | Mars | Jupiter | Saturn |
|---|---|---|---|---|---|---|
| 9999–9501 BCE | 11/21 | 859/1181 | 14/24 | 64/120 | 209/332 | 508/965 |
| 7001–5001 BCE | 4.6/9.7 | 322/535 | 6.9/13 | 23/54 | 83/176 | 202/527 |
| 5001–3001 BCE | 2.0/4.9 | 161/280 | 3.7/7.5 | 8.9/22 | 34/79 | 86/173 |
| 1001 BCE–1000 CE | 0.2/0.5 | 16/34 | 0.5/1.3 | 0.5/1.8 | 2.1/6.0 | 5.4/18 |
| 3000–5500 CE | 0.3/0.8 | 15/28 | 0.6/1.7 | 0.8/3.8 | 2.8/10 | 6.6/25 |
| 8000–9999 CE | 2.8/6.5 | 106/140 | 4.7/8.0 | 15/40 | 47/106 | 116/274 |

Earth–Sun distance: 4–6 ppm RMS after correction in every era (245 ppm before at 5001–3001 BCE, which moved Venus
by up to 2′). Seen from Earth a planet's error is its heliocentric error times (distance from the Sun / distance
from Earth), so up to 2–3 times larger for Venus and Mars when they are near.

Joins: neighbouring segments are blended with a smoothstep over ±250 years, so the correction and its rate are
continuous. Measured: the second difference of every body's geocentric direction over one minute is the same at each
edge and blend limit as 15 minutes away from it (Moon 0.006″, others below 0.0002″).

History: the first fit (2026-12-03) was one polynomial over 3000 BCE – 3000 CE with fewer arguments (worst cases
there: Moon 1.1′, Mercury 4.7′, Jupiter 4.6′, Saturn 13.5′), and it broke down outside that span: only the polynomial
was held at the edge while slow resonant terms kept turning, which put Jupiter and Saturn tens of degrees off by
3050 BCE and up to 126° and 173° off near 5000 BCE (Moon 2.8°, Venus 1°). The second (2026-12-09) covered 9501 BCE –
3000 CE in five segments; held at its edge, it was off by Moon 62′/138′, Jupiter 3.6°/8.4°, Saturn 8°/17° (RMS /
worst) over 9990–9510 BCE, and was not measured after 3000 CE.

Outside April 9999 BCE – December 9999 CE the polynomial and the size of each periodic term are held at the edge
values; the terms of the Sun, Moon and inner planets keep turning, those of Jupiter–Neptune are held still (see
`LongTermFit.MinT`). Nothing can be measured there through Horizons. The app's date fields stop at 9999 BCE and
9999 CE, so only January–March 9999 BCE and the last two weeks of 9999 CE fall outside.

Not corrected: the Galilean moons. The corrections are functions of TT, fitted to DE441 at TT instants, so they do not
depend on the ΔT model (ΔT only maps UT to TT before they are applied).

## Pluto

`PlutoFit.Coefficients.cs` is generated: `python -I scripts/data/build_pluto_fit.py <dir> --write` (needs numpy;
31 Horizons requests; without `--write` it only prints what each degree would leave).

Fit (2026-12-10): DE441's Pluto system barycentre, geometric ICRF position from the solar-system barycentre, at 32
Chebyshev nodes in each of 200 pieces of 36,520.43 days from T = −119.977 to +79.998 (April 9999 BCE – December
9999 CE, the span of the other corrections and all that Horizons serves); a series of 16 terms per piece and
coordinate, stored as integers in units of 1e-7 AU (70 KB of source). The first series, earlier the same day, had
136 pieces of a century for 9551 BCE – 4050 CE (48 KB). Barycentric because that
path is smooth; the heliocentric one carries the Sun's 12-year wobble. Velocity is the derivative of the series.
The heliocentric position subtracts the Sun's barycentric place from the engine's corrected Jupiter–Neptune.

Accuracy on 3,000 other random instants (`HelioVector(Pluto)` against DE441 heliocentric vectors; arcminutes,
RMS / worst), with the stock engine's integrator (as it was until 2026-12-10, giant planets corrected) for comparison:

| Era | Before: longitude | Before: latitude | Now: longitude | Now: latitude | Now: distance (ppm) |
|---|---|---|---|---|---|
| 9999–9501 BCE | not measured | | 0.001 / 0.003 | 0.000 / 0.001 | 0.2 / 0.6 |
| 9501–7001 BCE | 29 / 53 | 6.0 / 14 | 0.001 / 0.002 | 0.000 / 0.001 | 0.2 / 1.0 |
| 7001–5001 BCE | 32 / 78 | 6.0 / 17 | 0.001 / 0.004 | 0.000 / 0.001 | 0.2 / 1.0 |
| 5001–3001 BCE | 46 / 89 | 9.7 / 20 | 0.001 / 0.003 | 0.000 / 0.001 | 0.2 / 0.8 |
| 3001–1001 BCE | 39 / 86 | 8.0 / 20 | 0.001 / 0.003 | 0.000 / 0.001 | 0.2 / 0.9 |
| 1001–1 BCE | 16 / 43 | 3.3 / 10 | 0.001 / 0.002 | 0.000 / 0.001 | 0.2 / 0.9 |
| 1–1000 CE | 2.5 / 4.9 | 0.6 / 1.3 | 0.001 / 0.004 | 0.000 / 0.001 | 0.2 / 0.9 |
| 1000–3000 CE | 1.1 / 3.0 | 0.2 / 0.7 | 0.001 / 0.003 | 0.000 / 0.001 | 0.2 / 0.8 |
| 3000–4050 CE | not measured | | 0.001 / 0.002 | 0.000 / 0.000 | 0.2 / 0.7 |
| 4050–5500 CE | not measured | | 0.001 / 0.004 | 0.000 / 0.001 | 0.2 / 0.7 |
| 5500–8000 CE | not measured | | 0.001 / 0.003 | 0.000 / 0.001 | 0.2 / 1.3 |
| 8000–9999 CE | not measured | | 0.001 / 0.003 | 0.000 / 0.001 | 0.2 / 1.0 |

The "before" columns are from the first series' check set (2,000 instants). The series alone is within 0.27″ of
DE441 as seen from the barycentre.

Beyond the series the integrator carries on from its end states; nothing can be measured there through Horizons.
With the first series (9551 BCE – 4050 CE) the integrator was 0.6′ RMS, 1.8′ worst over 9990–9551 BCE and 1.1′ RMS,
2.2′ worst over 4050–5000 CE; both stretches are now inside the series.

Cost per call (microseconds, this PC, Release, 20,000 random instants before year 0): `HelioVector(Pluto)` 14–15
before, 10–11 now (Neptune: 1.6); `GeoVector(Pluto, Aberration.Corrected)` 42–48 before, 32–36 now;
`BaryState(Pluto)` 14.5 before, 0.3 now. First call at 9400 BCE: 470 ms before (the crawl from year 0), 3 ms now.

These figures are agreement with DE441. DE441 rests on about a century of observations of Pluto, under half of one
orbit, so Pluto's true place thousands of years back is less certain than that agreement.
