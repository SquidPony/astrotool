# Deep-time audit references (fetched 2026-12-11)

Used by `DeepTimeAuditTests.cs`. Independent of the data the engine's corrections were fitted to. Scripts that made
them: `scripts/audit/` (run with `python -I`; ERFA in a throw-away venv, not in the repo).

| File | Source | How |
|---|---|---|
| `horizons-de441-audit.csv` | JPL Horizons (https://ssd.jpl.nasa.gov/api/horizons_file.api), DE441, 2026-12-11 | `fetch_audit.py` then `make_fixture.py`. 44 random TT instants, 4 in each era of the accuracy table (seed 20261211), none within 3 days of a fit or check instant of `scripts/data/fetch_de441_samples.py` (regenerated from its seeds) or of the older JPL tests. Geocentric observer tables, QUANTITIES 1,2 (astrometric ICRF RA/Dec; airless apparent RA/Dec of date), Sun 10, Moon 301, Mercury 199, Venus 299, barycentres 4–9; for the Moon also its geometric ICRF vector (au). 11 requests, one at a time. |
| `erfa-stars.csv` | pyerfa 2.0.1.5 (ERFA 2.0.1, BSD), from `AstroTool.Core/Data/stars.csv` values | `erfa_ref.py`: `eraStarpm` (J2000 → epoch, TDB JD from the Julian epoch year + 0.5), then `eraLtpb(epj)` (Vondrák et al. 2011 long-term precession with frame bias) to the mean equator and equinox of date. Capella, Vega, Polaris, Thuban, Sirius, Arcturus; 16 years −9000 … 9000. |
| `erfa-precession.csv` | pyerfa 2.0.1.5 | `erfa_ref.py`: `eraLtp`, `eraLtpb` matrices and `eraNut00a` / `eraNut00b` nutation (arcsec) at 22 epochs from −9998 to 9999. |
| `smh2016-deltat.csv` | Morrison, Stephenson, Hohenkerk & Zawilski, figshare 10.6084/m9.figshare.30111661 (Table-DT-lod4500yrs.2020.txt, md5 870b2d172deec7021a254c2aa57e0858) and 10.6084/m9.figshare.29920388 (Table-S15.2020.txt, md5 2c8057abfff88916738f76c8792ba97a), downloaded through the figshare API (HMNAO's own server answered 503) | `dt_ref.py`: 50 epochs; the table's ΔT and error where the epoch is a row, and the Table S15 cubic evaluated in Python inside −720 … 2019. Only these 50 values are stored, not the authors' files (figshare shows no licence for them). |

Pyerfa and numpy (2.5.5) were checked on OSV (api.osv.dev) before installing: no advisories for those versions.
