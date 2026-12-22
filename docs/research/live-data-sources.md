# Live online data sources for AstroTool (verified pass)

Verified on 2026-12-03 by anonymous HTTP GET from one Windows machine (curl, plus page fetches for terms). Replaces the
earlier from-memory draft (still in git history, commit dfb8b7a). Target use: free app, MAUI native `HttpClient` (CORS
irrelevant) with a WebView fallback where CORS is noted.

Legend. **OK** = endpoint answered with the expected data today. **Doc-only** = terms read from the vendor page but the
call itself did not complete from here. **UNVERIFIED** = could not confirm; treat as unknown. Timeouts (`000`) from this
network are not proof the service is down; retest from the target network. Latencies are single samples.

## Table

| Source | What it gives | Endpoint verified 2026-12-03 | Auth | Licence / terms | Limits / constraints | Verdict |
|---|---|---|---|---|---|---|
| CDS Sesame | name to coords, pm, parallax, SIMBAD/NED/VizieR | OK 2.6 s, `https://cds.unistra.fr/cgi-bin/nph-sesame/-oI/SNV?M31` (text; `-ox` for XML) | none | CDS acknowledgement requested; no CDS terms page could be fetched (UNVERIFIED wording) | CORS `*` | Use. Cache forever. |
| SIMBAD TAP | object details, IDs, bibliography | FAILED from here: every `simbad.cds.unistra.fr` and `simbad.u-strasbg.fr` URL returned a CDS "page unavailable" 404, incl. `/sim-tap/capabilities`. Sesame still returned SIMBAD data, so possibly a block/outage of my IP. UNVERIFIED. Documented form: `https://simbad.cds.unistra.fr/simbad/sim-tap/sync` (POST/GET `REQUEST=doQuery&LANG=ADQL&FORMAT=json&QUERY=`) | none | acknowledgement requested; UNVERIFIED | rate limit not confirmed (old doc claimed ~5/s; unconfirmed) | Plan to use; retest before coding. Sesame is the fallback for name lookup. |
| VizieR TAP | any catalogue (Hipparcos, Gaia mirror, NGC, historic) | FAILED: `tapvizier.cds.unistra.fr` timed out twice (21 s). UNVERIFIED | none | per-catalogue | unknown | Same as SIMBAD: retest. |
| CDS hips2fits | survey cut-out image | OK 1.5 s, 20 KB JPEG: `https://alasky.cds.unistra.fr/hips-image-services/hips2fits?hips=CDS/P/DSS2/color&width=400&height=400&fov=1.5&projection=TAN&coordsys=icrs&ra=83.82&dec=-5.39&format=jpg` | none | per-survey (`obs_copyright` in each HiPS `properties`); DSS historically non-commercial scholarly | CORS `*`; no published limit found | Use. Cache per field. |
| HiPS tiles / MOC server | survey list and tiles | `https://alasky.cds.unistra.fr/DSS/DSSColor/properties` OK (CORS `*`); `https://alasky.cds.unistra.fr/MocServer/query?ID=...&fmt=json` OK. Old doc's `aladin.cds.unistra.fr/hips/list` is now 404 | none | per-survey | CORS `*` | Use alasky host, not aladin `/hips/list`. Aladin Lite itself not checked. |
| ESA Gaia TAP | Gaia DR3 astrometry | OK 3.1 s, `https://gea.esac.esa.int/tap-server/tap/sync` with `REQUEST=doQuery&LANG=ADQL&FORMAT=json&QUERY=SELECT TOP 3 ... FROM gaiadr3.gaia_source` | none for sync | open, acknowledge ESA/Gaia/DPAC | no CORS header (use native client); anonymous row/quota limits not confirmed | Use via native client. |
| JPL Horizons API | ephemerides for any body incl. comets, moons, spacecraft, ancient epochs | OK but slow: 22.7 s for one Jupiter topocentric day with `CSV_FORMAT='YES'`, `https://ssd.jpl.nasa.gov/api/horizons.api`. JSON wrapper, table in `result` between `$$SOE`/`$$EOE` | none | NASA/JPL, no citation requirement stated in the doc | no numeric limit published; no CORS header. Dates before 1582-10-15 are Julian; for ancient dates use `TLIST_TYPE='JD'`, JD before ~3001 BC ambiguous with MJD (per doc). Max supported span not stated on doc page | Use for comets/minor bodies only; Astronomy Engine stays primary. Expect multi-second latency. |
| JPL SBDB | orbit and physical data | OK 1.1 s, `https://ssd-api.jpl.nasa.gov/sbdb.api?sstr=1P&phys-par=1` | none | NASA public | none published | Use. |
| JPL CAD (close approaches) | NEO flybys | OK 0.7 s, `https://ssd-api.jpl.nasa.gov/cad.api?dist-max=0.05&date-min=2026-12-03&limit=2` | none | NASA public | none published | Low value, trivial. |
| JPL sb_ident | small bodies in a field | Endpoint exists (returned a validation 400 for my malformed RA, so params are checked); a good call was NOT achieved. Docs say RA format is `hh-mm-ss`. UNVERIFIED end to end | none | NASA public | - | Low priority. |
| Minor Planet Center | comet elements, MPECs | `https://www.minorplanetcenter.net/iau/MPCORB/CometEls.txt` HTTP 200 (HEAD, CORS `*`). `https://data.minorplanetcenter.net/api/get-obscodes` returned 404 for my request, form not confirmed. MPC docs page 403 to fetchers | none | citation requested, wording UNVERIFIED | - | Skip; SBDB covers it. |
| NASA Exoplanet Archive TAP | confirmed planets/hosts | OK 4.5 s, `https://exoplanetarchive.ipac.caltech.edu/TAP/sync?query=select+top+3+pl_name,hostname,ra,dec+from+pscomppars&format=json` | none | acknowledgement requested | no CORS header | Use (download table once, refresh weekly). Low archaeoastronomy value. |
| CelesTrak GP | TLE/OMM satellites | OK 11 s, `https://celestrak.org/NORAD/elements/gp.php?CATNR=25544&FORMAT=json`, CORS `*` | none | free; separate usage policy page (not read) | Data updates every 2 h; since 2026-03-26 "one download per update" for all users, repeat returns HTTP 403; 50 errors (301/403/404) in 2 h gets IP firewalled. Stop on 403/404 | Use with strict cache >= 2 h and no retry loops. Low relevance to archaeoastronomy. |
| Space-Track | richer satellite data | homepage answers HTTP 200 (3.2 s); API not tested | account required | accept terms | - | Skip. |
| NOAA SWPC | Kp, OVATION aurora grid, alerts | OK, `https://services.swpc.noaa.gov/products/noaa-planetary-k-index.json` 4.5 s / 4 KB; `/json/ovation_aurora_latest.json` 13 s / 922 KB; CORS `*` | none | US government, public domain | no limit published; poll no faster than 5 min (my recommendation) | Use; cheap. Moderate relevance. |
| ALeRCE | ZTF transients | `https://api.alerce.online/ztf/v1/objects` answered HTTP 308 redirect; target not captured, so data NOT verified. UNVERIFIED | none | cite papers | - | Defer. |
| Fink | transients | `https://api.fink-portal.org/api/v1/objects` POST timed out (22 s). UNVERIFIED | none | cite | - | Defer. |
| Lasair, TNS | transients | not tested (need account/bot, owner action) | account | restrictive for TNS | - | Skip. |
| AAVSO VSX | variable stars | FAILED: `https://www.aavso.org/vsx/index.php?view=api.object&ident=Mira&format=json` returns 403 with a Cloudflare challenge page ("Just a moment") to non-browser clients | none, but bot-challenged | AAVSO data policy | unusable from native client | Use VizieR `B/vsx/vsx` instead (once VizieR verified). |
| IAU WGSN star names | official names | OK 1.4 s, 72 KB text: `https://www.pas.rochester.edu/~emamajek/WGSN/IAU-CSN.txt` | none | attribution | static file, no CORS | Bundle in app. |
| Open-Meteo | hourly cloud cover (low/mid/high), weather | Doc-only. Call timed out twice (22 s) from here; UNVERIFIED live. Terms page: free for "non-commercial purposes", CC-BY 4.0, under 10,000 calls/day, 5,000/hour, 600/minute, per-IP; no mention of astronomical seeing | no key for free tier (per docs, not confirmed on the terms page) | CC-BY 4.0, non-commercial only | commercial use needs paid plan | Good for cloud cover; no seeing data. Retest. |
| MET Norway Locationforecast 2.0 | cloud cover forecast | OK 15.9 s, `https://api.met.no/weatherapi/locationforecast/2.0/compact?lat=52&lon=-3.5`, CORS `*` | none; identifying User-Agent required by their policy (not re-read) | CC-BY 4.0 (from memory, UNVERIFIED) | slow sample; coordinates truncated to 4 decimals by policy (memory) | Good free alternative to Open-Meteo. |
| Open Topo Data (public) | elevation for horizon profile | OK 1.6 s: `https://api.opentopodata.org/v1/srtm30m?locations=52,-3.5\|52.01,-3.5` returned 415 m and 376 m. Datasets include srtm30m, srtm90m, eudem25m, aster30m, mapzen, ned10m | none | public-instance terms not stated; per-dataset terms apply | 100 locations/request, 1 call/s, 1,000 calls/day; SRTM only 60N to 60S (no Scotland north of 60, Iceland, Scandinavia) | Usable for a handful of sites (one horizon is ~360 points = 4 calls). Not for bulk. |
| Open-Elevation | elevation | OK 1.8 s, `https://api.open-elevation.com/api/v1/lookup?locations=52,-3.5` gave 401 m, CORS `*` | none | SRTM-derived | single volunteer host, limits undocumented | Backup only; disagrees with Open Topo Data at the same point (401 vs 415 m), both ~30-90 m grid. |
| AWS Terrain Tiles (Terrarium) | global DEM as PNG tiles, zoom 0-15 | OK 2.6 s tile fetch: `https://s3.amazonaws.com/elevation-tiles-prod/terrarium/10/510/340.png`; elevation = R*256 + G + B/256 - 32768 | none | AWS Open Data / Mapzen sources (SRTM, ETOPO1, others per region); attribution per docs, UNVERIFIED wording | static S3, no stated limit | Best for the horizon computation: cacheable tiles, ray-march in app, offline-capable per site. Resolution varies by region (about 30 m at z13-14 in good areas). |
| Copernicus DEM GLO-30 (AWS) | 30 m global DEM COG | OK (HEAD 200, 30 s): `https://copernicus-dem-30m.s3.amazonaws.com/Copernicus_DSM_COG_10_N52_00_W004_00_DEM/Copernicus_DSM_COG_10_N52_00_W004_00_DEM.tif` | none | free incl. commercial with attribution (memory) | COG tiles ~tens of MB each, use HTTP range reads | Candidate for offline site packs; verify. |
| HeyWhatsThat | horizon profile service | Homepage 200 only. No documented public API confirmed. UNVERIFIED | - | - | - | Do not depend on it. |
| USNO ΔT (monthly) | measured ΔT 1973 onward | OK 5.4 s, `https://maia.usno.navy.mil/ser7/deltat.data` (rows `year month day ΔT`, e.g. 1973-12-01 = 44.39 s). `deltat.preds` timed out (25 s) | none | US government | static file | Bundle snapshot; refresh yearly. |
| IERS EOP (finals2000A) | UT1-UTC, polar motion (ΔT modern, predictions) | OK 19 s, `https://datacenter.iers.org/products/eop/rapid/standard/finals2000A.all`. Old doc path `.../data/latestVersion/finals2000A.all` is 404. Paris Obs C04 `https://hpiers.obspm.fr/iers/eop/eopc04/eopc04.1962-now` OK (1.7 s) | none | open | large file; no CORS | Needed only for sub-second modern accuracy; not for archaeoastronomy. |
| Espenak-Meeus ΔT polynomials | ΔT for -1999 to +3000 | Page OK (`https://eclipse.gsfc.nasa.gov/SEhelp/deltatpoly2004.html`); not an endpoint, formulas to implement locally | none | no licence stated on page | piecewise polynomials, 2005-era fit | Implement in Core; key historical ΔT source. |
| Stephenson, Morrison and Hohenkerk 2016 ΔT (spline) | ΔT -720 to 2015 plus long-term parabola | NOT FETCHED; recalled from the literature (Proc. R. Soc. A 472:20160404). UNVERIFIED | none | published paper | formulas/tables to bundle | Recommended preferred model for ancient dates; confirm coefficients from the paper. |
| Pleiades gazetteer | ancient places dumps | OK, `https://pleiades.stoa.org/downloads` HTTP 200 (30 KB page) | none | CC-BY (memory, UNVERIFIED) | static dumps | Optional site picker. |

## Corrections to the old draft

- `aladin.cds.unistra.fr/hips/list` is dead (404); use the MocServer on `alasky.cds.unistra.fr`.
- IERS `latestVersion/finals2000A.all` path 404s; use `datacenter.iers.org/products/eop/rapid/standard/`.
- CelesTrak policy is stricter than "once per ~2 h" in the old text: one download per update, repeats get 403.
- AAVSO API is behind a Cloudflare challenge for non-browser clients.
- Horizons latency is ~20 s, not 0.5-5 s, at least for this sample.
- Open Topo Data limits are 100 locations, 1 call/s, 1,000 calls/day; coverage stops at 60N for SRTM.
- No source found offering astronomical seeing; Open-Meteo and MET Norway give cloud cover only.

## Recommended integration order

1. Horizon profile from DEM, computed in-app from AWS Terrarium tiles (primary, cacheable per site) with Open Topo Data as a small-scale cross-check. Highest archaeoastronomy value; high-latitude sites need a non-SRTM source (Terrarium covers them with other DEMs, check per site).
2. Historical ΔT inside Core (Espenak-Meeus now; Stephenson-Morrison-Hohenkerk 2016 after verifying coefficients); bundle USNO monthly ΔT for 1973+. No network.
3. Sesame name lookup, then hips2fits imagery (both verified, CORS-open, fast). Then retest SIMBAD/VizieR TAP from the target network before building the details panel.
4. Gaia TAP for faint stars with proper-motion propagation; SBDB/Horizons for comets; Exoplanet table.
5. Cloud cover (Open-Meteo or MET Norway), SWPC aurora, CelesTrak (strict cache). Skip transient brokers, TNS, Space-Track, AAVSO web API for now.

## Not verified here (retest list)

SIMBAD TAP, VizieR TAP, ALeRCE (308 target), Fink, Open-Meteo live call, MPC REST API, sb_ident with correct params, HeyWhatsThat API, Stephenson 2016 coefficients, and all licence wording not quoted above.
