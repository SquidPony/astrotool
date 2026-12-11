"""Give binary stars in AstroTool.Core/Data/stars.csv a long-term proper motion in place of Hipparcos's three-year one.

Usage: python -I -X utf8 scripts/data/apply_binary_motions.py <download-dir>

Run it after add_radial_velocities.py (which rewrites the rv_kms column) and before add_variable_stars.py. It can be
run again: every value it writes comes from the tables below or from the downloaded catalogue, never from the row
it replaces. Rows, ids, order, places and every other cell are kept; the script checks that. alpha Centauri
(HIP 71683, 71681) is left to add_radial_velocities.py. A star taken off the lists here keeps what the file has: rebuild the file to restore it.

Why: Hipparcos measured each star for about three years around 1991.25. For a star that circles a companion, that
short stretch of its orbit is in the catalogued proper motion, and over 5,000 years it is carried along as if it
were the motion of the system: 70 Oph ends up 16 arcminutes from where its centre of mass goes, the two stars of
61 Cyg 9 arcminutes apart. What deep time needs is the motion of the centre of mass.

1. SYSTEMS below: explicit values, each with its source, for pairs where neither Hipparcos nor a 25-year average is
   the centre of mass (periods of 40 to 700 years).
   * A pair with both stars in Gaia DR3 (VizieR I/355): the mass-weighted mean of the two Gaia proper motions is the
     motion of the centre of mass exactly, whatever the orbit: pm = pm_A + f (pm_B - pm_A), f = M_B / (M_A + M_B).
     Gaia's epoch is 2016.0; the value is taken back to 2000.0 with the perspective term (only 61 Cyg notices).
   * Sirius: Hipparcos's entry already has the 50-year orbit taken out (its place is the centre of mass, see
     DECISIONS.md), with an error of 21 mas/yr in declination. The value here joins that 1991.25 place to the centre
     of mass in 2016.0 = Gaia DR3's place of Sirius B less B's orbital offset (orbit and a_A/a of Bond et al. 2017,
     ApJ 840, 70). Two checks: Gaia's proper motion of B less B's orbital velocity gives -539.5, -1202.1; FK5 gives
     -552.7, -1205.3.
   * Procyon: not in Gaia. FK5 (Fricke et al. 1988, VizieR I/149A), whose proper motion is that of the centre of
     mass over a century and a half of meridian observations: -4.755 s/cy, -102.29 arcsec/cy.
   * Castor and Porrima (gamma Vir): a published visual orbit (Sixth Orbit Catalog) and the mass ratio give the
     centre of mass's offset from a star at any date; the proper motion joins two places of the centre of mass, from
     catalogues decades apart (Castor: FK5's central epoch and Hipparcos; Porrima: Hipparcos and Gaia DR3). Details
     and checks at _castor() and _porrima() below.
2. Every other star brighter than V 6.5 whose Hipparcos proper motion differs by 12 mas/yr or more (1 arcminute at
   3000 BCE) from the proper motion between its Hipparcos place (1991.25) and its Gaia EDR3 place (2016.0), in the
   Hipparcos-Gaia Catalog of Accelerations (Brandt 2021, ApJS 254, 42; VizieR J/ApJS/254/42): it gets that 25-year
   proper motion. Left alone: a star whose Gaia and Hipparcos proper motions agree with each other (to better than
   half their distance from the 25-year one): there the two places do not belong to the same point (Hipparcos saw
   the blend of a close pair, Gaia one star), and the short-term value is the better one.
   For a period under about 25 years this is the centre of mass; for a longer one it is still an average over eight
   times as much of the orbit as Hipparcos had.

<download-dir> must contain hgca.tsv, the answer of
  https://vizier.cfa.harvard.edu/viz-bin/asu-tsv?-source=J/ApJS/254/42/catalog&-out.max=unlimited
      &-out=HIP,Gaia,plx,pmRA,pmDE,pmRAhg,pmDEhg,e_pmRAhg,e_pmDEhg,pmRAhip,pmDEhip,e_pmRAhip,e_pmDEhip,dpmRA,dpmDE,chi2
(the CDS server serves the same; 115,346 rows, 18 MB).

Writes scripts/data/binary_motions.csv: every changed star, old and new values, source, and how far its place in the
J2000 frame moves at 3000 BCE and 10,000 BCE (the model of StarMotion.Propagate, from check_space_motion.py).
"""
import csv
import io
import math
import os
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from check_space_motion import propagate  # noqa: E402  (same arithmetic as the app)

ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), "..", ".."))
STARS_CSV = os.path.join(ROOT, "AstroTool.Core", "Data", "stars.csv")
REPORT_CSV = os.path.join(ROOT, "scripts", "data", "binary_motions.csv")
LEAVE = {71683, 71681}            # alpha Cen: add_radial_velocities.py
THRESHOLD_MAS = 12.0              # 1 arcminute in 5,000 years
V_LIMIT = 6.5
KMS_PER_AU_YR = 4.740470446

NOTE = (
    "# Binary stars: proper motion (and for a few, parallax and radial velocity) of the centre of mass or of a\n"
    "# 25-year baseline in place of Hipparcos's three-year value, which holds part of the orbit: explicit values for\n"
    "# Sirius, Procyon, 61 Cyg and other pairs, and the Hipparcos-Gaia proper motion (Brandt 2021, VizieR\n"
    "# J/ApJS/254/42) where it differs by 12 mas/yr or more, V < 6.5. List: scripts/data/binary_motions.csv; method\n"
    "# and sources: scripts/data/apply_binary_motions.py.\n")


def to_j2000(pm, plx_mas, rv_kms, years=16.0):
    """A proper motion measured at 2016.0 as it was at 2000.0: mu-dot = -2 mu v_r plx (perspective acceleration)."""
    k = 1 + 2 * (rv_kms / KMS_PER_AU_YR) * (plx_mas * math.pi / 180 / 3_600_000) * years
    return pm[0] * k, pm[1] * k


def pair(a, b, f, plx, rv):
    """Centre of mass of two Gaia DR3 proper motions (mas/yr at 2016.0), f = M_B / (M_A + M_B); at 2000.0."""
    return to_j2000((a[0] + f * (b[0] - a[0]), a[1] + f * (b[1] - a[1])), plx, rv)


def fk5(pmra_s_per_cy, pmdec_arcsec_per_cy, dec_deg):
    return pmra_s_per_cy * 150.0 * math.cos(math.radians(dec_deg)), pmdec_arcsec_per_cy * 10.0


# 61 Cyg: Gaia DR3 1872046609345556480 (A), 1872046574983497216 (B); masses 0.690 and 0.605 Msun (Kervella et al.
# 2008, A&A 488, 667, table 3; checked 2026-12-10, arXiv:0806.4049). Radial velocity: the Pulkovo values of A and B (-65.9, -64.3 km/s) weighted the same way.
_61CYG = pair((4164.209, 3249.614), (4105.976, 3155.942), 0.605 / (0.690 + 0.605), 286.00, -65.15)
# 70 Oph: Gaia DR3 4468557611984384512 (A), 4468557611977674496 (B); masses 0.89 and 0.73 Msun (Eggenberger et al.
# 2008, A&A 482, 631, table 1, from the orbit; checked 2026-12-10, arXiv:0802.3576).
_70OPH = pair((206.525, -1107.492), (333.292, -1068.354), 0.73 / (0.89 + 0.73), 195.7, -7.7)
# eta Cas: Gaia DR3 425040000962559616 (A), 425040000962497792 (B); masses 0.972 Msun (A: Boyajian et al. 2012,
# ApJ 746, 101, table 12, isochrone mass 0.972 +- 0.012) and 0.57 Msun (B: Fernandes et al. 1998, A&A 338, 455,
# table 3, +-0.07, which is +-4 mas/yr here; that table's A is 1.00, which would move the result 0.7 mas/yr).
_ETACAS = pair((1078.609, -551.133), (1144.693, -469.668), 0.57 / (0.972 + 0.57), 168.8, 8.5)
# xi Boo: Gaia DR3 1237090738916392704 (A), 1237090738916392832 (B); masses 0.90 and 0.66 Msun (the values usually
# quoted: Fernandes et al. 1998, A&A 338, 455, table 3, calibrated masses 0.90 +- 0.04 and 0.66 +- 0.07; checked
# 2026-12-10: +-0.03 in f is +-4 mas/yr).
_XIBOO = pair((127.468, -40.569), (133.376, -182.059), 0.66 / (0.90 + 0.66), 148.1, 1.3)
# 36 Oph A and B: Gaia DR3 4109030160308317312, 4109030160308320128; two K1-K2 dwarfs of equal brightness (G 4.83,
# 4.83), so equal masses.
_36OPH = pair((-465.861, -1141.168), (-498.600, -1149.158), 0.5, 168.1, -0.1)


def orbit_offset(el, t):
    """Place of B relative to A (east, north; mas) at epoch t (yr) from a visual orbit
    el = (P yr, a arcsec, i, node, T yr, e, omega), degrees: Thiele-Innes constants, as the Sixth Orbit Catalog uses."""
    P, a, i, node, T, e, w = el
    i, node, w = map(math.radians, (i, node, w))
    M = 2 * math.pi * (t - T) / P
    E = M
    for _ in range(60):
        E -= (E - e * math.sin(E) - M) / (1 - e * math.cos(E))
    A = a * (math.cos(w) * math.cos(node) - math.sin(w) * math.sin(node) * math.cos(i))
    B = a * (math.cos(w) * math.sin(node) + math.sin(w) * math.cos(node) * math.cos(i))
    F = a * (-math.sin(w) * math.cos(node) - math.cos(w) * math.sin(node) * math.cos(i))
    G = a * (-math.sin(w) * math.sin(node) + math.cos(w) * math.cos(node) * math.cos(i))
    X, Y = math.cos(E) - e, math.sqrt(1 - e * e) * math.sin(E)
    return 1000 * (B * X + G * Y), 1000 * (A * X + F * Y)


def offset_mas(ra1, dec1, ra2, dec2):
    """(east, north) of place 2 seen from place 1, mas; for places a few arcseconds to a few minutes apart."""
    return ((ra2 - ra1) * math.cos(math.radians((dec1 + dec2) / 2)) * 3.6e6, (dec2 - dec1) * 3.6e6)


def mean_motion(place1, place2):
    """Proper motion (mas/yr) between two (epoch, east, north) places."""
    (t1, e1, n1), (t2, e2, n2) = place1, place2
    return (e2 - e1) / (t2 - t1), (n2 - n1) / (t2 - t1)


# Castor (alpha Gem): A and B, 3 to 7 arcsec apart, a 459-year orbit; neither star is in Gaia DR3. Each is itself a
# spectroscopic pair. Orbits: Sixth Orbit Catalog (Matson, Williamson, Hartkopf & Mason; USNO/GSU), all three from
# Torres et al. 2022, ApJ 941, 8 (ORB6 code CIA2022d): AB P 459.1 yr, a 6.722", i 115.107, node 41.304, T 1959.59,
# e 0.3382, omega 251.84; Aa-Ab 9.212749 d, a 8.002 mas; Ba-Bb 2.928350 d, a 3.4442 mas. Mass ratio from those
# orbits, a^3/P^2 of each pair (the parallax cancels): f = M_B / (M_A + M_B) = 0.441; the two inner orbits add up
# to the AB orbit's total to 0.01 %, so the three were fitted together. Hipparcos (I/239, AstroRef A) gives the
# place of A at 1991.25 and one proper motion for both stars (their relative motion was not fitted: the I/239 and
# I/311 values differ by 15 mas/yr), so its proper motion is not used. The centre of mass is taken from places only,
# as FK6 does for binaries ("mu0", Wielen et al. 1999, A&A 346, 675): FK5's place at its central epochs (Fricke et al.
# 1988, VizieR I/149A, FK 287; it is the centre of mass: FK5's J2000 place lies 0.448 of the way from A to B, 7 mas
# off the line, where the mass ratio puts it at 0.441) to the centre of mass at 1991.25 (Hipparcos A + f times the
# orbit's A-B offset). Checks: FK5's own proper motion -171.6, -98.7; Hipparcos A + f times the orbital velocity
# -178.8, -105.2 (I/239) and -163.9, -102.2 (I/311).
CASTOR_AB = (459.1, 6.722, 115.107, 41.304, 1959.59, 0.3382, 251.84)
_CASTOR_MA = 8.002 ** 3 / (9.212749 / 365.25) ** 2        # a^3/P^2 of Aa-Ab (mas, yr): mass times parallax^3
_CASTOR_MB = 3.4442 ** 3 / (2.928350 / 365.25) ** 2       # the same for Ba-Bb
CASTOR_F = _CASTOR_MB / (_CASTOR_MA + _CASTOR_MB)


def _castor():
    a_ra, a_dec = 113.65001898, 31.88863645                       # Hipparcos I/239 component A, ICRS, 1991.25
    fk_ra, fk_dec = (7 + 34 / 60 + 35.997 / 3600) * 15, 31 + 53 / 60 + 18.53 / 3600   # FK5 J2000 place
    fk_pm = (-1.347 * 150 * math.cos(math.radians(fk_dec)), -9.87 * 10)              # FK5 proper motion, mas/yr
    ep_ra, ep_dec = 1940.39, 1918.50                              # FK5 central epochs in RA and Dec
    fk = offset_mas(a_ra, a_dec, fk_ra, fk_dec)                   # FK5's J2000 place seen from A(1991.25)
    rho = orbit_offset(CASTOR_AB, 1991.25)
    com91 = (CASTOR_F * rho[0], CASTOR_F * rho[1])
    pm_ra = (com91[0] - (fk[0] - fk_pm[0] * (2000 - ep_ra))) / (1991.25 - ep_ra)
    pm_dec = (com91[1] - (fk[1] - fk_pm[1] * (2000 - ep_dec))) / (1991.25 - ep_dec)
    return pm_ra, pm_dec


# Porrima (gamma Vir): two F0 V stars of nearly equal brightness (V 3.48, 3.53), a 169-year orbit with e 0.88 that
# went through periastron in 2005 (Scardia et al. 2007, AN 328, 146, in the Sixth Orbit Catalog as Sca2007c:
# P 169.104 yr, a 3.639", i 149.46, node 35.34, T 2005.511, e 0.8815, omega 255.02). f = 0.497: equal stars, the
# 0.05 mag between them taken as mass ~ L^(1/4). Hipparcos (I/239, component solution with relative motion) gives
# A's place at 1991.25 and the proper motions of A and B; Gaia DR3 3683687763520080384 is one star of the pair, B
# (its proper motion -605.2, +85.7 is the -607.3, +85.3 the orbit predicts for B, and -534, -62 for A). The centre of
# mass from places only, as for Castor: 1991.25 = Hipparcos A + f times the orbit's offset; 2016.0 = Gaia's B less
# (1 - f) times it. Checks: Hipparcos's A and B proper motions weighted by mass -570.6, +11.1; Gaia's B less B's
# orbital velocity -568.4, +11.5; the mass ratio that makes Hipparcos's A and Gaia's B agree, 0.499.
PORRIMA = (169.104, 3.639, 149.46, 35.34, 2005.511, 0.8815, 255.02)
PORRIMA_F = 0.497


def _porrima():
    a_ra, a_dec = 190.41667557, -1.44952231                       # Hipparcos I/239 component A, ICRS, 1991.25
    b_ra, b_dec = 190.41242708811, -1.44902306255                 # Gaia DR3 (B), ICRS, 2016.0
    r91, r16 = orbit_offset(PORRIMA, 1991.25), orbit_offset(PORRIMA, 2016.0)
    b = offset_mas(a_ra, a_dec, b_ra, b_dec)
    com91 = (1991.25, PORRIMA_F * r91[0], PORRIMA_F * r91[1])
    com16 = (2016.0, b[0] - (1 - PORRIMA_F) * r16[0], b[1] - (1 - PORRIMA_F) * r16[1])
    return mean_motion(com91, com16)


_CASTOR = _castor()
_PORRIMA = _porrima()

# hip: (pmra, pmdec, plx or None = keep, rv text or None = keep, source)
SYSTEMS = {
    32349: (-544.25, -1202.31, None, "-7.7",
            "Sirius: centre of mass, Hipparcos place 1991.25 to Gaia DR3 place of Sirius B 2016.0 less its orbital "
            "offset (orbit: Bond et al. 2017, ApJ 840, 70); radial velocity of the system, same paper"),
    37279: (*fk5(-4.755, -102.29, 5.2249876), None, None,
            "Procyon: centre of mass, FK5 (Fricke et al. 1988, VizieR I/149A)"),
    104214: (*_61CYG, "286.00", "-65.2",
             "61 Cyg: centre of mass, Gaia DR3 proper motions of A and B weighted by mass (Kervella et al. 2008, "
             "A&A 488, 667); Gaia DR3 parallax; Pulkovo radial velocities weighted the same"),
    104217: (*_61CYG, "286.00", "-65.2", "61 Cyg: as HIP 104214"),
    88601: (*_70OPH, None, None,
            "70 Oph: centre of mass, Gaia DR3 proper motions of A and B weighted by mass (Eggenberger et al. 2008, "
            "A&A 482, 631)"),
    3821: (*_ETACAS, None, None,
           "eta Cas: centre of mass, Gaia DR3 proper motions of A and B weighted by mass (A: Boyajian et al. 2012, "
           "ApJ 746, 101; B 0.57 Msun)"),
    72659: (*_XIBOO, None, None,
            "xi Boo: centre of mass, Gaia DR3 proper motions of A and B weighted by mass (0.90, 0.66 Msun)"),
    84405: (*_36OPH, None, None,
            "36 Oph: centre of mass, mean of the Gaia DR3 proper motions of A and B (equal stars)"),
    36850: (*_CASTOR, None, None,
            "Castor: centre of mass, FK5 place at its central epoch (I/149A) to Hipparcos A 1991.25 plus the mass "
            "ratio times the AB orbit's offset (orbits and mass ratio 0.441: Torres et al. 2022, ApJ 941, 8, via "
            "the Sixth Orbit Catalog)"),
    61941: (*_PORRIMA, None, None,
            "gamma Vir: centre of mass, Hipparcos A 1991.25 to Gaia DR3 B 2016.0, each less its share of the orbit's "
            "offset (orbit: Scardia et al. 2007, AN 328, 146, via the Sixth Orbit Catalog; equal masses)"),
}


def load_hgca(path):
    out = {}
    with open(path, encoding="utf-8") as f:
        for line in f:
            p = [x.strip() for x in line.rstrip("\n").split("\t")]
            if line.startswith("#") or len(p) < 16 or not p[0].isdigit():
                continue
            try:
                v = [float(x) for x in p[3:13]]
            except ValueError:
                continue
            out[int(p[0])] = dict(zip(("gRA", "gDE", "hgRA", "hgDE", "e_hgRA", "e_hgDE", "hipRA", "hipDE", "e_hipRA",
                                       "e_hipDE"), v))
    return out


def long_term(h):
    """The 25-year proper motion if the rule of the docstring picks this star, else None."""
    d = math.hypot(h["hipRA"] - h["hgRA"], h["hipDE"] - h["hgDE"])
    if d < THRESHOLD_MAS or max(h["e_hgRA"], h["e_hgDE"]) > 1.0:
        return None
    if math.hypot(h["gRA"] - h["hipRA"], h["gDE"] - h["hipDE"]) < 0.5 * d:
        return None
    return h["hgRA"], h["hgDE"]


def sep_arcmin(a, b):
    ra1, de1, ra2, de2 = map(math.radians, (*a, *b))
    c = math.sin(de1) * math.sin(de2) + math.cos(de1) * math.cos(de2) * math.cos(ra1 - ra2)
    s = math.hypot(math.cos(de2) * math.sin(ra2 - ra1),
                   math.cos(de1) * math.sin(de2) - math.sin(de1) * math.cos(de2) * math.cos(ra2 - ra1))
    return math.degrees(math.atan2(s, c)) * 60


def main(src):
    hgca = load_hgca(os.path.join(src, "hgca.tsv"))
    assert len(hgca) > 100_000, len(hgca)
    with open(STARS_CSV, encoding="utf-8", newline="") as f:
        lines = f.read().split("\n")
    note_lines = set(NOTE.rstrip("\n").split("\n"))
    comments = [l for l in lines if l.startswith("#") and l not in note_lines]
    data = [l for l in lines if l and not l.startswith("#")]
    header = next(csv.reader([data[0]]))
    col = {n: i for i, n in enumerate(header)}
    assert header[:6] == ["hip", "ra_deg", "dec_deg", "pmra_mas", "pmdec_mas", "plx_mas"] and "rv_kms" in header

    out = io.StringIO()
    out.write("\n".join(comments) + "\n" + NOTE + data[0] + "\n")
    w = csv.writer(out, lineterminator="\n")
    report = []
    allowed = {col["pmra_mas"], col["pmdec_mas"], col["plx_mas"], col["rv_kms"]}
    for line in data[1:]:
        row = next(csv.reader([line]))
        hip, v = int(row[0]), float(row[col["vmag"]])
        new = None
        if hip in LEAVE:
            pass
        elif hip in SYSTEMS:
            pmra, pmdec, plx, rv, source = SYSTEMS[hip]
            new = (f"{pmra:.2f}", f"{pmdec:.2f}", plx or row[col["plx_mas"]], rv if rv is not None else row[col["rv_kms"]], source)
        elif v < V_LIMIT and hip in hgca:
            lt = long_term(hgca[hip])
            if lt:
                new = (f"{lt[0]:.2f}", f"{lt[1]:.2f}", row[col["plx_mas"]], row[col["rv_kms"]],
                       "Hipparcos-Gaia 25-year proper motion (Brandt 2021, ApJS 254, 42)")
        if new is None:
            out.write(line + "\n")
            continue
        old = (row[col["pmra_mas"]], row[col["pmdec_mas"]], row[col["plx_mas"]], row[col["rv_kms"]])
        changed = list(row)
        changed[col["pmra_mas"]], changed[col["pmdec_mas"]], changed[col["plx_mas"]], changed[col["rv_kms"]] = new[:4]
        assert all(a == b for i, (a, b) in enumerate(zip(row, changed)) if i not in allowed)
        w.writerow(changed)
        # What it moves. "Old" for the report is Hipparcos (the catalogue's own value), so a second run reports the same.
        h = hgca.get(hip)
        was = (h["hipRA"], h["hipDE"]) if h and hip not in SYSTEMS else None
        report.append((hip, row, new, was))

    text = out.getvalue()
    with open(STARS_CSV, "w", encoding="utf-8", newline="\n") as f:
        f.write(text)

    hip_original = {32349: (-546.01, -1223.07, 379.21, -5.5), 37279: (-714.59, -1036.80, 284.56, -3.3),
                    104214: (4168.31, 3269.20, 286.82, -65.9), 104217: (4106.90, 3144.68, 285.88, -64.3),
                    88601: (124.16, -962.82, 196.72, -7.7), 3821: (1086.59, -559.43, 167.98, 8.5)}
    hip_original.update(EXTRA_ORIGINAL)
    rows = []
    for hip, row, new, was in report:
        ra, dec = float(row[col["ra_deg"]]), float(row[col["dec_deg"]])
        rv_new = float(new[3]) if new[3] else 0.0
        if hip in hip_original:
            o = hip_original[hip]
        else:
            o = (was[0], was[1], float(row[col["plx_mas"]]), rv_new)
        n = (float(new[0]), float(new[1]), float(new[2]), rv_new)
        shift = [sep_arcmin(propagate(ra, dec, *o, years), propagate(ra, dec, *n, years)) for years in (-5000.0, -12000.0)]
        name = row[col["name"]] or " ".join(x for x in (row[col["bayer"]] or row[col["flamsteed"]], row[col["con"]]) if x)
        rows.append((float(row[col["vmag"]]), hip, name, o, n, shift, new[4]))
    rows.sort()
    with open(REPORT_CSV, "w", encoding="utf-8", newline="\n") as f:
        f.write("# Written by scripts/data/apply_binary_motions.py. Hipparcos values and what stars.csv has now;\n"
                "# shift = how far the star's place in the J2000 frame moves at that date, arcminutes.\n")
        cw = csv.writer(f, lineterminator="\n")
        cw.writerow(["hip", "name", "vmag", "hip_pmra", "hip_pmdec", "new_pmra", "new_pmdec", "new_plx", "new_rv",
                     "shift_3000bce_arcmin", "shift_10000bce_arcmin", "source"])
        for v, hip, name, o, n, shift, source in rows:
            cw.writerow([hip, name, f"{v:.2f}", f"{o[0]:.2f}", f"{o[1]:.2f}", f"{n[0]:.2f}", f"{n[1]:.2f}", f"{n[2]:.2f}",
                         f"{n[3]:g}", f"{shift[0]:.2f}", f"{shift[1]:.2f}", source])
    explicit = [r for r in rows if r[1] in SYSTEMS]
    rule = [r for r in rows if r[1] not in SYSTEMS]
    print(f"changed {len(rows)} stars: {len(explicit)} explicit, {len(rule)} by the Hipparcos-Gaia rule")
    for v, hip, name, o, n, shift, _ in explicit + sorted(rule, key=lambda r: -r[5][0])[:25]:
        print(f"  HIP {hip:6d} {name[:18]:18s} V {v:5.2f}  {o[0]:9.2f} {o[1]:9.2f} -> {n[0]:9.2f} {n[1]:9.2f}   "
              f"3000 BCE {shift[0]:6.2f}'   10,000 BCE {shift[1]:6.2f}'")
    big = [r for r in rule if r[5][0] >= 1.0]
    print(f"rule: {len(big)} of {len(rule)} move 1' or more at 3000 BCE; largest {max(r[5][0] for r in rule):.1f}'")


# Hipparcos values of explicit systems added later (for the report only).
EXTRA_ORIGINAL = {72659: (154.98, -66.43, 148.98, 1.3), 84405: (-465.31, -1140.97, 168.54, -0.1),
                  36850: (-191.45, -145.19, 64.12, 5.4), 61941: (-614.76, 61.34, 85.58, -19.9)}

if __name__ == "__main__":
    main(sys.argv[1])
