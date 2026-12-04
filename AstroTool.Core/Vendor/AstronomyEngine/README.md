# Astronomy Engine (vendored)

Source: https://github.com/cosinekitty/astronomy, tag `v2.1.19`, file `source/csharp/astronomy.cs`
(the same code as NuGet `CosineKitty.AstronomyEngine` 2.1.19). MIT licence, see `LICENSE`. Copyright Don Cross.

Why vendored (2026-12-03): AstroTool needs accurate skies thousands of years back. Measured against JPL DE441, the
stock engine drifts far from the present (2000 BCE: Moon 54', Sun 4.5', Jupiter 21'; 3000 BCE: Moon 98'), and its
ΔT model cannot be changed from outside. Patching the single source file lets every calculation (positions, rise/set,
phases, eclipses) use corrected orbits.

Changes (all marked `AstroTool patch` in `astronomy.cs`):
1. `#nullable disable` / `#pragma warning disable` at the top (the project enables nullable).
2. `Astronomy` made `partial`, so `AstronomyCorrections.cs` can extend it.
3. `MoonContext.CalcMoon` applies `Astronomy.CorrectMoon` to the Moon's longitude and latitude of date.
4. `CalcVsop` / `CalcVsopPosVel` apply `CorrectEarth` / `CorrectPlanet` to VSOP87 heliocentric coordinates.
5. `CalcPluto` outside the engine's table (before year 0, after 4000) uses `CalcPlutoCrawl`: the same 146-day steps
   from the table end as the stock `CalcPlutoOneWay`, but remembered. Stock repeats the crawl on every call (about a
   second per Pluto position in 2500 BCE, which froze the solar-system view). Results are unchanged. The remembered
   steps are computed with whichever planet corrections are active on first use, so `RawEngineOnThisThread`
   comparisons of Pluto outside the table are not meaningful.
6. The `DeltaT` delegate is `readonly` and points at `AstroTool.Core.Sky.DeltaT.Seconds` (model choice: Stephenson,
   Morrison & Hohenkerk 2016/2020 by default, or Espenak & Meeus; see `Sky/DeltaT.cs`).

`AstronomyCorrections.cs` (ours): correction formulas and `RawEngineOnThisThread` (to measure
the stock engine). `LongTermFit.Coefficients.cs` is generated: see `scripts/data/fetch_de441_samples.py` and the
`DeepTimeDiagnostics.WriteCoefficients` test. Accuracy after correction on 400 held-out random epochs, 3000 BCE to
3000 CE (geocentric Sun and Moon, heliocentric planets; RMS / worst):

| Body | Longitude | Latitude |
|---|---|---|
| Sun | 0.03' / 0.10' | 0.01' / 0.04' |
| Moon | 0.31' / 1.06' | 0.11' / 0.57' |
| Mercury | 0.98' / 4.7' | 1.31' / 5.0' |
| Venus | 0.04' / 0.13' | 0.03' / 0.05' |
| Mars | 0.61' / 2.3' | 0.24' / 0.80' |
| Jupiter | 1.05' / 4.6' | 0.28' / 1.0' |
| Saturn | 3.1' / 13.5' | 1.2' / 4.3' |
| Uranus | 0.19' / 0.63' | 0.05' / 0.16' |
| Neptune | 0.13' / 0.33' | 0.04' / 0.12' |

Outside 3000 BCE – 3000 CE the corrections are held at their edge values; accuracy there is not established.
Not corrected: Pluto (its own integrator), the Galilean moons. The corrections are functions of TT, fitted to DE441
at TT instants, so they do not depend on the ΔT model (ΔT only maps UT to TT before they are applied).
