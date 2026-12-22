# Archaeoastronomy accuracy audit (2026-12-09)

Scope: `AstroTool.Core/Sky/Archaeo.cs`, `LunarExtremes.cs`, `Heliacal.cs`, `SchaeferVisibility.cs`, `Measurements.cs`,
the Sightline panel, the Tools page, and the deep-time pieces they rest on (obliquity, ΔT, calendars).
Method: read the code, then compare its numbers with independent calculations in a scratch console project outside
the repo (Laskar's obliquity series, the app's own DE441-corrected engine used as an ephemeris for actual risings,
and published values where I am sure of them). No tests were run and the app was not launched (owner's rule to
2026-12-11); the checks each fix needs are in `TESTS-DEFERRED.md`, "Archaeo audit fixes".

What I could not do: I had no copy of Ruggles' or Thom's tables to hand, so "matches the literature" below means the
quantity equals the textbook formula evaluated with an independently checked obliquity, or equals the engine's
ephemeris, not that I compared it with a printed table. Published figures quoted from memory are marked "(recalled)".

Severity: **A** wrong result, **B** misleading convention or label, **C** missing option, **D** nit.

## Findings

| # | Sev. | What | Size of the error | Status |
|---|------|------|-------------------|--------|
| 1 | A | Tools › Epoch "rises az" ignored refraction and lunar parallax | Sun 0.4° (30° N) to 1.4° (58° N); Moon 0.3° to 1.5° | Fixed |
| 2 | A | Two refraction formulas that disagree below the horizontal | 3′ at −0.5°, 11′ at −1° apparent altitude | Fixed |
| 3 | B | Arcus visionis taken with the star 1° up, not on the horizon | same AV is ~1° stricter: 1 day for Sirius | Fixed |
| 4 | B | Sightline listed lunar standstills at a parallax-shifted declination under the standstill's name | showed +27.67° for a +28.58° limit (58° N) | Fixed |
| 5 | B | "Standstill limit" is the mean ε ± i; the Moon goes 0.15° beyond | 0.14°–0.15° (2025 and 3002 BCE) | Labelled; band lines proposed |
| 6 | B | Disc convention (centre) not stated; no limb values | upper limb vs centre: 0.27° in altitude, 0.4°–0.7° in azimuth | Labelled; limb values added |
| 7 | B | Lunar extremes: mean parallax, and azimuths assume the Moon rises at the instant of the extreme | parallax: 0.1° az at 58° N; timing: up to 1° az | Parallax fixed; timing labelled |
| 8 | B | Cross-quarter and equinox definitions not stated | by time vs by longitude: up to 0.17°; mid-solstice "equinox" +0.3° to +0.7° | Labelled; by-time values added |
| 9 | B | Default arcus visionis is optimistic for stars of magnitude 1 and fainter | up to 7° of AV, up to 10 days | Proposed (owner's call) |
| 10 | C | No temperature or pressure for refraction | 0.15° at the horizon at 2,400 m | Added to the Sightline panel; engine-wide proposed |
| 11 | C | Stars matched to a sightline regardless of extinction | a magnitude 3 star "matched" at 0.5° altitude | Flag added; fuller model proposed |
| 12 | C | Sightline uncertainty leaves out refraction scatter | ±0.15° in altitude (1σ) | Stated in the panel; proposed as an input |
| 13 | C | No dip-of-horizon helper for a sea or plain horizon seen from a height | 1.76′·√(height in m) | Proposed |
| 14 | D | CSV: year numbering and declination convention undocumented | – | Documented; three columns appended |
| 15 | D | Vendored engine refraction is held constant below −1° true altitude | as finding 2, for drawn bodies only | Reported (not my files) |
| 16 | D | Sky view's centre "δ" readout has no convention note | – | Proposed (Home.razor is another agent's file) |
| 17 | D | ΔT uncertainty before 2000 BCE is the app's own extension | – | Stated here |

### 1. Tools › Epoch: "rises az" was the geometric azimuth (A, fixed)

The Epoch card computed `AzimuthAt(δ, φ, 0)`: true altitude 0°, no refraction, no parallax for the lunar rows, while
the sky view's labels for the same lines used refraction and parallax. An expert reading "rises az" expects the
direction in which the body is seen on the horizon.

| Flat horizon, 2026 | old (geometric) | as seen, centre | engine's actual Sun |
|---|---|---|---|
| June solstice, Stonehenge 51.18° N | 50.62° | 49.69° | 49.70° |
| June solstice, Callanish 58.20° N | 41.00° | 39.56° | 39.59° |
| June solstice, Giza 29.98° N | 62.67° | 62.29° | 62.30° |
| Major standstill N (Moon), Stonehenge | 40.26° | 40.97° | – |
| Major standstill N (Moon), Callanish | 24.80° | 26.20° | – |

For the Moon the two neglected effects have opposite signs (refraction +0.57°, parallax −0.95°), so the old value was
wrong in the other direction from the Sun's.

Fix: the card now uses `Archaeo.RiseAzimuth` (centre on a flat horizon at 0° apparent altitude, standard refraction,
mean lunar parallax) and adds the upper-limb azimuth in brackets, with the convention written above the list.

### 2. Refraction: two formulas, inconsistent below 0° (A, fixed)

Sightline reduction used Bennett 1982 (apparent to true, held constant below −1.5°); the lines and their horizon
labels used Sæmundsson 1986 (true to apparent) held constant below −1.0° **true**, which is an apparent altitude of
only about −0.35°. Above the horizon they agree within 0.1′. Below it:

| Apparent altitude | Bennett | old inverse (clamped) | mismatch |
|---|---|---|---|
| 0.0° | 34.5′ | 34.4′ | 0.0′ |
| −0.5° | 41.7′ | 38.8′ | 2.9′ |
| −1.0° | 49.8′ | 38.8′ | 11.0′ |
| −1.5° | 56.1′ | 38.8′ | 17.3′ |

Negative skyline altitudes are normal for hilltop sites over sea or plain. A declination line then met the skyline at
a point whose reduced declination was not the line's own: at −0.55° the round trip through the two formulas was off by
3.2′ in declination at Stonehenge's latitude (checked with the engine's Sun, whose refraction has the same clamp:
finding 15).

Fix: `RefractionForTrue` is now the numerical inverse of `RefractionFromApparent` (round trip exact to 0.01″ from
−1.5° to 90°). Neither Bennett nor Sæmundsson was fitted below 0°; from ray-tracing figures (recalled) the real
standard-atmosphere value at −1° is 45′–50′, so Bennett's extrapolation is good to a few arcminutes there and the
clamped form was not. Real refraction at the horizon varies by about 0.15° (1σ) from day to day, with rare values from
0.2° to 1.7° (Schaefer and Liller 1990, PASP 102, 796; recalled), which is larger than any formula difference: the
panel now says so.

### 3. Arcus visionis was not the classical one (B, fixed)

`Heliacal.Find` took the Sun's depression at the moment the star stood at **1° true altitude**. The classical arcus
visionis (Ptolemy; Schoch 1924; the Egyptological Sirius literature) is the Sun's depression when the star is **on the
horizon**. The page's other method, the physical model, already reported its "implied arcus visionis" by the classical
definition, so two numbers with the same name on one card meant different things, and a published AV typed into the box
gave a date about a day late.

Sirius, first morning, Julian dates, flat horizon:

| Place, year | AV 9° old / new | AV 10° old / new | AV 11° old / new | physical k = 0.25 (implied AV) | physical k = 0.35 |
|---|---|---|---|---|---|
| Memphis 29.85° N, 2770 BCE | 18 / 17 Jul | 19 / 18 Jul | 21 / 19 Jul | 17 Jul (9.6°) | 19 Jul (11.1°) |
| Memphis, 2000 BCE | 18 / 17 Jul | 19 / 18 Jul | 20 / 19 Jul | 17 Jul (9.7°) | 19 Jul (11.2°) |
| Thebes 25.7° N, 2000 BCE | 13 / 12 Jul | 14 / 13 Jul | 16 / 15 Jul | 13 Jul (10.2°) | 14 Jul (11.0°) |
| Elephantine 24.1° N, 2000 BCE | 11 / 10 Jul | 13 / 12 Jul | 14 / 13 Jul | 11 Jul (10.0°) | 13 Jul (11.6°) |
| Alexandria 31.2° N, 139 CE | 21 / 20 Jul | 22 / 21 Jul | 24 / 23 Jul | 21 Jul (10.1°) | 22 Jul (10.9°) |

With the classical definition the method reproduces the standard results: Memphis 17–19 July (Julian) through
pharaonic history for AV 9°–11°, about one day earlier per degree of latitude southward, and Censorinus' rising of
139 CE on 20 July at Alexandria with the traditional 9°. The physical model's implied AV (9.6° at k = 0.25, 11.1° at
k = 0.35) spans the published range for Sirius (traditional 9°; Gautschy 2011 about 10°; Schaefer 2000 about 11°).

Fix: default `visibilityAltitude` is 0°; the result line and the card's text state the definition; the old variant
remains available through the parameter.

### 4. Sightline: lunar targets shown at a shifted declination (B, fixed)

For lunar targets the panel moved the target (by the parallax at that horizon) instead of the measurement, and then
printed the moved number next to "Major lunar standstill (N)": +27.67° at Callanish where every reference gives
ε + i = +28.58°. The arithmetic was right; the presentation was not the literature's, where the measured line is given
a lunar declination (altitude corrected by +parallax × cos h, as in Thom and Ruggles) and compared with the geocentric
limits.

Fix: the result now carries, besides the plain declination of the horizon point (for stars), the geocentric
declination of the Sun's and the Moon's centre for upper limb, centre and lower limb on that point. Targets are listed
at their own geocentric declination; the offset is target minus the matching sightline value.

Check against the engine (Callanish, 7 March 2025 moonrise, Moon's centre at 0° apparent altitude, az 25.99°):
geocentric declination then +28.650°; panel: plain δ +27.719° (topocentric +27.72°), Moon centre +28.637°. The 0.013°
difference is that night's parallax (57.8′) against the mean (57.0′). Over a year the parallax runs 54′–61′: ±0.06°
in the lunar declination at low altitudes. Sun check (Stonehenge, solstice 2026, engine's upper-limb sunrise azimuth
49.28°, altitude 0°): panel's upper-limb value +23.423° against the Sun's +23.436°.

### 5. The standstill "limit" is the mean limit (B, labelled; lines proposed)

Lines and targets use ε ± i with i = 5.145°. The inclination oscillates by ±0.15° with a 173-day period (Thom's Δ,
9′), peaking when the Sun is at a node. Engine check (geocentric, true equator of date):

| Standstill | ε + i (or ε − i) | actual extreme | difference |
|---|---|---|---|
| Major, 2025 | ±28.581° | +28.717° (7 Mar 2025), −28.726° (22 Mar 2025) | 0.14° |
| Minor, 2015 | ±18.291° | +18.140° (3 Oct 2015), −18.133° (21 Sep 2015) | 0.15° |
| Major, 3002 BCE | ±29.164° | +29.314°, −29.327° | 0.15°–0.16° |
| Major, 1997 BCE | ±29.068° | +29.207°, −29.215° | 0.14°–0.15° |

The 2025 and 2015 figures equal the published ones (+28°43′, +18°08′; recalled). At 58° N, 0.15° of declination is
0.6° of azimuth at the major standstill (26.20° against 25.63°), so the distinction matters for sites like Callanish.

Done: the notes, the Tools page and the Sightline panel say "mean limit ε ± i, monthly extremes ±0.15°"; the lunar
scan gives the actual extremes. Proposed: draw ε ± i ± Δ as a faint band beside each lunar line (two more lines per
limit, as in Thom's notation), behind a Layers sub-option.

### 6. Which part of the disc (B, labelled and extended)

Everything uses the disc's centre on the skyline. That is a defensible default (Ruggles reduces to the centre), but
solstitial and lunar claims in the literature are often for first or last gleam (upper limb) or for the disc standing
on the horizon (Thom). It was not stated anywhere. Size: Stonehenge solstice sunrise 49.69° (centre), 49.25° (upper
limb), 50.12° (lower limb); Callanish 39.56°, 38.88°, 40.24°.

Done: `RiseAzimuth` takes a limb offset; the Epoch card gives centre and upper limb; the Sightline panel gives all
three for Sun and Moon; texts state the convention. Semi-diameters are means (Sun 16.0′, Moon 15.5′); the true values
vary by ±0.3′ and ±1.0′, i.e. under 0.02° in declination. Proposed: a setting for which limb the sky view's horizon
labels use.

### 7. Lunar extremes: parallax and timing (B, partly fixed)

The rise and set azimuths used the mean parallax and a constant 34′ of refraction. They now use the parallax at the
instant of the extreme (0.92°–0.98° in the 2025 examples; 0.1° of azimuth at 58° N) and the same refraction as the
rest. What cannot be fixed by a formula: the Moon rises up to half a day before or after the extreme, by which time
its declination is 0.05°–0.2° smaller. Engine check at Callanish, spring 2025: listed 26.15° against the actual
moonrise 26.14° when the rise fell 0.7 h from the extreme; 202.94° against 203.89° when the set fell 12.8 h from it.
The card's text now says this. Proposed: list the actual moonrise and moonset nearest each extreme (azimuth on the
site's skyline, with the Moon's phase and whether the sky is dark), which is what an observer would have seen.

### 8. Cross-quarter days and the equinox (B, labelled and extended)

The lines use the Sun at ecliptic longitude 45°, 135°, 225°, 315° (δ = ±16.33° today, ±16.73° in 3000 BCE) and δ = 0
for the equinox. Counting days gives other declinations, because the seasons differ in length:

| Epoch | by longitude | by time: May, Aug, Nov, Feb | halfway between the solstices |
|---|---|---|---|
| 2026 | ±16.33° | +16.47°, +16.42°, −16.19°, −16.25° | +0.74° |
| 1800 BCE | ±16.65° | +16.63°, +16.82°, −16.67°, −16.46° | +0.52° |
| 2000 BCE | ±16.66° | +16.63°, +16.84°, −16.70°, −16.48° | +0.48° |
| 3000 BCE | ±16.73° | +16.65°, +16.89°, −16.82°, −16.56° | +0.27° |

The mid-solstice value for 1800 BCE is Thom's "megalithic equinox" of about +0.5° (see Ruggles 1997, "Whose
equinox?", Archaeoastronomy 22, S45). Thom's calendar of equal sixteenths of the year is a third scheme; its
declinations depend on the chosen zero day (equal eighths counted from the June solstice in 2000 BCE give +16.76°,
−17.30°, −15.51°, +17.05°), so it is not shown.

Done: labels say "longitude 45°…"; the Tools Epoch card adds the by-time values for the epoch
(`Archaeo.TimeMidpoints`). Proposed: optional lines for the by-time set.

### 9. Default arcus visionis for fainter stars (B, proposed)

Default AV = 11.5° + 1.1° × m (9.5°–17°). Against the app's own physical model (Memphis, 2000 BCE, k = 0.25, Julian):

| Star | V | default AV | AV-method rising | physical rising (implied AV) |
|---|---|---|---|---|
| Sirius | −1.44 | 9.9° | 18 Jul | 17 Jul (9.7°) |
| Rigel | 0.18 | 11.7° | 26 Jun | 27 Jun (12.4°) |
| Aldebaran | 0.87 | 12.5° | 23 May | 26 May (14.5°) |
| Spica | 0.98 | 12.6° | 22 Sep | 25 Sep (16.4°) |
| Antares | 1.06 | 12.7° | 6 Nov | 9 Nov (16.2°) |
| Regulus | 1.36 | 13.0° | 31 Jul | 5 Aug (17.1°) |
| Fomalhaut | 1.17 | 12.8° | 23 Feb | 5 Mar (19.7°) |
| Canopus | −0.62 | 10.8° | 7 Sep | 13 Sep (17.0°) |
| Alcyone (Pleiades) | 2.85 | 14.6° | 4 May | 14 May (20.0°) |

Ptolemy's Phaseis uses 12° for first-magnitude and 15° for second-magnitude stars (recalled), which sits between the
two columns. The default is therefore at the early end for anything fainter than Sirius and Rigel, and the spread
within one magnitude (12.4° to 19.7°) shows why a magnitude-only rule is crude: southern stars that rise far from the
Sun's azimuth and stay low need more. I did not change the default: which value is "right" is a judgement the owner's
mother is better placed to make. Options: (a) keep, with the card's new text; (b) steeper rule, e.g. 10° + 2.5° × (m +
1.4) to pass through Sirius 10°, magnitude 1: 16°; (c) make the physical model the default for stars other than
Sirius. Also note the model treats the Pleiades as Alcyone alone; the cluster's combined light (about magnitude 1.6)
would give an earlier date.

### 10. Temperature and pressure (C, added to the panel; engine-wide proposed)

Refraction scales with air density. At 2,430 m (751 hPa) the horizon refraction is 25.6′, not 34.5′: 0.15° in altitude,
about 0.1° in declination at mid-latitudes, more in azimuth terms at high ones. The Sightline panel now has optional
pressure and temperature boxes (blank = the formula's 1010 hPa and 10 °C) and, above 150 m, a button that fills in
the standard-atmosphere pressure for the site's height; saved sightlines record the values. The declination lines, the
drawn Sun and Moon and rise/set times still use the standard atmosphere, so by default everything agrees. Proposed:
site pressure (from height) and an optional temperature in `SkyEngine` and the JS refraction, applied everywhere at
once.

### 11. Stars near the horizon (C, flag added)

A star is not seen down to the skyline: its extinction angle is roughly its magnitude in degrees in clear air (Thom
1967), and larger under ordinary skies (Schaefer 1986, Archaeoastronomy 10, S32). The panel matched any named star to
magnitude 3.5 whatever the altitude. Star matches now say "not visible this low" when the apparent altitude is below
the star's magnitude in degrees. Proposed: use `SchaeferVisibility.ExtinctionMag` with the page's k to give the
altitude at which each star reaches magnitude 6, and reduce the line for that altitude instead.

### 12–13. Uncertainty and dip (C, proposed)

- The "range" is the full box over ± azimuth and ± altitude (all nine corner combinations), not a 1σ figure, and
  leaves out refraction scatter (±0.15°) and, for the Moon, the parallax range (±0.06°). The panel text now mentions
  both. Proposed: a third "± refraction" input defaulting to 0.15° for altitudes under 2°, combined in quadrature, and
  the range labelled as such.
- Observer height is handled only through the apparent altitude the user enters (or the terrain model, which includes
  curvature and terrestrial refraction k = 0.13: correct and stated in its export). Proposed: a one-line helper in the
  panel, "sea or plain horizon from eye height H: −1.76′ × √H(m)" (geometric dip 1.93′√H less terrestrial refraction).

### 14–17. Nits

- **CSV** (`Measurements.ToCsv`): `time_ut` uses astronomical year numbering (−2499 = 2500 BCE) and the Julian calendar
  before 15 Oct 1582, marked "(Julian)"; `declination_deg` is the horizon point's (no parallax). Now documented in
  code, and three columns are appended: `declination_moon_centre_deg`, `pressure_hpa`, `temperature_c`. Existing
  columns keep their positions; logs saved earlier load with 1010 hPa and 10 °C (checked).
- **Vendored engine and sky view** (`Vendor/AstronomyEngine`, `wwwroot/js/sky.js`: other agents' files, not edited):
  `RefractionAngle` and the sky view's `refraction()` hold Sæmundsson's formula constant below −1° true altitude. So
  where a skyline is lower than about −0.4° apparent, the drawn Sun, Moon and declination lines sit 3′ (at −0.5°) to
  11′ (at −1°) lower than the Sightline panel and the lines' azimuth labels now assume (finding 2's table). Above
  −0.35° nothing differs. Fix in both places by using the inverse of Bennett (`Archaeo.RefractionForTrue`, twelve
  fixed-point steps) or by continuing the formula to −2.4° true.
- **Sky view centre readout** (`Home.razor`, another agent's file): "δ" is the declination of the horizon point with
  standard refraction removed when refraction is on, and none when it is off. A title attribute saying so would do.
- **ΔT**: SMH 2016/2020 inside −720…2019, the authors' table to −2000, then their parabola with the 1,500-year term.
  Values: 2000 BCE 12.77 h ± 17 min; 3000 BCE 20.69 h ± 27 min; 4000 BCE 30.4 h ± 39 min (Espenak–Meeus differs by
  680 s, 190 s and 940 s). The ± before 2000 BCE is the app's own t² extension of the table's last error, as the code
  says; the true uncertainty there is not known and is probably larger. None of this affects declinations, azimuths
  or heliacal dates (those follow the Sun and stars in the local sky; a ΔT error moves them by under 0.01 day). It does
  move eclipse visibility and the clock time of lunar events: 27 min of ΔT is 6.6° of longitude.
- **Solstice target** is the mean obliquity; the Sun's actual maximum is within 9″ of it (nutation), e.g. +23.4380°
  against 23.4358° in 2026. In 3000 BCE the engine's Sun peaks 15″ above the Vondrák mean obliquity; the part beyond
  nutation comes from the engine's older precession model, which the parallel Vondrák task replaces. The Sun is within
  1′ of its limit for about two days either side of the solstice, which bounds how well a solstitial line can fix a day.
- **Arcus visionis method, setting**: the listed time is the star's setting on the first unseen evening minus one day
  (a minute or so from the true last-evening time). The same AV is used for rising and setting, as Ptolemy did.
- `LunarInclination` 5.145° against 5.1454° (5°08′43″): 1.4″, ignored.
- The sightline's "epoch" is the UT calendar year; the obliquity is taken at the app's current instant.

## Verified correct

| Quantity | Method in the app | Check | Agreement |
|---|---|---|---|
| Mean obliquity | Vondrák, Capitaine and Wallace 2011 (`Precession.MeanObliquityDeg`) | Laskar 1986 series | 0.0″ at 2026, 0.3″ at 1 CE, 2.0″ at 2000 BCE (23.9235° vs 23.9240°), 5.5″ at 3000 BCE (24.0194° vs 24.0210°), 10.8″ at 4000 BCE |
| Solstice declination | ±ε | engine's Sun at λ = 90°, 270° | 8″ (2026), 7″ (2000 BCE), 15″ (3000 BCE) |
| Cross-quarter by longitude | asin(sin ε · sin 45°) | formula | exact |
| Standstill limits | ε ± 5.145° | engine's monthly extremes over 20 years at 2025, 2000 BCE, 3000 BCE | mean limit; extremes at +0.14° to +0.16° as theory requires (finding 5) |
| Dates of the 2025 major and 2015 minor standstill extremes | golden-section search on geocentric δ of date | published dates and values (recalled) | 7 Mar 2025 +28.72°, 22 Mar 2025 −28.73°, Oct 2015 +18.14° |
| Azimuth ↔ declination spherical formulas | `DeclinationOf`, `AzimuthAt`, `HorizonOf` | each other; engine's Sun at four altitudes | round trip exact; Sun 0.04′ |
| Bennett refraction above 0° | `RefractionFromApparent` | Sæmundsson, engine | 34.5′ at 0°, 28.8′ at 0.5°, 18.2′ at 2°, 5.4′ at 10°; within 0.1′ |
| Lunar parallax in altitude | asin(sin π · cos h) on the topocentric altitude | engine's topocentric Moon | plain δ equals the topocentric δ within 0.001°; Moon-centre δ equals the geocentric δ within the parallax variation |
| Flat-horizon rise azimuths (centre, upper limb) | `RiseAzimuth` | engine sunrise, 3 latitudes | 0.01°–0.03° |
| Heliacal rising of Sirius, arcus visionis (after fix 3) | geometric, classical definition | Sothic literature: Memphis 17–19 Jul Julian; one day per degree of latitude; Censorinus 20 Jul 139 CE | reproduced (table in finding 3) |
| Heliacal, physical model | Schaefer extinction, twilight and moonlight sky, Hecht/Schaefer threshold (`docs/research/heliacal-visibility.md`) | Sirius 9°–11° band; rising-to-setting asymmetry | implied AV 9.5°–11.6° for k 0.25–0.35 at four sites and five epochs; last evening visibility implies 0.2° less to 1.0° more than the rising. Planet cases were validated earlier (that note); not repeated |
| Terrain skyline | DEM ray on the ellipsoid plus terrestrial refraction k = 0.13 | code reading | correct and stated in the exported profile's header |
| Calendars and year labels | Julian before 15 Oct 1582, proleptic; astronomical years internally, "BCE" in every UI label (`YearText`) | code reading; 1 BCE = year 0 | consistent; the only astronomical-year text a user sees is the ISO time in the CSV (now documented) and the new Year row, which gives both |
| Local time for ancient dates | local mean time outside 1900–2200, labelled "LMT" | code reading | correct; heliacal and lunar results print the calendar and the offset label |
| ΔT | SMH 2016/2020 with published σ to −2000 | Espenak–Meeus | 0.3%–1.5% apart at 2000–4000 BCE, inside the quoted σ |

## What changed in the code

- `AstroTool.Core/Sky/Archaeo.cs`: constants for Δ, semi-diameters, solar parallax, standard atmosphere;
  `RefractionFromApparent(h, P, T)`; `RefractionForTrue` as its inverse; `PressureAtHeight`; `RiseAzimuth(…, limbDeg,
  parallaxDeg)`; `Sightline` rewritten around geocentric Sun/Moon limb declinations (`SightlineResult.Sun`, `.Moon`,
  `.RefractionDeg`; `SightlineMatch.Detail`); `TimeMidpoints`; target notes state their formulas.
- `LunarExtremes.cs`: parallax of the instant (`LunarExtreme.ParallaxDeg`), same refraction as elsewhere.
- `Heliacal.cs`: classical definition by default; method text; documented default-AV comparison.
- `Measurements.cs`: pressure and temperature stored; CSV columns appended.
- `SightlinePanel.razor`, `ToolsPage.razor`: conventions in the visible text (not only tooltips), new rows and inputs.
- `docs/research/heliacal-visibility.md`: definition updated.

## Open questions for the owner (defaults applied)

1. Default arcus visionis for stars fainter than Sirius: keep 11.5° + 1.1° m, or steeper (finding 9)?
2. Draw the ±0.15° band beside the standstill lines (finding 5)?
3. Should the sky view's horizon labels be for the centre (now), the upper limb, or selectable (finding 6)?
4. Use site-height pressure for refraction everywhere (finding 10)? It lowers refraction by 1.2% per 100 m.
