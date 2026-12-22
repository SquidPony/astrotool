"""Deep-time audit: independent ERFA (pyerfa) references. Usage: python -I erfa_ref.py <stars.csv> <out-dir>"""
import sys, os, math
import numpy as np
import erfa

stars_csv, out = sys.argv[1], sys.argv[2]
WANT = {24608: "Capella", 91262: "Vega", 11767: "Polaris", 68756: "Thuban", 32349: "Sirius", 69673: "Arcturus"}
YEARS = [-9000, -5000, -2999, -1999, -999, 1, 500, 1000, 2000, 3000, 3800, 4000, 4500, 5000, 6000, 9000]
rows = {}
for line in open(stars_csv, encoding="utf-8"):
    if line.startswith("#") or line.startswith("hip"):
        continue
    c = line.rstrip("\n").split(",")
    try:
        hip = int(c[0])
    except ValueError:
        continue
    if hip in WANT:
        rows[hip] = c
D2R = math.pi / 180
MAS = D2R / 3.6e6
star_lines = ["# ERFA (pyerfa %s, ERFA %s): eraStarpm from stars.csv J2000 values, then eraLtpb(epj) (Vondrak et al. 2011 precession with frame bias)" % (erfa.__version__, erfa.version.erfa_version),
              "# name,hip,year,epj,ra_j2000frame_deg,dec_j2000frame_deg,ra_mean_of_date_deg,dec_mean_of_date_deg"]
for hip, name in WANT.items():
    c = rows[hip]
    ra, dec, pmra, pmdec, plx = (float(x) for x in c[1:6])
    rv = float(c[14]) if c[14] else 0.0
    for y in YEARS:
        epj = y + 0.5
        jd2 = 2451545.0 + (epj - 2000.0) * 365.25
        r2, d2, *_ = erfa.starpm(ra * D2R, dec * D2R, pmra * MAS / math.cos(dec * D2R), pmdec * MAS, plx / 1000.0, rv,
                                 2451545.0, 0.0, jd2, 0.0)
        v = erfa.s2c(r2, d2)
        w = erfa.ltpb(epj) @ v
        rd, dd = erfa.c2s(w)
        star_lines.append(f"{name},{hip},{y},{epj},{math.degrees(erfa.anp(r2)):.10f},{math.degrees(d2):.10f},"
                          f"{math.degrees(erfa.anp(rd)):.10f},{math.degrees(dd):.10f}")
open(os.path.join(out, "erfa-stars.csv"), "w", newline="\n").write("\n".join(star_lines) + "\n")

prec_lines = ["# ERFA (pyerfa %s): eraLtp(epj) (no frame bias) and eraLtpb(epj) (with bias), row-major; nutation eraNut00a/eraNut00b (arcsec) at TT = J2000 + (epj-2000)*365.25 d" % erfa.__version__,
              "# epj,ltp00..ltp22,ltpb00..ltpb22,dpsi00a,deps00a,dpsi00b,deps00b"]
for epj in [-9998.0, -9500.0, -8000.0, -7000.0, -5000.0, -3000.0, -2000.0, -1000.0, 0.0, 500.0, 1000.0, 1500.0,
            2000.0, 2500.0, 3000.0, 4000.0, 5000.0, 6000.0, 7000.0, 8000.0, 9000.0, 9999.0]:
    jd = 2451545.0 + (epj - 2000.0) * 365.25
    a = erfa.nut00a(jd, 0.0)
    b = erfa.nut00b(jd, 0.0)
    m1 = erfa.ltp(epj).ravel()
    m2 = erfa.ltpb(epj).ravel()
    vals = [f"{epj}"] + [f"{x:.17g}" for x in m1] + [f"{x:.17g}" for x in m2] + \
           [f"{x / (D2R / 3600):.6f}" for x in (a[0], a[1], b[0], b[1])]
    prec_lines.append(",".join(vals))
open(os.path.join(out, "erfa-precession.csv"), "w", newline="\n").write("\n".join(prec_lines) + "\n")
print("ok")
