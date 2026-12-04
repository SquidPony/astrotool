# Horizon profiles from a digital elevation model

Status: implemented 2026-12-03/04 (`AstroTool.Core/Sky/TerrainHorizon.cs`, `TerrainTiles.cs`; Settings, horizon card,
"Compute from terrain"; UI action `computeHorizon`). Validation below was run with
`ASTROTOOL_TERRAIN_DIR=<dir> dotnet test --filter TerrainHorizonLive` (network; not part of the normal suite).

## Method

- **Data**: AWS Terrain Tiles, Terrarium PNG encoding (`elevation = R*256 + G + B/256 - 32768` m), 256 px Web Mercator
  tiles, no key. Sources differ by region and zoom (Tilezen joerd `docs/data-sources.md`): at zoom 10-15 the US uses
  3DEP/NED, England the Environment Agency 2 m LiDAR, Austria/Norway/NZ/Mexico national DEMs, land above 60°N ArcticDEM,
  elsewhere SRTM; zoom 9 uses EU-DEM in Europe; GMTED at zoom 4-8 above 60°N; ETOPO1 for oceans. Attribution text (joerd
  `docs/attribution.md`) is in `TerrariumHttpTileSource.Attribution` and the Settings credits.
- **Zoom per distance**: the nearest band uses the coarsest zoom whose pixel is at most 30 m at the site's latitude
  (z12 in Britain, z13 at Chaco). Further out the zoom steps down once a pixel of the next coarser zoom subtends less than
  `FarAngularResolution` at that distance: 0.0015 rad (0.09°, "Fine", the app's default) or 0.003 rad (0.17°, "Standard").
- **Rays**: every 0.25° (0.1-0.5° selectable) along WGS84 geodesics (Vincenty direct at 2 km knots, linear between;
  Vincenty's own test line reproduced to 1 cm in the tests). Samples every half pixel of the band's zoom, starting two
  near-band pixels from the site (about 50-60 m): the DEM says little about closer ground.
- **Altitude**: exact, from Earth-centred coordinates of observer and ground point (ellipsoid normal as "up"), so Earth's
  curvature is built in; DEM heights are orthometric and treated as ellipsoidal heights (the geoid tilts by about
  1 m per 50 km, 0.001°). Ground below sea level is read as sea level (ETOPO1 depths are not a skyline) unless the site
  itself is below sea level.
- **Terrestrial refraction**: apparent = geometric + k·d/(2R_A), with R_A the normal-section radius along the azimuth.
  **k = 0.13** by default, the classical geodetic coefficient (Gauss; see F. K. Brunner (ed.), *Geodetic Refraction*,
  Springer 1984). HeyWhatsThat uses 0.14 (its page script: `result.refraction : .14`). Near the ground k depends on the
  temperature gradient and varies strongly through the day (Hirt et al. 2010, *J. Geophys. Res.* 115, D21102), so it is
  user-settable. At 10 km, Δk = 0.1 moves the horizon by 0.0045°; at 50 km by 0.022°.
- **Output**: `HorizonProfile` (az, apparent altitude) plus, per ray, distance to the skyline point and its lat/lon/height
  (`TerrainHorizonResult.Points`, CSV via "Show as text"). Rays whose maximum lies in the last 2 % of the traced distance
  are counted (`RaysAtLimit`) and the UI suggests tracing further.
- **Cache**: tiles in `FileSystem.CacheDirectory/terrarium/z/x/y.png` (atomic write). A site computed once recomputes
  offline. Typical sizes (about 95 KB per tile): 50 km Standard 90-115 tiles, 50 km Fine 180-250, 160 km Fine about 370
  (35 MB). Android may purge the cache directory under storage pressure; the saved horizon itself is in Preferences.

## Validation

### 1. HeyWhatsThat, Liverpool Cathedral tower (full 360°, independent implementation)

HeyWhatsThat panorama `HIFVTBGK` (the example ID in skyscapeR's `downloadHWT` documentation), fetched 2026-12-03 from
`https://www.heywhatsthat.com/api/horizon.csv?id=HIFVTBGK&resolution=.125` (2,880 bins). Panorama page: 53.397405 N,
2.973304 W, 330 ft above ground, 520 ft above sea level. Ours with the same observer (ground 57.9 m, eye 100.6 m),
k = 0.14, traced to 160 km. Skyline features are 30-121 km away (Welsh mountains, Pennines, Lake District).

| Far detail | Tiles | Median (ours − HWT) | 5-95 % | RMS | Max abs |
|---|---|---|---|---|---|
| Standard (0.003 rad) | 150 | −0.009° | −0.037° … 0.000° | 0.019° | 0.18° |
| Fine (0.0015 rad) | 366 | −0.003° | −0.020° … +0.001° | 0.011° | 0.19° |

Shifting our profile by ±1° in azimuth raises the RMS to 0.05°, so both use true azimuths. 2,829 of 2,880 bins pick the
same skyline feature (distance within 10 %). The residual is slightly negative because coarse far tiles shave summits;
the few 0.2° outliers are where two ridges at different distances nearly tie. The DEM ground at the cathedral is 44.8 m,
13 m below HWT's 57.9 m (the comparison used HWT's value).

### 2. Newgrange, Ray (1989) theodolite survey

T. P. Ray, "The winter solstice phenomenon at Newgrange, Ireland: accident or design?", *Nature* 337, 343-345 (1989), as
excerpted at newgrange.com: local horizon in the direction of midwinter sunrise **55′ ± 2′ (0.917° ± 0.033°)**, sunrise
azimuth for about 3150 BC 133°54′. Ours (53.69473 N, 6.47552 W, eye 1.6 m above DEM ground, k = 0.13): **0.947° at
az 133.9°** (skyline 2.8 km away, the ridge south-east of the monument; 0.894° at 135°). Difference +0.03°, at the edge of
Ray's stated error; Ray's eye was in the chamber looking through the roof-box, ours 1.6 m above the DEM surface of the
mound, which accounts for differences of this size.

### 3. Open Topo Data point elevations

Recorded real tile 12/819/1607 (Chaco Canyon, the test fixture) at 8 points against Open Topo Data `ned10m` and
`srtm30m` (2026-12-03): all within 6 m of NED and 12 m of SRTM; this is a unit test (`RealTileMatchesOpenTopoData`).
Skyline points of the computed horizons (20 per site, every 18°) against Open Topo Data (mean, SD, max abs of ours − them):

| Site | vs EU-DEM 25 m / NED 10 m | vs SRTM 30 m |
|---|---|---|
| Stonehenge | +1.1, 1.4, 3.5 m | 0.0, 1.6, 3.8 m |
| Newgrange | −0.2, 2.7, 8.4 m | −1.3, 2.9, 9.6 m |
| Callanish | −1.1, 1.4, 4.7 m | −0.4, 5.6, 19.0 m |
| Kintraw | −5.2, 12.2, 55.6 m | −13.9, 14.9, 65.9 m |
| Chaco (Pueblo Bonito) | −0.1, 0.3, 0.7 m (NED) | +5.2, 6.5, 19.1 m |

- Chaco: the tiles are 3DEP/NED (agreement 0.3 m). SRTM puts the cliff edge 110 m north of Pueblo Bonito about 16 m
  lower, which would lower the north horizon by several degrees: in the near field the choice of DEM dominates.
- Kintraw: the outliers are summits on Jura 30-63 km away sampled on Standard far tiles (z9, 180 m pixels) that sit
  55 m under EU-DEM. With Fine detail the Paps of Jura notch (az 225°, 45 km) rises from 0.570° to 0.595°. Hence Fine is
  the app default; Standard is offered for slow or metered connections.
- Near Kintraw, SRTM is 15-20 m above both EU-DEM and the tiles, probably forest canopy in SRTM's radar surface (not
  checked); the tiles follow the bare-earth model there.

### Sites computed (k = 0.13, eye 1.6 m, Standard detail unless stated)

| Site | Azimuth | Horizon | Distance |
|---|---|---|---|
| Stonehenge (51.17886 N, 1.82621 W) | 50° (summer solstice sunrise) | 0.586° | 2.7 km |
| Stonehenge | 230° (winter solstice sunset) | 0.479° | 4.2 km |
| Newgrange | 133.9° | 0.947° | 2.8 km |
| Callanish (58.19753 N, 6.74533 W) | 160° / 190° | 0.921° / 1.144° | 20 / 26 km (Harris hills) |
| Chaco, Pueblo Bonito | 0° (north cliff) | 14.19° | 110 m |
| Chaco, Pueblo Bonito | 120° (winter solstice sunrise) | 0.869° | 5.8 km |
| Kintraw (56.1912 N, 5.4954 W), Fine | 225° (Jura) | 0.595° | 45 km |

No published values were found for Stonehenge, Callanish or Kintraw in the time available that could be checked; they
are listed for comparison with the owner's own surveys.

## Limits (shown in the UI)

- Bare-earth model: no trees, buildings, walls, banks or monuments. Near-field skylines (closer than about 1 km, drawn
  amber in the preview) depend on 10-30 m pixels and bilinear interpolation, and are the least reliable part.
- Far summits are smoothed by coarser tiles (Fine: pixel at most 0.09° at its distance).
- Terrestrial refraction is a single coefficient; real k near the ground varies (see above), most at long, low sightlines.
- Coverage: Web Mercator tiles stop at ±85°; above 60°N the tiles use ArcticDEM (a surface model from stereo imagery).

## Not done / next

- Literature values for Stonehenge, Callanish and Kintraw horizons (e.g. Ruggles 1999, *Astronomy in Prehistoric Britain
  and Ireland*) to check against when the books are at hand.
- A HeyWhatsThat comparison at an archaeological site needs a panorama there; creating one submits a job to their server,
  which was not done.
