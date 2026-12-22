"""Check the star space-motion model and measure what radial velocities change. Reads only stars.csv.

Usage: python -I -X utf8 scripts/data/check_space_motion.py [file of "hip years ra_deg dec_deg" lines from the app]

1. propagate(): the same arithmetic as StarMotion.Propagate (AstroTool.Core/Sky/SkyCatalog.cs).
2. starpm(): an independent port of the IAU SOFA routines iauStarpv + iauStarpm (catalogue values to a space
   vector with the special-relativity terms, motion along the track with the light-time of both epochs). The
   difference between 1 and 2 is what the app leaves out by using the plain Hipparcos model.
3. A table: how far each star's J2000-frame place at 3000 BCE and 10,000 BCE moves when the radial velocity is used.
4. With a file of positions printed by the app's own code: the largest difference from propagate().
The table in DECISIONS.md (2026-12-10) is this script's output.
"""
import csv
import math
import os
import sys

ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), "..", ".."))
STARS_CSV = os.path.join(ROOT, "AstroTool.Core", "Data", "stars.csv")
MAS = math.pi / 180 / 3_600_000
EPOCHS = ((-5000.0, "3000 BCE"), (-12000.0, "10,000 BCE"))
NAMED = [71683, 32349, 69673, 37279, 104214, 16537, 8102, 57939, 54035, 114046, 19849, 5336, 108870, 99240,
         97649, 91262, 30438, 24436, 27989, 21421, 17702, 113368, 11767, 65474, 80763, 24608, 37826]
LABELS = {71683: "α Cen A (pair's centre of mass)", 57939: "Groombridge 1830", 54035: "Lalande 21185",
          114046: "Lacaille 9352", 104214: "61 Cyg A", 19849: "40 Eri A", 5336: "μ Cas", 108870: "ε Ind",
          99240: "δ Pav", 8102: "τ Cet", 16537: "ε Eri", 17702: "Alcyone (Pleiades)"}


def propagate(ra_deg, dec_deg, pmra, pmdec, plx, rv, years):
    """StarMotion.Propagate, line for line."""
    ra, dec = math.radians(ra_deg), math.radians(dec_deg)
    cr, sr, cd, sd = math.cos(ra), math.sin(ra), math.cos(dec), math.sin(dec)
    dist = 1000.0 / plx if plx > 0 else 1e6
    vr = rv / 977_792.2 if plx > 0 else 0.0
    ma, md = pmra * MAS * dist, pmdec * MAS * dist
    px, py, pz = cd * cr, cd * sr, sd
    ex, ey = -sr, cr
    nx, ny, nz = -sd * cr, -sd * sr, cd
    x = dist * px + years * (ma * ex + md * nx + vr * px)
    y = dist * py + years * (ma * ey + md * ny + vr * py)
    z = dist * pz + years * (md * nz + vr * pz)
    return math.degrees(math.atan2(y, x)) % 360, math.degrees(math.atan2(z, math.hypot(x, y)))


# ---- SOFA port (iauStarpv, iauStarpm; constants from sofam.h) ----
DAU, DAYSEC, DJY, AULT, DR2AS = 149597870.7e3, 86400.0, 365.25, 499.004782, 206264.8062470963551564734
C_AUD = DAYSEC / AULT  # speed of light, au per day


def starpm(ra_deg, dec_deg, pmra, pmdec, plx, rv, years):
    ra, dec = math.radians(ra_deg), math.radians(dec_deg)
    pmr, pmd = pmra * MAS / math.cos(dec), pmdec * MAS  # rad/yr; SOFA wants dRA/dt, not the cos(dec) form
    px = max(plx / 1000.0, 1e-7)  # arcsec; SOFA's PXMIN
    # iauStarpv
    r = DR2AS / px
    rd = DAYSEC * rv * 1e3 / DAU
    rad, decd = pmr / DJY, pmd / DJY
    sr, cr, sd, cd = math.sin(ra), math.cos(ra), math.sin(dec), math.cos(dec)
    p = [r * cr * cd, r * sr * cd, r * sd]
    v = [-p[1] * rad - cr * sd * r * decd + cr * cd * rd, p[0] * rad - sr * sd * r * decd + sr * cd * rd,
         r * cd * decd + sd * rd]
    x = [c / r for c in p]
    vsr = sum(a * b for a, b in zip(x, v))
    usr = [a * vsr for a in x]
    ust = [a - b for a, b in zip(v, usr)]
    vst = math.sqrt(sum(a * a for a in ust))
    betsr, betst = vsr / C_AUD, vst / C_AUD
    if betsr * betsr + betst * betst > 0.25:
        return None  # a parallax near zero makes the speed absurd: SOFA gives up too (it zeroes the velocity)
    bett, betr = betst, betsr
    d = dl = 0.0
    od = odel = None
    for _ in range(100):
        d = 1.0 + betr
        w = betr * betr + bett * bett
        dl = -w / (math.sqrt(1.0 - w) + 1.0)
        betr = d * betsr + dl
        bett = d * betst
        if od is not None and abs(d - od) < 1e-18 and abs(dl - odel) < 1e-18:
            break
        od, odel = d, dl
    w = d + dl / betsr if betsr != 0.0 else 1.0
    v = [a * w + b * d for a, b in zip(usr, ust)]
    # iauStarpm
    tl1 = math.sqrt(sum(a * a for a in p)) / C_AUD
    dt = years * DJY
    q = [a + (dt + tl1) * b for a, b in zip(p, v)]
    r2 = sum(a * a for a in q)
    rdv = sum(a * b for a, b in zip(q, v))
    c2mv2 = C_AUD * C_AUD - sum(a * a for a in v)
    tl2 = (-rdv + math.sqrt(rdv * rdv + c2mv2 * r2)) / c2mv2
    q = [a + (dt + (tl1 - tl2)) * b for a, b in zip(p, v)]
    return math.degrees(math.atan2(q[1], q[0])) % 360, math.degrees(math.atan2(q[2], math.hypot(q[0], q[1])))


def sep_arcsec(a, b):
    r1, d1, r2, d2 = (math.radians(t) for t in (a[0], a[1], b[0], b[1]))
    h = math.sin((d2 - d1) / 2) ** 2 + math.cos(d1) * math.cos(d2) * math.sin((r2 - r1) / 2) ** 2
    return math.degrees(2 * math.asin(math.sqrt(h))) * 3600


def fmt(arcsec):
    return f"{arcsec / 60:.1f}′" if arcsec >= 59.95 else f"{arcsec:.1f}″" if arcsec >= 0.95 else f"{arcsec:.2f}″"


def main():
    with open(STARS_CSV, encoding="utf-8") as f:
        rows = [r for r in csv.reader(f) if r and not r[0].startswith("#")]
    assert rows[0][-1] == "rv_kms", rows[0]
    stars = {}
    for r in rows[1:]:
        stars[int(r[0])] = dict(hip=int(r[0]), ra=float(r[1]), dec=float(r[2]), pmra=float(r[3]), pmdec=float(r[4]),
                                plx=float(r[5]), v=float(r[6]), rv=float(r[14]) if r[14] else None,
                                name=r[10] or (f"{r[11]} {r[13]}" if r[11] else f"{r[12]} {r[13]}" if r[12] else f"HIP {r[0]}"))
    args = lambda s, rv: (s["ra"], s["dec"], s["pmra"], s["pmdec"], s["plx"], rv)

    with_rv = [s for s in stars.values() if s["rv"] is not None]
    print(f"stars {len(stars)}; with a radial velocity {len(with_rv)}; V < 6.0: "
          f"{sum(s['v'] < 6 for s in with_rv)} of {sum(s['v'] < 6 for s in stars.values())}; V < 6.6: "
          f"{sum(s['v'] < 6.6 for s in with_rv)} of {sum(s['v'] < 6.6 for s in stars.values())}")

    def line(s):
        cells = [f"{LABELS.get(s['hip'], s['name'])}", f"{s['v']:.2f}", f"{s['rv']:+.1f}"]
        for yrs, _ in EPOCHS:
            a = propagate(*args(s, s["rv"]), yrs)
            cells.append(fmt(sep_arcsec(a, propagate(*args(s, 0.0), yrs))))
            b = starpm(*args(s, s["rv"]), yrs)
            cells.append(fmt(sep_arcsec(a, b)) if b else "-")
        return "| " + " | ".join(cells) + " |"

    head = ("| Star | V | RV km/s | " + " | ".join(f"RV shift {n} | vs SOFA {n}" for _, n in EPOCHS) + " |\n"
            + "|---|---|---|---|---|---|---|")
    print("\nNamed stars\n" + head)
    for hip in NAMED:
        if hip in stars and stars[hip]["rv"] is not None:
            print(line(stars[hip]))
    shift = {s["hip"]: sep_arcsec(propagate(*args(s, s["rv"]), -5000), propagate(*args(s, 0.0), -5000)) for s in with_rv}
    print("\nLargest shifts at 3000 BCE, whole list\n" + head)
    for hip in sorted(shift, key=lambda h: -shift[h])[:20]:
        print(line(stars[hip]))
    for lim, label in ((6.6, "V < 6.6"), (99, "all")):
        sel = [shift[s["hip"]] for s in with_rv if s["v"] < lim]
        print(f"\n{label}: {len(sel)} stars with RV; shift at 3000 BCE > 1′: {sum(x > 60 for x in sel)}, > 10″: "
              f"{sum(x > 10 for x in sel)}, > 1″: {sum(x > 1 for x in sel)}")
    def vs_sofa(s, yrs=-12000.0):
        b = starpm(*args(s, s["rv"]), yrs) if s["plx"] > 0 else None
        return sep_arcsec(propagate(*args(s, s["rv"]), yrs), b) if b else -1.0
    diffs = sorted(((vs_sofa(s), s) for s in with_rv), key=lambda a: -a[0])
    print(f"difference from SOFA at 10,000 BCE: compared {sum(d >= 0 for d, _ in diffs)} stars "
          f"({sum(d < 0 for d, _ in diffs)} with no usable parallax left out); over 1″: {sum(d > 1 for d, _ in diffs)}; largest:")
    for d, s in diffs[:5]:
        print(f"  {s['name']} (HIP {s['hip']}, V {s['v']:.2f}, plx {s['plx']} mas, RV {s['rv']:+.1f}): {fmt(d)}")
    # Closest approach of alpha Centauri, a figure that is widely published (about 0.9 to 1.0 pc, 27 to 28 thousand
    # years from now): straight-line motion from this file's values.
    a = stars[71683]
    d0 = 1000.0 / a["plx"]
    vt = math.hypot(a["pmra"], a["pmdec"]) * MAS * d0
    vr = a["rv"] / 977_792.2
    t_min = -d0 * vr / (vt * vt + vr * vr)
    print(f"alpha Cen closest approach: {math.hypot(d0 + vr * t_min, vt * t_min):.3f} pc, {t_min:,.0f} years after J2000")
    no_plx = [s for s in stars.values() if s["plx"] <= 0]
    tiny = [s for s in stars.values() if 0 < s["plx"] < 1]
    bad = [s for s in stars.values() for y in (-12000.0, 12000.0)
           if not all(math.isfinite(c) for c in propagate(*args(s, s["rv"] or 0.0), y))]
    print(f"parallax <= 0: {len(no_plx)} stars (great-circle motion); 0 < parallax < 1 mas: {len(tiny)}; "
          f"non-finite results at ±12,000 years: {len(bad)}")
    if tiny:
        t = max((s for s in tiny if s["rv"] is not None),
                key=lambda s: sep_arcsec(propagate(*args(s, s["rv"]), -12000), propagate(*args(s, 0.0), -12000)))
        print("largest RV shift at 10,000 BCE among parallaxes under 1 mas:", t["name"], t["hip"], f"plx {t['plx']}",
              fmt(sep_arcsec(propagate(*args(t, t["rv"]), -12000), propagate(*args(t, 0.0), -12000))))

    if len(sys.argv) > 1:
        worst, n = 0.0, 0
        with open(sys.argv[1], encoding="utf-8") as f:
            for l in f:
                c = l.split()
                if len(c) != 4:
                    continue
                s = stars[int(c[0])]
                mine = propagate(*args(s, s["rv"] or 0.0), float(c[1]))
                worst = max(worst, sep_arcsec(mine, (float(c[2]), float(c[3]))))
                n += 1
        print(f"\napp output: {n} positions, largest difference from propagate() {worst:.2e} arcsec")


if __name__ == "__main__":
    main()
