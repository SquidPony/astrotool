# Decisions

Newest first. Why a decision was made and when, so later sessions don't re-litigate it.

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

## 2026-12-09: Engine precession on Vondrák 2011; corrections refitted in segments to 9501 BCE
- **Precession.** The engine's `precession_rot`, mean obliquity and sidereal time now use Vondrák, Capitaine & Wallace
  2011 (`Sky/Precession.cs`), which the ecliptic of date already used. IAU 2006 is a polynomial: against Vondrák its
  pole is 0.5' off at 3000 BCE and 3.6' at 5000 BCE, almost all in declination, so in rising and setting azimuths.
  Near the present the two agree to 0.001". Sidereal time is the integral of the equinox's motion along the equator
  from the same matrix, so hour angles stay consistent (an IAU 2006 sidereal-time polynomial with a Vondrák matrix
  would be 10" out at 3000 BCE). The IAU code stays in the file behind `Astronomy.Iau2006PrecessionOnThisThread`.
- **The old fit failed outside its span.** Holding only the polynomial at the edge let slow resonant terms run on:
  Jupiter and Saturn were tens of degrees off within decades of 3000 BCE, over 100° near 5000 BCE. The main user works
  at 3000-5000 BCE, so this was fixed here and not left as a note. Now the fit runs from 9501 BCE (Horizons serves
  DE441 from 9999 BCE) to 3000 CE in five 2,500-year segments (one polynomial cannot follow 125 centuries), and
  outside it the correction is held in a way that stays bounded (see `LongTermFit.MinT`).
- **More terms.** Trials on held-out instants showed the error floor came from missing arguments, not from segment
  length: adding lunar arguments, harmonics of each planet's anomaly and great-inequality combinations cut Saturn's
  worst case for 3000 BCE - 3000 CE from 13.5' to 1.3', Mercury's from 4.7' to 0.5', the Moon's from 1.1' to 0.2'.
  Rejected: one segment for the whole span (with the old terms the Moon was 28' off at worst), 10 or more segments (no gain).
- **Moon target.** The Moon is fitted to DE441's geometric vector. The old samples were astrometric directions, 20"
  away (Earth's motion during the light time); once the basis had a term at the lunar month it fitted that offset
  and the apparent Moon came out 0.36' wrong at the present, which is how it was found.
- **Earth-Sun distance** is corrected too: its error (245 ppm RMS at 5000-3000 BCE) moved Venus by up to 2'.
- **Fit method.** Normal equations on unit-length columns with a 1e-9 ridge: in the old fit slow terms and the
  polynomial cancelled by thousands of arcminutes, which is what ran away outside the span.
- **Reference for the frame of date.** No outside check of Vondrák was possible: Horizons' apparent places use its
  own long-term frame, which differs from Vondrák by 0.4' in declination at 5000 BCE (IAU 2006 differs by 3.4').
