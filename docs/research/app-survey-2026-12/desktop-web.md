# Competitor survey: desktop and web astronomy software

Survey date: 2026-12-17. Scope: desktop and browser programs, plus a few specialist archaeoastronomy tools that feed them.
Phone/tablet apps are covered elsewhere.

**Legend for cells:** ✓ = has it (checked against a current source this session) · ✓* = has it according to
general knowledge or older docs, **not re-checked this session (treat as unconfirmed)** · – = not present / not known
to be present · ? = could not determine · ext = only via an outside tool or file import.

**Limits of this survey:** Reddit refused automated access, and Cloudy Nights and in-the-sky.org blocked page reads
(search-result snippets only). The web-search budget ran out partway through, so Guide 9, Redshift, TheSky,
AstroPlanner and Deep-Sky Planner rest mostly on vendor pages and memory. Stellarium was checked in depth from its
GitHub source, user guide and issue tracker.

---

## 1. Feature matrices

### 1a. Full planetarium programs

| Feature | Stellarium 26.3 | Stellarium Web | Cartes du Ciel 4.x | KStars 3.8 | Starry Night 8 Pro Plus | TheSky Pro 10.5 | Guide 9 | Celestia | SpaceEngine 0.991 | WWT |
|---|---|---|---|---|---|---|---|---|---|---|
| **Sky display** | | | | | | | | | | |
| Several projections (stereographic, fisheye, cylinder, etc.) | ✓ | ✓* | ✓* | ✓* | ✓* | ✓* | ✓* | – | – | ✓* |
| Realistic atmosphere / twilight sky model | ✓ (lightweight model default, ShowMySky optional) | ✓ | – | – | ✓* | ✓* | – | ✓* | ✓* | – |
| Extinction / refraction settings | ✓ | ? | ✓* | ✓* | ✓* | ✓* | ✓* | – | – | – |
| HiPS survey overlays | ✓ | ✓ | ✓* | ✓ | – | – | – | – | – | ✓* |
| Star trails | ✓ (26.2) | – | – | ✓* | ✓* | ? | – | – | – | – |
| **Time range and accuracy** | | | | | | | | | | |
| Years supported | ±200,000 (since 25.3) | ? | DE431: 13000 BC–17000 AD; built-in fallback −3000…+3000 | ? | 4713 BC–9999 AD | ? | ? | effectively unlimited, accuracy undefined | ? | ? |
| User-selectable ΔT model | ✓ many + custom | – | ✓* | ? | ✓ manual ΔT | ? | ✓* | – | – | – |
| Long-term precession model | ✓ Vondrák 2011 | ✓* | ✓* | ✓* | ✓* | ✓* | ✓* | – | – | – |
| Optional JPL DE440/441 | ✓ | – | ✓ (DE430/431) | – | – | ✓* | ✓* | – | – | – |
| 3D stellar motion (proper motion + radial velocity) | ✓ (6D for stars brighter than mag 10.5) | ? | ✓* (2D proper motion) | ✓* | ✓* | ✓* | ✓* | ✓* | ✓* | – |
| Published accuracy appendix | ✓ | – | – | – | vendor support articles | – | – | – | – | – |
| **Horizons and landscapes** | | | | | | | | | | |
| Photo panorama landscape | ✓ | ✓ | – | ✓ (terrain overlay) | ✓ | ✓* | – | – | – | – |
| Polygonal (az/alt list) horizon | ✓ | – | ✓ | ✓ (artificial horizon) | ✓* | ✓* | ✓* | – | – | – |
| Horizon from DEM, built in | – (ext: HeyWhatsThat, PeakFinder, Skyliner, OpenPanorama, Horizon) | – | – (ext) | – | – | – | – | ✓* (3D terrain on planets, coarse) | ✓* (procedural/real terrain, coarse) | – |
| 3D georeferenced site models | ✓ Scenery3D | – | – | – | – | – | – | ✓* (3D models) | ✓* | – |
| Observer height changes horizon dip | – (#4810 closed) | – | ? | ? | ? | ? | ? | ✓* | ✓* | – |
| **Archaeoastronomy aids** | | | | | | | | | | |
| Solstice, equinox, cross-quarter declination lines | ✓ ArchaeoLines | – | – | – | – | – | – | – | – | – |
| Major/minor lunar standstill lines (with parallax) | ✓ | – | – | – | – | – | – | – | – | – |
| Zenith and nadir passage lines | ✓ | – | – | – | – | – | – | – | – | – |
| Custom azimuth/altitude/declination lines, labelled | ✓ (2 each) | – | ✓* (grid only) | – | ? | ? | – | – | – | – |
| Great-circle bearing to a place (qibla style), with distance | ✓ (distance added 26.3) | – | – | – | – | – | – | – | – | – |
| Heliacal/acronychal/cosmical dates | ✓ (Observability plugin; twilight altitude only, no vision model) | – | – | – | ? | – | – | – | – | – |
| Physical visibility model (Schaefer-type) | – | – | – | – | – | – | – | – | – | – |
| World map of where a star is visible, any epoch | ✓ Object Visibility (26.3) | – | – | – | – | – | – | – | – | – |
| Historical calendars | ✓ about 45 calendars | – | ✓* (Julian/Gregorian switch) | ✓* (Julian/Gregorian) | ✓* | ✓* | ✓* | – | – | – |
| Sky cultures | ✓ about 40 cultures, maker plugin, territory and period data | ✓* (subset) | – | ✓* (few) | – (Western, plus a few) | – | – | – | – | ✓* (few) |
| Step by synodic month, saros, sidereal day; jump to rise/transit/set | ✓ Time Navigator (in source Nov 2026; next release, unconfirmed) | – | ✓* | ✓* | ✓* | ✓* | ✓* | – | – | – |
| **Catalogues and data** | | | | | | | | | | |
| Gaia-scale star catalogue | ✓ | ✓ (1 bn+) | ✓ (Gaia DR3, 2024) | ✓* | ✓* | ✓* | – (UCAC-3, 100 M) | – | ✓* (procedural) | ✓* (via HiPS) |
| Satellites (TLE, CelesTrak) | ✓ (CSV, Alpha-5) | ✓* | ✓ | ✓* | ✓* | ✓ (module) | ✓* | ✓* | – | – |
| Aircraft (ADS-B) | ✓ Planes plugin (26.2) | – | – | – | – | – | – | – | – | – |
| Exoplanets, novae, supernovae, pulsars | ✓ | ✓* | – | ✓* | ✓* | ? | ✓* | ✓* | ✓* | ✓* |
| Meteor showers, radiants | ✓ | ✓* | ✓* | ✓* | ✓* | ? | ✓* | – | – | – |
| **Planning, logging, calculations** | | | | | | | | | | |
| Eclipse finder (global and local), transits | ✓ AstroCalc (local jump-to and Espenak timings 26.3) | – | ✓* | ✓* | ✓ (total solar eclipse module) | ✓* | ✓* | ✓* (eclipse finder) | – | – |
| Conjunctions/phenomena search | ✓ | – | ✓* | ✓ (Conjunctions tool) | ✓* | ✓* | ✓* | – | – | – |
| Altitude/azimuth vs time graphs | ✓ | – | ✓* | ✓ | ✓* | ✓* | ✓* | – | – | – |
| Observing lists / logbook | ✓ lists | ✓* | ✓* | ✓ planner and log | ✓ (OAL, LiveSky cloud) | ✓* | ✓* | – | – | – |
| Occultation predictions | – (#4120 open) | – | ✓* | ✓* | ? | ✓* | ✓ (a strength) | – | – | – |
| **Telescope and camera** | | | | | | | | | | |
| Mount control (ASCOM/INDI/LX200/NexStar) | ✓ | – | ✓* | ✓ (INDI/Ekos) | ✓ ASCOM | ✓ (+TPoint) | ✓* | – | – | ✓* |
| Camera, autoguiding, scheduler, live stacking | – (Oculars and Mosaic only for framing) | – | – | ✓ Ekos (live stacking 3.7.8) | – | ✓ (Cameras+) | – | – | – | – |
| **Scripting and automation** | | | | | | | | | | |
| Built-in scripting | ✓ JS scripts | – | ✓* | ✓* (D-Bus) | ✓* | ✓* (JS/COM) | – | ✓* (Lua CELX) | ✓* (SE scripts) | ✓* (pywwt) |
| HTTP API | ✓ Remote Control, OpenAPI docs (26.3) | ✓ (embeddable engine) | ✓* (TCP server) | ✓* | – | ✓* (TCP) | – | – | – | ✓* |
| **Education and presentation** | | | | | | | | | | |
| Guided tours, narration | ✓ (narration 25.4, `waitForKeypress` for clickers 26.2) | – | – | ✓* (What's Interesting) | ✓* | – | – | ✓* | ✓* | ✓ tours (a strength) |
| Planetarium dome output (fisheye, spheric mirror) | ✓ | – | – | – | ✓* | – | – | ✓* | ✓* | ✓* |
| Multi-instance sync | ✓ RemoteSync | – | – | – | – | – | – | – | – | – |
| VR headset | ✓* (old Oculus plugin) | – | – | – | – | – | – | – | ✓* | ✓* |
| Gamepad | ✓ (26.2) | – | – | – | – | – | – | – | ✓* | – |
| **Export and printing** | | | | | | | | | | |
| Print-quality charts | ✓* (screenshots, no print layout) | – | ✓* (a strength) | ✓* | ✓* | ✓* | ✓* (a strength) | – | – | – |
| Ephemeris table export (CSV) | ✓* | – | ✓* | ✓* | ✓* | ✓* | ✓* | – | – | – |
| **Platforms** | Win/Mac/Linux | browser | Win/Mac/Linux | Win/Mac/Linux | Win/Mac | Win/Mac/Linux incl. ARM | Win | Win/Mac/Linux, mobile | Win (Steam) | browser + Win |

### 1b. Planners, web services and specialist archaeoastronomy tools

| Feature | SkyTools 4 | Deep-Sky Planner | AstroPlanner | Heavens-Above | in-the-sky.org | timeanddate | NASA Eyes | JPL Horizons | Aladin | HeyWhatsThat / PeakFinder / Skyliner | Horizon (A. Smith) | skyscapeR (R) | Swiss Ephemeris heliacal |
|---|---|---|---|---|---|---|---|---|---|---|---|---|---|
| Sky chart | ✓ | ✓* | ✓* | ✓ (live) | ✓* | ✓ (night sky map) | 3D | – | ✓ (survey images) | – | – | – | – |
| Deep past (BCE) | ? | ? | ? | – | – | – | – | ✓ DE441: −13,200…+17,191 | – | n/a | ✓* | ✓ | ✓ |
| Horizon from DEM | – | – | ✓* (user horizon only) | – | – | – | – | – | – | ✓ (SRTM/AWS terrain; Stellarium export) | ✓ (SRTM 1″) | ✓ (via HeyWhatsThat) | – |
| Azimuth → declination with real horizon | – | – | – | – | – | – | – | – | – | – | ✓* | ✓ `az2dec` | – |
| Rise/set azimuths shown on a map | – | – | – | – | ? | ✓ azimuths in tables | – | – | – | ✓* (PeakFinder sun/moon paths) | ✓* | ✓* | – |
| Heliacal visibility model | – | – | – | – | – | – | – | – | – | – | – | – (arqastwb does) | ✓ (from Reijs' ARCHAEOCOSMO, 60°S–60°N only) |
| Contrast/detectability model for faint objects | ✓ (a strength) | ✓* | ✓* | – | – | – | – | – | – | – | – | – | ✓ (limiting magnitude) |
| Observing logbook | ✓ | ✓* (OAL) | ✓* | – | – | – | – | – | – | – | – | – | – |
| "Best now" real-time picks | ✓ | ✓* | ✓* | ✓ (passes) | ✓* | – | – | – | – | – | – | – | – |
| Satellite passes | ? | – | ✓* | ✓ (10-day, Starlink trains) | ✓* | – | ✓* | ✓ | – | – | – | – | – |
| Event calendar / alerts | – | – | – | – | ✓* (iCal/RSS, unconfirmed) | ✓ | ✓* (eclipses) | – | – | – | – | – | – |
| API / bulk data | – | – | ✓* (scripting) | – | ? | ? | – | ✓ REST API | ✓ VO/scripting | ✓* | – | ✓ (R) | ✓ (C library, many bindings) |
| CSV/table export | ✓* | ✓* | ✓* | – | ✓* | ✓* | – | ✓ | ✓ | ✓* | ✓* | ✓ | ✓ |

---

## 2. Notes by category

### 2.1 Sky display and projections
- Stellarium is still the reference for realism: a lightweight atmosphere model became the default in 26.3 (ShowMySky is
  optional), it has HiPS controls (26.3) and star trails (26.2), and toolbars can sit in other corners (26.3).
- Stellarium Web is a WebGL/WASM engine (AGPL) with Gaia stars (over 1 bn), HiPS, landscapes and atmosphere. It is
  embeddable, but has none of the archaeo plugins.
- KStars added a terrain overlay (an equirectangular PNG with a transparent sky, toggled with Ctrl+Shift+T) and
  custom image overlays (3.6.7). A 2025–26 bug report says large terrain PNGs make it very slow.
- Celestia and SpaceEngine are 3D space simulators, not ground-based planetaria. SpaceEngine 0.991 ("Universe
  Generation Update") shipped in late 2025. Celestia's stable desktop line is 1.6.x, with 1.7.0 builds for Windows
  and 1.9.x on mobile; the 1.7 feature list is unconfirmed.

### 2.2 Time range and accuracy (the point that matters most to the expert user)
- **Stellarium** (from its accuracy appendix):
  - Dates run from −200,000 to +200,000 since 25.3 (previously ±100,000). The guide says the wide range is only
    meaningful for proper motion and precession.
  - VSOP87 is recommended for −4000…+8000. The optional DE431/DE441 cover −13,000…+17,000; outside that, Stellarium
    falls back to VSOP87. The appendix includes a table of VSOP87 accuracy limits per planet.
  - Precession uses the long-term Vondrák 2011 model. Nutation is IAU2000B and is applied only for about ±6000 years.
  - Stars brighter than mag 10.5 get full 6D astrometry: position, proper motion, parallax and radial velocity (25.1).
    Stars from mag 10.5 to 16.75 get 2D proper motion only, and fainter stars are fixed.
  - ΔT has many selectable models plus a custom one. The guide openly asks for a ΔT model that works in the Mesolithic.
  - Open issue #4670 says the JPL Horizons ΔT algorithms in Stellarium need revising.
  - The guide explains astronomical versus historical year numbering (year 0) and the Julian-calendar drift of
    solstice dates.
- **Starry Night Pro Plus 8**: 4713 BC to 9999 AD, with ΔT set by hand. The vendor admitted a ΔT bug in versions
  6.2–6.4.3 that affected roughly 500 BC to 500 AD. In a vendor forum thread, 1446 BCE moon phases disagreed between
  programs by hours to days, and the vendor's answer was essentially "different apps give different results".
- **Cartes du Ciel**: with JPL DE431 it covers 13000 BC–17000 AD. Without a DE file it falls back to Moshier's
  plan404 for −3000…+3000. Version 4.3 added CALCEPH/SPICE for planetary moons.
- **JPL Horizons**: DE441 spans −13,200 to +17,191. Time spans are set per object and given in TDB; the planet table
  did not render for this survey. It has a REST API and CSV output.
- Gap seen everywhere: no program shows an uncertainty band (for ΔT or for the position) alongside a deep-past
  result.

### 2.3 Horizons and landscapes
- **Stellarium landscape types**: polygonal (an az/alt list, compatible with Cartes du Ciel), spherical, fisheye and
  old_style. A landscape can also set location, extinction coefficient and light pollution.
- **Tools the Stellarium guide points to for horizons**:
  - HeyWhatsThat has had a one-click Stellarium landscape download since 2020.
  - PeakFinder exports a polygonal horizon plus a black-and-white rendering, with a good peak gazetteer.
  - Andrew Smith's *Horizon* processes SRTM 1″ data; it is described as "a classic for archaeoastronomers".
  - Brian Doyle's *Skyliner* is a browser tool using AWS Terrain Tiles and ArcGIS imagery. It exports PNG, a 360°
    panorama and a Stellarium landscape, but has no astronomy overlays.
  - David Hoyle's *Panorama/OpenPanorama* handles SRTM and LiDAR.
  - Zotti's panoCam turns Google Earth views into KML files for building panoramas.
- **PanoPose** (2026, GitHub discussion #5103): aligns a 360° photo panorama using sun, moon, planet and star
  positions. It masks the sky automatically with a neural-network segmenter and exports a Stellarium landscape.
  Linux only.
- **Patat's DEM-horizon method** (used by Horizon): accurate to about 0.1° rms when the horizon is more than about
  10 km away; nearby steep terrain needs a field check.
- **Scenery3D**: loads a georeferenced OBJ model of a site. You can walk through it with shadows, and Zotti calls it
  the ideal way to look for alignments. A plain horizon polygon cannot represent features below the mathematical
  horizon, which is one reason for 3D.
- **Gap: no mainstream planetarium builds a horizon from a DEM itself.** Stellarium issue #1393 (open) asks for
  elevation data to drive rise and set times. Issue #4810 (closed) reports that observer elevation does not change
  horizon dip.
- **Imaging programs**: KStars Ekos and NINA use artificial horizons to limit the scheduler. A 2025–26 Cloudy Nights
  thread announced a NINA "Horizon Studio" plugin with webcam-assisted horizon mapping.

### 2.4 Archaeoastronomy aids (only Stellarium has a real toolkit)
- **ArchaeoLines** declination arcs:
  - equinox, solstices, cross-quarter days;
  - major and minor lunar standstills (two lines each, for lunar perigee and apogee parallax);
  - zenith and nadir passage;
  - current Sun, Moon and planet declinations, and the declination of the selected object.
- **ArchaeoLines extras**:
  - Bearings to two geographic targets, with distance shown since 26.3.
  - Two custom azimuth lines, two altitude lines and two declination lines, each with a label.
  - Its rising-azimuth formula ignores horizon altitude, refraction and lunar parallax; the guide says so plainly.
- **Observability plugin**: gives heliacal, acronychal and cosmical rise/set dates, but only from a user-chosen
  twilight Sun altitude. The guide says "more exact equations … will be implemented in future versions". Issue #3092
  (heliacal rise/set of Venus) is still open.
- **Object Visibility plugin** (26.3): a world map of where a chosen star or deep-sky object rises, rises well
  (5° by default), passes the zenith, or is circumpolar, for any epoch. It uses precession and proper motion.
  - The *Twilight limits* tab shows tropics, polar circles and twilight-limit latitudes for that epoch's obliquity.
  - The *Twilight map* tab shades day, night and twilight on the globe.
- **Calendars plugin**: about 45 algorithmic calendars:
  - Julian, Gregorian, Revised Julian, ISO, Roman, Olympiad, Egyptian, Armenian, Zoroastrian, Coptic, Ethiopic;
  - Islamic, Hebrew, Persian (arithmetic and astronomical), French Revolutionary (both), Byzantine (26.2), Icelandic;
  - Maya Long Count, Haab and Tzolkin (correlation configurable since 26.3), Aztec Xiuhpohualli and Tonalpohualli,
    Balinese Pawukon;
  - Chinese, Japanese, Korean, Vietnamese, Tibetan;
  - Old and new Hindu solar and lunar calendars, astronomical Hindu, Bahá'í.
  - The inex and tritos eclipse cycles can be used as time steps (26.2).
- **Time Navigator** (in Stellarium source, Nov 2026; release unconfirmed): steps time by solar day, sidereal day,
  synodic month, tropical year, saros and similar periods. It also jumps to rise, transit, set and twilight.
- **Sky cultures**:
  - A new data format arrived in 25.1, and the Sky Culture Maker plugin in 25.3.
  - Territory data and time periods for cultures were added in 26.2–26.3, and native names come with IPA and
    transliteration.
  - New cultures: Tahitian (25.2); Balinese, Indian nakshatras and Norse Edda (25.4); Chinese Yuan (26.2);
    Potawatomi (26.3).
  - Discussion #5222 proposes an API to show sky-culture territories on a map.
- **Specialist libraries (not planetaria)**:
  - *Swiss Ephemeris* `swe_heliacal_ut`, `swe_vis_limit_mag` and `swe_topo_arcus_visionis`, derived from Reijs'
    ARCHAEOCOSMO. Only valid for latitudes 60°S–60°N.
  - *arqastwb* (R): models twilight sky brightness to date heliacal events.
  - *skyscapeR* (R): HeyWhatsThat horizons, azimuth-to-declination with the real horizon (`az2dec`), maximum and
    minimum declination for a horizon, the "spatial equinox", `findTargets`, and Stellarium export.
  - *IMCCE*: a web calculator for Sirius's heliacal rising with arcus visionis as an input.
  - *Astro* (Elixir) and similar code: lunar crescent visibility (Yallop, Odeh, Schaefer).

### 2.5 Catalogues and data
- Gaia DR3 is now standard: Stellarium, Stellarium Web and Cartes du Ciel (news item 2024-02) all use it. Gaia DR4
  support is already requested for Stellarium (#5244).
- Stellarium 26.2 reads satellite data in CelesTrak CSV form, and 26.3 reads the Alpha-5 TLE format. The Planes
  plugin draws live ADS-B aircraft (26.2).
- Starry Night 8: a database of more than 36,000 objects, comet tracking, and an "Open Astronomy Log" standard.

### 2.6 Planning and logging
- SkyTools 4 is the benchmark for planners:
  - It models how visible each object is in each of your instruments, with a yearly preview.
  - The Nightly Planner suggests an ideal eyepiece, and the Real Time module has a "Best Now" ranking and guided
    sky tours.
  - It has a logbook with smart defaults. The latest update is 4.x.11.21 (June 2026).
- Deep-Sky Planner and AstroPlanner offer planning, logging with OAL import/export, and telescope control. These
  details were not re-checked this session.
- KStars has an Observation Planner, What's Interesting, Sky Calendar, Altitude vs Time and Conjunctions tools.

### 2.7 Telescope and camera control
- KStars/Ekos is the free full-stack option:
  - 3.7.8 (Aug 2025): live stacking.
  - 3.8.2 (Apr 2026): scheduler reliability and early automatic polar alignment.
  - 3.8.3 (Jun 2026): the Mount Modeler filters points by artificial horizon.
- TheSky Pro (10.5) has the TPoint, Cameras+, Domes and Satellites modules and runs on Windows, macOS and Linux,
  including ARM.
- Stellarium 26.3 adds a TCP transport for LX200 and an Oculars option. Its Telescope Control plugin covers ASCOM,
  INDI, LX200 and NexStar.

### 2.8 Scripting and automation
- **Stellarium**:
  - JS scripting, plus a Remote Control HTTP API with OpenAPI (Swagger) docs (26.3).
  - Remote Control also gained a "Scripts Generator" tab for building tours (discussion #5188).
  - 26.2 added an Equation of Time scripting command; 26.3 added dome mode for `moveToObject` and longer
    script limits.
- **Others**: Celestia has CELX (Lua); WWT has pywwt; Aladin has scripting and Virtual Observatory links; JPL
  Horizons has a REST API.

### 2.9 Education, tours and presentation
- WWT: tours you can author and share.
- Stellarium: narration (25.4), gamepad support and Bluetooth clicker support (26.2), dome output (fisheye and
  spheric mirror), and RemoteSync across instances.

### 2.10 Export, printing and sharing
- Cartes du Ciel and Guide are known for print-quality charts (not re-checked).
- Stellarium's screenshots carry no metadata: issue #4888 asks to write date, location and settings into the image,
  which is a reproducibility gap for publication.
- Starry Night's LiveSky cloud syncs and shares observing data.
- Sharing a full "scene" by link (date, place, horizon, overlays) is generally missing on desktop. Stellarium Web URL
  parameters were not confirmed this session.

### 2.11 Platform features
- **Dome output**: Stellarium, WWT and Celestia/SpaceEngine (unconfirmed for the last two); commercially, Digistar
  2026 (Cosm).
- **VR**: SpaceEngine and WWT (unconfirmed). Stellarium's Oculus plugin is old and minimally documented (2024).
- **Phone use of desktop Stellarium**: requested in #2226 (small screens, the PinePhone) and #3850 (Linux phones).
  Discussion #5141 (Sep 2026) asks for "an Android port with a simple UI", because the store app looks different.

---

## 3. What users ask for that few or no programs provide

| # | Wish | Who has it today | Source(s) |
|---|---|---|---|
| 1 | **Physical heliacal visibility** (Schaefer or arcus visionis model with extinction and sky brightness), not just "Sun at −X°" | No planetarium. Libraries only: Swiss Ephemeris (60°S–60°N), arqastwb (R), IMCCE (Sirius only) | Stellarium guide, Observability section ("more exact equations … future"); github.com/Stellarium/stellarium/issues/3092; Launchpad merge proposal (Marti-Vidal) inviting a Schaefer method; Schaefer essay on how ill-defined these dates are |
| 2 | **Real horizon from elevation data, built in**, driving rise/set times and azimuths (also for prayer times) | None built in; external services export to Stellarium | github.com/Stellarium/stellarium/issues/1393 (open); Stellarium guide landscape chapter |
| 3 | **Observer elevation changes horizon dip** and sunrise/sunset | Not Stellarium; only 3D simulators, coarsely | github.com/Stellarium/stellarium/issues/4810, #740, #1117, #1281 |
| 4 | **Easy custom horizon from the phone** (sweep the camera to trace the skyline, or survey points with a theodolite app) | Observer Pro (draw with camera), Dioptra, Theodolite; one CN member's prototype; a NINA web app for iPhone. SkySafari's CEO was reluctant to add numeric horizon import | Cloudy Nights threads 1005210 (feasibility of a horizon-mapping app), 795637 (NINA horizon via iPhone), 650833, 666397, 613218 (Starry Night custom horizon trouble) |
| 5 | **Horizon obstacles that overhang or reach the zenith** (trees, roofs) | Rare; the ObserverPro developer said it needs a redesign | Cloudy Nights thread 368142 (ObserverPro) |
| 6 | **Mask parts of the sky** (blocked areas) on the chart | Polygon horizons only | Cloudy Nights thread 777019 |
| 7 | **Visibility across the whole 26,000-year precession cycle** for a latitude ("precession extrema" lines) | Partly: Stellarium Object Visibility (one epoch at a time) | github.com/Stellarium/stellarium/issues/4185 (open) |
| 8 | **Better ΔT for prehistory**, consistent with Horizons, and clarity about why programs disagree | Nobody shows uncertainty; Stellarium asks for a Mesolithic model | Stellarium guide accuracy appendix; issue #4670; Starry Night vendor thread on 1446 BCE moon phases; Launchpad bug 575621 |
| 9 | **Augmented reality on a camera image** for desktop or laptop | Phone apps only | github.com/Stellarium/stellarium/issues/2699 |
| 10 | **Phone-friendly UI for the full-featured planetarium** | Stellarium Mobile is a separate, different product | issues #2226, #3850; discussion #5141 |
| 11 | **Occultation predictions** inside a general planetarium | Guide, Occult (specialist); not Stellarium | issue #4120 |
| 12 | **Lagrange points; tracking non-sidereal targets** | Few | issues #1111, #1154 |
| 13 | **Screenshot metadata** (time, location, settings) for reproducible figures | None found | issue #4888 |
| 14 | **AstroCalc positions in equatorial-of-date, ecliptic-of-date and clear horizontal coordinates** | Partial | issue #4892 |
| 15 | **Sky-culture territories on an interactive map** | Stellarium is building it | discussion #5222 |
| 16 | **Panorama alignment from celestial bodies** (sun, moon, stars) and automatic sky masking | PanoPose (Linux, 2026) only | discussion #5103 |
| 17 | **Satellite direction arrow; filtering by object type and magnitude; mosaic planning** | Mosaic camera in Stellarium 25.2; others partial | Launchpad questions 153812, 987360; issue #86 |
| 18 | **Lunar crescent first visibility** for lunar calendars (Babylonian, Islamic, Hebrew) with historical ΔT | Specialist tools only (Yallop/Odeh libraries, HMNAO tables) | Yallop NAO TN 69; USNO crescent FAQ; IAU paper on dating historical Arabic observations |

**Gaps nobody (or almost nobody) fills, ranked by relevance to an archaeoastronomer:**
1. A heliacal rising/setting predictor with a proper visibility model, inside a sky view. Today it means running a
   library (Swiss Ephemeris or arqastwb) next to a planetarium.
2. A horizon built automatically from a DEM for any tapped location, with declinations read off where the
   solstice or standstill lines cross that horizon. Today this takes skyscapeR or Horizon plus a Stellarium import.
3. Deep-time results that show their own uncertainty: a ΔT band and model-validity warnings, for example
   "VSOP87 outside −4000…+8000" or "nutation off beyond ±6000 yr".
4. Crescent-visibility predictions for historical lunar calendars.
5. Reproducible, shareable scenes: a link or metadata carrying time, ΔT model, location, horizon and overlays.
6. Phone-first archaeo tools. Every serious archaeo toolkit is desktop-only (Stellarium plugins) or code (R, C).

---

## 4. Sources

**Stellarium releases**
- 25.1: https://stellarium.org/release/2025/03/23/stellarium-25.1.html (also https://opencollective.com/stellarium/updates/stellarium-25-1)
- 25.2: https://stellarium.org/release/2025/06/22/stellarium-25.2.html
- 25.3: https://stellarium.org/release/2025/09/29/stellarium-25.3.html
- 25.4: https://stellarium.org/release/2025/12/29/stellarium-25.4.html
- 26.1: https://stellarium.org/release/2026/04/05/stellarium-26.1.html
- 26.2 notes: https://newreleases.io/project/github/Stellarium/stellarium/release/v26.2
- 26.3 notes: https://newreleases.io/project/github/Stellarium/stellarium/release/v26.3

**Stellarium source and user guide** (read from GitHub master, Dec 2026)
- Guide chapters: `guide/app_accuracy.tex`, `plg_archaeolines.tex`, `plg_atTheTelescope.tex` (Observability),
  `plg_interfaces.tex` (Object Visibility, Time Navigator, Remote Control), `ch_landscapes_gz.tex`
- Plugin list and calendars: https://github.com/Stellarium/stellarium/tree/master/plugins and `plugins/Calendars/src`
- Object Visibility PR: https://github.com/Stellarium/stellarium/pull/4933 (twilight tabs: #5041, #5047, #5081)

**Stellarium issues and discussions**
- Issues: https://github.com/Stellarium/stellarium/issues/1393, /4810, /4185, /4500, /3092, /4670, /2699, /2226,
  /3850, /4120, /1111, /1154, /4888, /4892, /76
- Discussions: https://github.com/Stellarium/stellarium/discussions/5141, /5222, /5103, /5188
- Launchpad heliacal merge: https://code.launchpad.net/~i-martividal/stellarium/Observability-newHeli/+merge/242650
- Launchpad Q&A wishes: https://answers.launchpad.net/stellarium/+question/153812 ; https://bugs.launchpad.net/stellarium/+bug/987360 ; https://bugs.launchpad.net/bugs/575621

**Other desktop programs**
- Cartes du Ciel:
  - https://www.ap-i.net/skychart/en/start
  - https://mac.softpedia.com/progChangelog/SkyChart-Changelog-18205.html
  - https://www.softpedia.com/progChangelog/Cartes-du-Ciel-Changelog-3386.html
- KStars:
  - https://knro.blogspot.com/2025/12/kstars-v380-is-released.html
  - https://planet.kde.org/jasem-mutlaq-2026-06-01-kstars-3-8-3-released/
  - https://kstars-docs.kde.org/en/user_manual/terrain.html
  - https://bugs.kde.org/show_bug.cgi?id=511373
- Starry Night:
  - https://starrynight.com/starry-night-8-comparison-chart.html
  - https://store.simulationcurriculum.com/products/starry-night-pro-plus-8
  - Archaeoastronomy accuracy thread: https://support.simulationcurriculum.com/hc/en-us/articles/231537447/comments/209633587
- TheSky: https://bisque.com/?p=2254 ; https://www.bisque.com/?p=351337
- SkyTools 4: https://skyhound.com/nightly_planner.html ; https://www.skyhound.com/st4v_rt.html ; https://mail.skyhound.com/stupdate4.html
- Guide 9: https://www.projectpluto.com/guide9.htm
- SpaceEngine 0.991: https://cogconnected.com/2025/11/spaceengine-just-received-its-version-0-991-update/ ; https://spaceengine.org/news/blog250915
- Celestia: https://github.com/CelestiaProject/Celestia/releases

**Web services**
- Stellarium Web Engine: https://github.com/Stellarium/stellarium-web-engine
- JPL Horizons: https://ssd.jpl.nasa.gov/horizons/time_spans.html ; https://ssd-api.jpl.nasa.gov/doc/horizons.html ; https://ssd.jpl.nasa.gov/doc/de440_de441.html
- Heavens-Above: https://www.heavens-above.com/
- timeanddate: https://www.timeanddate.com/astronomy/help.html
- in-the-sky.org: blocked by bot protection; not read

**Archaeoastronomy tools**
- Horizon (A. Smith) and the Patat method: https://arxiv.org/pdf/1107.1957 ; https://journal.equinoxpub.com/JSA/article/view/10641
- Skyliner: https://github.com/archaeoastronomyireland/skyliner
- skyscapeR: https://cran.r-universe.dev/skyscapeR/doc/manual.html
- arqastwb: https://rdrr.io/github/Susarro/arqastwb/f/README.md
- Swiss Ephemeris heliacal functions: https://www.astro.com/swisseph/swephprg.htm ; https://search.r-project.org/CRAN/refmans/swephR/html/Section6.html
- IMCCE Sirius calculator: https://promenade.imcce.fr/en/pages6/724.html
- Visibility-model terminology: https://www.academia.edu/45190753/How_visible_are_celestial_objects ; Schaefer essay https://terpconnect.umd.edu/~tlaloc/archastro/ae25.html
- Crescent visibility: https://www.staff.science.uu.nl/~gent0113/islam/islam_lunvis_method.htm ; https://aa.usno.navy.mil/faq/crescent ; https://hexdocs.pm/astro/Astro.Lunar.CrescentVisibility.html
- Rendering a HeyWhatsThat horizon in Stellarium: https://astro-geo-gis.com/rendering-the-heywhatsthat-com-horizon-in-stellarium

**Cloudy Nights** (search snippets only; the pages returned 403)
- topics 1005210, 795637, 650833, 666397, 613218, 368142, 777019, 641313, 859139, 1004199 (NINA Horizon Studio)
- e.g. https://www.cloudynights.com/forums/topic/1005210-feasibilityinterest-app-to-map-local-horizon-altaz-for-stellarium/
