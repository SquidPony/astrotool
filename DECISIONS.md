# Decisions

Newest first. Why a decision was made and when, so later sessions don't re-litigate it.

## 2026-12-09 Archaeo audit: conventions fixed in code (full findings in docs/ARCHAEO-AUDIT.md)
- **Arcus visionis = Sun's depression with the star at true altitude 0°** (Ptolemy, Schoch), not 1° as before. Why:
  published AV values and the physical model's "implied arcus visionis" use that definition; the old one made the same
  number about 1° stricter (Sirius at Memphis, AV 10°: 19 July became 18 July Julian, 2000 BCE). The default AV formula
  (11.5 + 1.1 m) is unchanged; it is at the early end for stars of magnitude 1 and fainter (owner question in the audit).
- **One refraction law in both directions:** Bennett 1982 for apparent to true, and its numerical inverse for true to
  apparent (was Sæmundsson held constant below −1° true, 3′ to 11′ short for skylines at −0.5° to −1°). Pressure and
  temperature are optional inputs of the Sightline panel only; the default stays the formula's 1010 hPa and 10 °C
  everywhere so that the panel, the declination lines and the engine's drawn Sun and Moon agree. Site-height pressure
  for the whole engine is proposed, not done (it belongs in SkyEngine).
- **Lunar targets are quoted at their geocentric declination** (ε ± i) and compared with the parallax-corrected
  Moon-centre declination of the sightline (Thom's and Ruggles' practice), instead of shifting the target by the
  parallax and showing that shifted number under the standstill's name.
- **Disc convention is the centre** everywhere (lines, labels, extremes); the Sightline panel and the Tools Epoch card
  also give the upper limb (and the panel the lower limb). Mean semi-diameters 16.0′ and 15.5′, mean lunar parallax
  57.0′, except the lunar extremes list, which uses the parallax of each night.
- **Standstill lines stay at the mean limits ε ± i**; the ±0.15° swing is stated in the labels and the scan gives the
  actual monthly extremes. **Cross-quarter lines stay at solar longitude 45° etc.**; the Tools page adds the
  declinations by time (halfway between solstice and equinox; halfway between the solstices).

## 2026-12-09 Survey photo on tap: DSS2 colour via CDS hips2fits
- **What:** the details sheet of a star or deep-sky object has a "Survey photo" button. On tap only (never
  automatically) the phone fetches one JPEG cutout of that patch of sky from CDS hips2fits, caches it
  (`FileSystem.CacheDirectory/survey`, 50 MB, least-recently-used eviction) and shows it with its credit line.
  Nothing is bundled in the app.
- **Survey: DSS2 colour (`CDS/P/DSS2/color`) everywhere.** It is the only one of the candidates with all-sky
  coverage (`moc_sky_fraction = 1`) and explicitly written terms that cover software applications.
  Pan-STARRS DR1 colour covers 76-78% of the sky (dec > -30°) and DESI Legacy Surveys less; mixing surveys would mean two
  credit lines and a coverage test for a first version, so not now. Pan-STARRS is the obvious upgrade for small
  northern galaxies later (see below for its terms).
- **Terms found (checked 2026-12-09):**
  - DSS (all plates, and the colour images derived from them): STScI "Copyright Notice" says the images are not public
    domain, "may be used freely for all scientific, educational, and non-profit purposes", naming software
    applications and websites as examples, under CC BY-NC-SA 4.0, which forbids for-profit use.
    Copyright holders: POSS-II plates © Caltech; UK Schmidt plates © UK SERC/PPARC (to 1993) and the
    Anglo-Australian Observatory Board (from 1993); colour images keep the rights of their plates.
    https://archive.stsci.edu/dss/copyright.html ; MAST data-use page repeats the DSS/GSC exception:
    https://archive.stsci.edu/publishing/data-use
  - The CDS HiPS (`https://alasky.cds.unistra.fr/DSS/DSSColor/properties`): `obs_copyright = Digitized Sky Survey -
    STScI/NASA, Colored & Healpixed by CDS`, `obs_copyright_url = http://archive.stsci.edu/dss/copyright.html`,
    `hips_copyright = CNRS/Unistra`, plus a long `obs_ack` (STScI grant NAG W-2166, Palomar/Caltech, UK Schmidt/ROE/AAO).
  - hips2fits (https://alasky.cds.unistra.fr/hips-image-services/hips2fits): public, no key, no stated terms of use
    or rate limit. The only limit stated is 50 million pixels per cutout. It asks research use to acknowledge
    "This research made use of hips2fits, a service provided by CDS." No User-Agent rule was found; we send
    `AstroTool/1.0 (open-source astronomy app; +https://github.com/SquidPony/astrotool)` (no personal data).
  - Pan-STARRS DR1 (not used yet): served from MAST, whose default is public domain (CC0) except listed exceptions
    (DSS/GSC, HLSPs); PS1 asks publications to use its long acknowledgement and cite Chambers et al. 2016.
    https://outerspace.stsci.edu/spaces/PANSTARRS/overview , https://archive.stsci.edu/publishing/data-use
  - DESI Legacy Surveys: its acknowledgement page could not be fetched (TLS error); not used.
- **Why this is allowed:** AstroTool is free, open source and non-profit. Each image is fetched on the user's own
  device, for their own viewing, with the credit and licence shown next to it. The cached copy stays on the device
  and is never redistributed. The NC clause means **the app must never be sold or carry ads while it shows DSS images**;
  if that ever changes, switch to a public-domain survey (e.g. Pan-STARRS from MAST) or remove the feature.
- **Credit shown under every image** (`SurveyImageSource.DssCredit`): "Digitized Sky Survey (DSS2) – STScI/NASA;
  POSS-II plates © Caltech/Palomar, UK Schmidt plates © UK SERC/PPARC and AAO. Coloured by CDS (CNRS/Unistra);
  cutout from CDS hips2fits. CC BY-NC-SA 4.0." (sentence text is the code's constant; links to the STScI notice).
- **Load:** one request of about 100 KB per tap, cached so that each field is fetched once. That is less than a
  browser session in Aladin Lite.

## 2026-12-09 Telescope targets: the dark window and the list
- **Dark window:** Sun's centre (geometric) below −12°, i.e. from nautical dusk to nautical dawn; astronomical darkness
  (−18°) never comes in summer at the latitudes of Britain and north, so −12° keeps a usable list all year. If it is
  already dark, from now to dawn; otherwise the next window within 24 h. No −12° night: −6°, then the horizon, each with
  a note; midnight sun: the 6 h around the Sun's lowest point; polar night: 24 h. Sun sampled every 10 min, crossings
  bisected to ~10 s; objects sampled every 10 min plus the window's ends (apparent altitude, refraction on).
- **Equipment filter is an exact match** on the least equipment that shows an object well (eye / binoculars / small
  70-100 mm / larger 150 mm+), not "everything this equipment can reach": with "up to" semantics the largest class
  would be the whole list.
- **Notes only state figures we are sure of** (WDS separations and magnitudes, GCVS ranges and periods, rounded);
  others are left out. Objects missing from the app's catalogues were added from OpenNGC (deep sky) or dropped (stars).

## 2026-12-03 Replace the hand-rolled ephemeris with Astronomy Engine
- **What:** AstroTool.Core computes Sun/Moon/planet/Galilean-moon positions, rise/set/culmination, moon phases,
  eclipses and seasons with Astronomy Engine (`CosineKitty.AstronomyEngine` 2.1.19, MIT, zero dependencies).
- **Why:** accuracy is the top requirement of the original brief (PR #1 prompt). The old engine (Copilot, 2026-04)
  was simplified VSOP87 "secular elements" + a 15-term lunar series, and its star code was outright wrong
  (e.g. Altair RA 9.72h vs true 19.85h on 2026-12-03: the proper-motion step garbles RA), yet its 88 tests passed.
  Astronomy Engine is validated against JPL Horizons/NOVAS to ~1 arcminute.
- **Checked before adding (standing rule):** OSV query for the NuGet package returned no advisories; the release is
  from 2023-12-14; no transitive dependencies.
- **Stars:** catalog J2000 positions + proper motion, rotated to the observer's horizon with Astronomy Engine's
  precession/nutation matrices (one matrix per frame), refraction applied. Annual aberration (<=20") ignored.
- **Star catalogue to V 8.0 (2026-12-08):** 41,057 Hipparcos stars (was 9,827 to V 6.59). The conventional naked-eye
  limit is 6.5, but practised observers at the darkest sites reach 7.6 to 8.0 (Bortle class 1), so the old file could
  not show everything the best eyes see. Rows from `scripts/data/extend_stars.py` (CfA VizieR mirror; CDS was down),
  checked against the old rows: identical positions for all 9,827. Hipparcos is complete to V 7.3 at worst, so the
  last half-magnitude is slightly thin. No names for the added stars.
- **Owner latitude (2026-12-03):** all previous code/UI was made by older agents and may be discarded freely.

## 2026-12-03 Automated UI testing via WebView2 DevTools, app runs offscreen
- `scripts/qa/start-app.ps1` launches the Windows build on StudioKit's hidden desktop with
  `--remote-debugging-port`; `scripts/qa/cdp.ps1` drives it (JS eval, screenshots). No app changes needed, and it
  keeps windows off the owner's screen (StudioKit quiet rule).
- Note: Blazor caches JS interop function lookups, so wrapping `window.AstroTool.*` after load does not intercept calls.

## 2026-12-03: Vendor Astronomy Engine and correct it for deep time
Measured against JPL DE441 (Horizons), Astronomy Engine 2.1.19 drifts far from the present: at 2000 BCE the Moon is
~54' off, the Sun 4.5', Jupiter 21'; at 3000 BCE the Moon ~98'. Precession and nutation are fine (< 0.4').
The Moon's error is mostly a t-squared term (its 1954 lunar theory uses an older tidal acceleration).
For an archaeoastronomy user this matters (lunar standstills, solstice alignments), so we vendored the single MIT
source file (`AstroTool.Core/Vendor/AstronomyEngine`, exact v2.1.19) and patched in empirical corrections to Earth's,
the planets' and the Moon's coordinates, fitted to DE441 at 2,400 random epochs 3000 BCE – 3000 CE and checked on 400
others (results table in the Vendor README; Sun 0.1', Moon 1', Venus 0.13', Saturn 13.5' worst case).
A regular sampling grid was tried first and aliased the periodic errors into the fit: use random epochs.
Alternatives rejected for now: shipping Chebyshev fits of DE441 (tens of MB), porting ELP/MPP02 (large, slower to verify).
Also: time is `SkyTime` (UT days since J2000) everywhere, so BCE dates work; calendars are proleptic Julian/Gregorian
with astronomical year numbering; the observer clock uses the time zone 1900–2200 and local mean time otherwise.
