# Live online astronomy data sources for AstroTool

Status: desk research written from the author's prior knowledge of each service's public docs. No live endpoint was
called and no pages were fetched in this pass. Rate limits and licence wording below are the commonly documented
values and MUST be re-checked against the linked pages before shipping. Items marked (verify) are least certain.

Design assumptions: phone client (Android + Windows), HttpClient from Blazor/MAUI, JSON or small FITS/JPEG responses,
on-demand queries, local cache (SQLite or file cache) keyed by query + date. All services below are HTTPS and allow
anonymous use unless stated. CORS is irrelevant for MAUI native HttpClient, but matters if code runs in the WebView JS.

## Summary table

| Source | Offers | Style | Auth | Offline cache | Phone fit |
|---|---|---|---|---|---|
| CDS Sesame | name -> coords | REST text/XML/JSON | none | forever | excellent |
| CDS SIMBAD TAP | object details, IDs, bibliography, types | TAP/ADQL, JSON/CSV/VOTable | none | long | excellent |
| CDS VizieR TAP | any published catalogue (Hipparcos, Gaia, NGC, Abell, ...) | TAP/ADQL | none | long | good |
| CDS hips2fits | cut-out survey image of any field | REST -> JPEG/PNG/FITS | none | per field | excellent |
| CDS HiPS tiles (aladin.cds.unistra.fr/hips) | pan/zoom real survey sky | tile HTTP (Norder/Npix) | none | tiles cache well | good |
| ESA Gaia archive TAP | Gaia DR3 stars/astrometry, spectra | TAP/ADQL | none (login optional) | long | good |
| JPL Horizons API | ephemerides of any body incl. moons, comets | REST JSON | none | per query | excellent |
| JPL SBDB + SBDB Query + CAD | orbits, physical data, close approaches | REST JSON | none | long | excellent |
| JPL SB Identification (sb_ident) | which small bodies are in a field | REST JSON | none | short | good |
| Minor Planet Center | comet/NEO orbits, MPECs, observations | files/REST | none | medium | ok |
| NASA Exoplanet Archive | confirmed exoplanets, host stars | TAP/ADQL + legacy API | none | long | excellent |
| CelesTrak | TLE/OMM for ISS, Starlink, etc. | REST JSON/TLE | none | hours | excellent |
| NOAA SWPC | Kp, aurora oval, solar wind, alerts | static JSON | none | minutes | excellent |
| ALeRCE / Lasair / Fink | ZTF (and Rubin) transient alerts | REST/GraphQL-ish | none to free token | minutes | good |
| TNS | official supernova/transient names | REST | account + bot key | hours | restricted |
| AAVSO (VSX, LCGv2, WebObs) | variable star data, light curves | REST/VOTable/CSV | none for VSX | days | good |
| IAU WGSN | official star proper names | single JSON/CSV file | none | bundle in app | trivial |
| Stellarium-data / OpenNGC / HYG | offline catalogues | files | none | bundle | n/a |
| NASA APOD / SkyView / ADS | image of day / more surveys / bibliography | REST | free key | daily | low value / ADS needs key |

## 1. CDS (Strasbourg)

Docs: https://cds.unistra.fr/ , https://cds.unistra.fr/cgi-bin/Sesame , https://simbad.cds.unistra.fr/guide/sim-url.htx ,
https://simbad.cds.unistra.fr/simbad/sim-tap , https://tapvizier.cds.unistra.fr/TAPVizieR/tap , https://alasky.cds.unistra.fr/hips-image-services/hips2fits ,
https://aladin.cds.unistra.fr/hips/ , https://aladin.cds.unistra.fr/hips/list

**Sesame** `https://cds.unistra.fr/cgi-bin/nph-sesame/-oI/SNV?M31` (SIMBAD/NED/VizieR). Feature: type any name in the
search box (including "NGC 3372", "Sh2-132", "HD 1234", "Alnitak") and get coordinates, pm, parallax. Tiny. Cache indefinitely.

**SIMBAD TAP** `https://simbad.cds.unistra.fr/simbad/sim-tap/sync?request=doQuery&lang=adql&format=json&query=...`.
Feature: in the tap-for-details panel, a "More from SIMBAD" section: all identifiers (basic + ident tables), object type,
spectral type, radial velocity, parallax, distance, flux in many bands, bibliography counts, and "objects within X arcmin"
via cone queries (`CONTAINS(POINT(...),CIRCLE(...))=1`). Anonymous. Documented soft limit ~5-6 queries/s per IP; heavy
abuse gets IP-blocked. Sync results capped by TOP; use TOP 100. Latency typically 0.3-2 s. Data: open scientific data;
CDS asks for acknowledgement ("This research has made use of the SIMBAD database, CDS, Strasbourg, France", cite Wenger+2000)
- put in an About screen. No NC/SA restriction on facts; VizieR individual catalogues may carry their own terms (rare).

**VizieR TAP** same ADQL pattern, tables named like `"I/311/hip2"`, `"I/355/gaiadr3"`, `"VII/118/ngc2000"`. Feature: "pick any
catalogue" advanced query, e.g. Abell clusters, Strasbourg-ESO planetary nebulae, Hipparcos-based lists, Sharpless HII,
Barnard dark nebulae (VII/220A), Washburn/other historical catalogues; for archaeoastronomy, historical-star catalogues
(e.g. Ptolemy-Almagest-type or Ulugh Beg-era lists where present in VizieR) are searchable by cone. Same politeness as SIMBAD.
Cache long.

**hips2fits** `https://alasky.cds.unistra.fr/hips-image-services/hips2fits?hips=CDS/P/DSS2/color&width=800&height=800&fov=1.5&projection=TAN&coordsys=icrs&ra=83.82&dec=-5.39&format=jpg`
Feature: tap any object -> "Real sky photo" showing DSS2 / PanSTARRS DR1 color (`CDS/P/PanSTARRS/DR1/color-z-zg-g`) /
2MASS color (`CDS/P/2MASS/color`) / Gaia DR3 density / Planck / GALEX / WISE / H-alpha (`CDS/P/Finkbeiner`) / Fermi, with
an overlay of the app's own star/ object labels aligned by TAN projection. Also allows an AR "compare sky vs. survey" slider.
Returns a JPEG tens-hundreds of KB, ~0.5-3 s. Anonymous; no hard published limit but CDS asks for reasonable use (verify; avoid
bulk loops). Cache by (hips, ra, dec, fov, size). Survey licences differ per HiPS (see the `obs_copyright`/`obs_ack` in
each HiPS `properties` file); DSS is for non-commercial scholarly reuse historically (STScI/ROE terms) - flag if the app
is ever commercial. PanSTARRS and 2MASS are generally open with acknowledgement.

**HiPS tiles** `{hips_base}/Norder{n}/Dir{d}/Npix{p}.jpg`. Feature: a pannable survey layer under the star map
(like Aladin Lite / Stellarium Web). Implementation effort: either embed Aladin Lite (https://aladin.cds.unistra.fr/AladinLite/ ,
JS library, BSD-ish licence (verify), runs in the Blazor WebView) - lowest effort - or write a tile renderer. Tiles are
~20-60 KB each; cache aggressively on disk; user can pre-download a region ("download my observing site's sky at order 5").

## 2. ESA Gaia archive

https://gea.esac.esa.int/archive/ , TAP: `https://gea.esac.esa.int/tap-server/tap/sync` (ADQL, `gaiadr3.gaia_source`).
Anonymous queries are allowed (sync; limited to ~2000 rows? async for more; anonymous quotas exist - verify), results as JSON/CSV/VOTable.
Feature: "faint stars in this field" beyond the 10k Hipparcos set - cone search of Gaia DR3 down to G~15 around the view
centre, with proper motions that allow showing star positions at any epoch (very relevant to archaeoastronomy: where was
this star in 3000 BCE) using pm + parallax + RV. Also Gaia DR3 distances (Bailer-Jones, `external.gaiaedr3_distance`).
Licence: ESA/Gaia open; acknowledge "ESA/Gaia/DPAC". Suitability: use TOP N and magnitude cut; ~0.5-5 s. Cache by tile.
Note CDS VizieR mirrors Gaia (`I/355/gaiadr3`) with the same ADQL - simpler to use one TAP client for both.

## 3. JPL Solar System Dynamics APIs

Docs: https://ssd-api.jpl.nasa.gov/doc/horizons.html , https://ssd-api.jpl.nasa.gov/doc/sbdb.html ,
https://ssd-api.jpl.nasa.gov/doc/sbdb_query.html , https://ssd-api.jpl.nasa.gov/doc/cad.html , https://ssd-api.jpl.nasa.gov/doc/sb_ident.html

**Horizons** `https://ssd.jpl.nasa.gov/api/horizons.api?format=json&COMMAND='599'&OBJ_DATA='NO'&MAKE_EPHEM='YES'&EPHEM_TYPE='OBSERVER'&CENTER='coord@399'&SITE_COORD='lon,lat,alt_km'&START_TIME=...&STOP_TIME=...&STEP_SIZE=...&QUANTITIES='1,4,9,20'`
Feature: any body in the solar system with topocentric RA/Dec, Az/El, magnitude, phase, distance, light-time,
including ~460 natural satellites (IDs like 501-5xx, 6xx...), comets (e.g. `COMMAND='DES=C/2023 A3;'`), asteroids, spacecraft
(Voyager, JWST, Europa Clipper etc.). Also historical epochs far outside the built-in engine's range (DE441 covers
roughly -13200 to +17191), valid for archaeoastronomy - but the app already uses Astronomy Engine verified against Horizons;
Horizons adds comets/minor moons/spacecraft. Anonymous, no key. Policy: not published numeric limit; requests are served
one-at-a-time per client, avoid parallel hammering (HTTP 503 if busy); large queries slow. Response is a JSON wrapper
with the text table in `result` (must parse the text between `$$SOE` and `$$EOE`); use `CSV_FORMAT='YES'` to ease parsing.
Latency 0.5-5 s. Public domain (NASA/JPL); credit JPL. Cache by (command, site, window).

**SBDB** `https://ssd-api.jpl.nasa.gov/sbdb.api?sstr=Halley&phys-par=1&full-prec=1` - orbit elements, physical params,
discovery circumstances. **SBDB Query** `sbdb_query.api` - lists (e.g. all comets with q<1 AU, bright NEOs). **CAD** - close approaches
(upcoming near-Earth passes). Feature: "Comets visible now" list and a details panel for any asteroid/comet. Fast, small JSON.
**sb_ident** `https://ssd-api.jpl.nasa.gov/sb_ident.api?mpc-obs=...`/ Horizons-based "what is in this field" (the web tool
"SB Identification" at https://ssd.jpl.nasa.gov/tools/sbwobs.html - API form: verify). Feature: tap a point on the sky -> list of
minor planets passing through at that date. Good for "what is that dot" and for historical-time queries.
Anonymous; same polite-use policy. Public domain.

## 4. Minor Planet Center

https://www.minorplanetcenter.net/ , https://www.minorplanetcenter.net/iau/MPEph/MPEph.html , data export
https://minorplanetcenter.net/data , web service docs https://minorplanetcenter.net/mpcops/documentation/
Offers: comet orbit file (`CometEls.txt`), NEO confirmation page, MPECs (circulars), observatory codes, a newer REST API
(`https://data.minorplanetcenter.net/api/...`, e.g. `get-obscodes`, `orbits`; verify). Anonymous; polite use. Data open with
citation requested. Compared to JPL, MPC mainly adds "latest unconfirmed/fresh discoveries" and MPEC alerts. Value for this app is
moderate: JPL SBDB covers nearly all of it with a cleaner JSON API. Use MPC only for the daily comet elements file
(single ~100 KB text, cache a day) as a fallback.

## 5. NASA Exoplanet Archive

Docs: https://exoplanetarchive.ipac.caltech.edu/docs/TAP/usingTAP.html , API https://exoplanetarchive.ipac.caltech.edu/docs/program_interfaces.html
`https://exoplanetarchive.ipac.caltech.edu/TAP/sync?query=select+pl_name,hostname,ra,dec,sy_dist,pl_orbper+from+pscomppars&format=json`
Feature: tap a star -> "Hosts N confirmed planets" with a table (period, mass, radius, discovery method/year, equilibrium T).
Also an overlay mode "show all exoplanet host stars in view" (about 4,000+ hosts; whole `pscomppars` ~ 1-3 MB JSON - download once,
refresh weekly, so it is effectively an offline dataset). Anonymous, no stated hard limit; asks for reasonable use; table updated weekly
(verify). Data open; requests acknowledgement ("This research has made use of the NASA Exoplanet Archive, ...").

## 6. CelesTrak

https://celestrak.org/NORAD/documentation/gp-data-formats.php , `https://celestrak.org/NORAD/elements/gp.php?CATNR=25544&FORMAT=json` (also GROUP=stations, starlink, visual, active).
Feature: ISS / Tiangong / bright satellites / Starlink trains passes over the user's GPS site, shown in the sky view and AR
(compute positions on-device with SGP4 - e.g. the Satellite.NET / SGP4 NuGet packages - verify licence; or port from the open
sgp4 reference). The `visual` group (~100-200 objects) is the best start: ~50 KB. Anonymous. Policy: data updates a few times a day;
CelesTrak asks clients to NOT fetch same data more than once per ~2 hours (HTTP 403 for abusers) - so cache for >=2 h. Free
use; elements originate with US Space Force (18 SDS) public data; CelesTrak SOCRATES etc. separate. Offline: TLEs degrade over days
(accuracy ~km/day), so offline use of a week-old file is acceptable for rough passes. Space-Track.org has richer data but needs an
account (owner must create) - not necessary.

## 7. NOAA SWPC

https://services.swpc.noaa.gov/ ; docs https://www.swpc.noaa.gov/content/data-access
Examples: `/products/noaa-planetary-k-index.json`, `/json/ovation_aurora_latest.json` (aurora probability grid, ~700 KB),
`/products/solar-wind/plasma-1-day.json`, `/products/alerts.json`, `/text/3-day-forecast.txt`, `/json/goes/primary/xrays-1-day.json`.
Feature: "Aurora tonight" tile - Kp now + 3-day forecast and aurora probability at the user's lat/lon (sample the OVATION grid),
alerts push as banner. Anonymous, no key. No hard limit; products refresh each 1-5 min; poll no faster than 5 min.
US-government public domain. Cache minutes. Trivial effort, high delight, moderate relevance for a PhD astronomer (aurora
folklore/archaeology relevance low).

## 8. Transient alert brokers

- ALeRCE https://alerce.science , API https://api.alerce.online/ztf/v1/objects (REST, docs at https://alerce.readthedocs.io/). Anonymous
  read of the ZTF object/light-curve/classification endpoints (python client `alerce`; REST works from C#). Also Rubin/LSST support
  is being added (verify current state). Feature: "New supernovae/transients in this field" with light curves (g/r) and a
  classifier probability. Terms: open data; cite ALeRCE papers (Forster+2021). Rate limits not stated (be gentle).
- Lasair https://lasair-ztf.lsst.ac.uk , https://lasair-lsst.lsst.ac.uk (verify) - REST API needs a free account token. Owner
  would need to create an account. Cone search and saved filters. ZTF and Rubin streams.
- Fink https://fink-portal.org , API https://api.fink-portal.org (e.g. `/api/v1/objects`, `/api/v1/conesearch`) - anonymous for many
  endpoints; Rubin stream support in progress (verify). Open; cite Moller+2021.
- Rubin Observatory (LSST) data policy: alerts are world-public; Data Preview releases need an RSP account (not needed for brokers).
  https://rubinobservatory.org/ . Alert volumes are huge; only per-field queries are phone-suitable.
Suitability: JSON, small per object, latency 0.5-3 s. Offline: stale quickly (hours), cache but label as "as of".
Value: nice for "what's new", lower for archaeoastronomy. Medium effort because of schema differences; pick ONE broker (ALeRCE or Fink).

## 9. TNS (Transient Name Server)

https://www.wis-tns.org/ , API https://www.wis-tns.org/content/tns-getting-started . Requires a registered account and a bot
(API key) with a unique user-agent, and enforces rate limits (documented as low, e.g. ~ 10 req/min for search - verify) and terms
of use that restrict redistribution and require crediting. The OWNER must create the account/bot and accept the TNS terms - the building
agent must not. Skip in v1; ALeRCE/Fink expose TNS cross-match names anyway. Public-listing RSS/CSV daily files exist (verify
whether anonymous download is permitted; bulk CSVs have required a bot too).

## 10. AAVSO

https://www.aavso.org/ , VSX https://www.aavso.org/vsx/ (API: `https://www.aavso.org/vsx/index.php?view=api.object&ident=Mira&format=json`),
VSP charts https://www.aavso.org/apps/vsp/api/chart/?star=...&fov=...&maglimit=...&format=json (comparison-star charts, anonymous),
light curve data via LCGv2 https://www.aavso.org/lcg and the WebObs download (bulk requires login for some endpoints - verify).
Feature: variable-star section: type, period, range, epoch and "predicted brightness now" (Mira/eclipsing maxima),
comparison-star chart, observation light curve. Anonymous for VSX/VSP; polite use. Data licence: AAVSO data is freely usable for
research; asks acknowledgement and has an observation-data usage policy (non-commercial/research - flag; verify). The VSX catalogue
(>10M entries) is also on VizieR (`B/vsx/vsx`) via TAP - an alternative that avoids AAVSO's terms.

## 11. IAU WGSN star names

https://www.iau.org/public/themes/naming_stars/ , catalogue https://www.pas.rochester.edu/~emamajek/WGSN/IAU-CSN.txt (single text file,
~450 names with Bayer/HD/HIP IDs). Feature: official names displayed on the sky + provenance. Static file: bundle in the app, refresh
via sideload occasionally. Free to use with attribution; no API. Effort: ~1 hour, high consistency value (and cultural/historical names
complement is more important for archaeoastronomy - see "cultural star names" below).

## 12. Others found / worth considering

- **Cultural/historical star-name and constellation data**: Stellarium's skyculture repo (https://github.com/Stellarium/stellarium-skycultures ;
  licences are per-culture, mostly CC-BY-SA or GPL - share-alike risk: check before bundling) - relevant to the user.
- **Pleiades gazetteer / Pelagios** (ancient places) https://pleiades.stoa.org/ (CC-BY) and the **Digital Atlas of the Roman Empire** - not astronomy,
  but pairing a site (lat/lon) with horizon azimuth/rise events is the archaeoastronomy core; Pleiades offers JSON dumps for offline
  use. Open Topo Data / SRTM (https://www.opentopodata.org/ , https://api.open-elevation.com) enable a horizon-profile from DEM along azimuths
  (free, anonymous, public instances rate-limited ~1 req/s, 100 points per request) - high value for archaeoastronomy (true horizon altitude).
  Copernicus DEM/SRTM are open (attribute).
- **NASA SkyView** https://skyview.gsfc.nasa.gov/ - image cutouts across hundreds of surveys, but slow and not tile-based; hips2fits is better.
- **NASA Eyes / APOD API** https://api.nasa.gov/ - needs a free key (DEMO_KEY is rate-limited ~30/h) ; low value for an expert.
- **SAO/NASA ADS** https://ui.adsabs.harvard.edu/ - API needs a free token tied to a user account (owner must register); would enable
  "papers about this object" (SIMBAD already offers bibcodes, linking via ADS URL without API is enough).
- **NASA JPL Eclipse / NASA GSFC eclipse catalogs** (Espenak) https://eclipse.gsfc.nasa.gov/ - static pages; the engine already computes eclipses.
- **Astrometry.net / Aladin "plate solve"** - upload-based, needs API key from account; skip.
- **Open Exoplanet Catalogue, Open Supernova Catalog (OSC archived)** - OSC no longer actively updated; avoid.
- **MPC / IAU "Comet and meteor" feeds**: IMO meteor shower calendar https://www.imo.net/resources/calendar/ (static, no API; bundle yearly).
- **Weather for observing**: Open-Meteo https://open-meteo.com (free, no key, CC-BY 4.0, non-commercial free tier up to 10k calls/day) gives cloud cover
  hourly - practical "is it clear tonight" and also for the AR view; Met.no (api.met.no, needs identifying User-Agent, CC-BY 4.0) alternative.
  Also light pollution: Light Pollution Atlas data (David Lorenz, https://djlorenz.github.io/astronomy/lp2022/) via file tiles - heavy, optional.
- **Eclipse/occultation**: IOTA/ Occult Watcher - not an API; skip.

## Cross-cutting engineering notes

- Create one `OnlineDataClient` layer: typed clients per service, shared `HttpClient` (named, with `User-Agent: AstroTool/<ver>`),
  Polly-style retry with backoff, per-host throttling (SIMBAD <= 5/s, Horizons serial), a disk cache (SQLite table: key, payload,
  fetched_at, ttl) and a "stale-while-revalidate" policy so the UI always renders something offline and says "as of <time>".
- TTL suggestions: Sesame/SIMBAD/VizieR 30 d; Gaia cone 90 d; hips2fits 30 d (and user "pin for offline"); Horizons 7 d for past ranges, 1 d for
  future; SBDB 1 d; CelesTrak 2-12 h; SWPC 5 min; alerts 15 min; Exoplanet archive 7 d.
- Permissions: Android `INTERNET` and `ACCESS_NETWORK_STATE`; a Settings toggle "Allow online lookups" (default ON? owner decision;
  privacy: queries leak the object coordinates and approximate location - never send user GPS to third parties except where required,
  e.g. Horizons topocentric `SITE_COORD` and SWPC/weather lat-lon; keep to rounded coordinates; document in privacy note).
- ADQL injection: always parameterise/escape user-typed names (escape single quotes) when building queries.
- Attribution screen: SIMBAD/VizieR/Aladin (CDS), Gaia (ESA/DPAC), JPL, NASA Exoplanet Archive, CelesTrak, NOAA, each survey's acknowledgement string.
- App-store/commercial: nothing above is strictly share-alike; non-commercial flags: DSS (STScI/ROE) imagery, AAVSO data policy, Open-Meteo free tier,
  Stellarium skycultures (CC-BY-SA - share-alike). Re-check if the app is ever sold.
- Prefer TAP via VizieR/SIMBAD for most things so ONE ADQL client covers SIMBAD, VizieR, Gaia, Exoplanet Archive (all VO TAP, `format=json`
  or `votable`; the Exoplanet Archive and CDS both support `format=json`; Gaia supports `json`).
- Rubin/LSST: first science alerts started streaming in 2026 per project plans (verify current status); brokers will be the way in - avoid direct Kafka.

## Ranked shortlist (value for an archaeoastronomer / effort)

1. **SIMBAD TAP + Sesame** (effort S): object search by any name, rich "full details" panel (IDs, type, pm, parallax, RV, magnitudes, bibliography).
   Immediately fills the tap-for-details requirement beyond the bundled catalogues. No account.
2. **hips2fits real-sky imagery** (effort S, or M with an Aladin Lite layer): tap any object/field -> DSS2 / PanSTARRS / 2MASS / H-alpha cutout
   with overlays. Biggest visible "wow" with little code. No account. Check per-survey acknowledgement text.
3. **JPL Horizons + SBDB** (effort M): comets, minor moons, asteroids, spacecraft, and out-of-range epochs; "comets now" list. No account. Text parsing is the
   main cost (use CSV mode). 
4. **Gaia DR3 via CDS VizieR/ESA TAP with proper-motion time travel** (effort M): faint stars in field and star positions at any epoch (precession + pm + RV) -
   directly useful for archaeoastronomy (heliacal risings in 3000 BCE...). Needs an epoch propagation routine (rigorous ICRS space motion). No account.
5. **Horizon profile from DEM (Open-Topo-Data / Copernicus/SRTM) for site-based rise/set azimuths** (effort M): outside the original brief but the single
   most archaeoastronomy-relevant "online data" add: true horizon altitude for solstice/lunar standstill alignments. No account (public instance rate-limits;
   consider bundling tiles for chosen sites).
6. **CelesTrak + on-device SGP4** (effort M): ISS/bright satellite passes in the sky view and AR. No account; cache 2 h minimum.
7. **NASA Exoplanet Archive (cached table)** (effort S): host-star overlay and planet panel. No account.
8. **NOAA SWPC aurora/Kp** (effort S) and **ALeRCE/Fink transients** (effort M): nice-to-have; do after the above. AAVSO VSX via VizieR also cheap.

## Items needing the OWNER (agent must not do these)

- TNS: create account + bot, accept TNS terms (skip for now).
- Lasair: free account + API token (use ALeRCE/Fink instead to avoid).
- SAO/NASA ADS API token, NASA api.nasa.gov key (APOD) - personal accounts/keys; probably unnecessary.
- Space-Track.org (satellites, richer than CelesTrak): account + terms; unnecessary.
- Decide privacy stance (outbound lookups reveal field/location) and whether the app may ever be commercial (DSS, AAVSO, Open-Meteo, CC-BY-SA caveats).
- Review each HiPS survey's licence/acknowledgement string before shipping imagery; confirm CDS usage level if the app will have many users
  (consider emailing CDS: cds-question@unistra.fr to avoid IP throttling at scale).
- Verification pass: have the building agent call each endpoint once (anonymous GET) and record real latency/size/limits back into this file.
