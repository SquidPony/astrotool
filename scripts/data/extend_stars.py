"""Add the fainter Hipparcos stars (V 6.6 to 7.99) to AstroTool.Core/Data/stars.csv.

Usage: python -I scripts/data/extend_stars.py <download-dir>

build_sky_data.py writes the naked-eye catalogue (V < 6.6, with names). This adds the stars binoculars reach, for the
sky view's "look deeper" setting. Existing rows (and their names) are kept as they are; new rows have no names.
<download-dir> is the one build_sky_data.py uses (VizieR ASU-TSV; the CfA mirror vizier.cfa.harvard.edu serves the
same tables): whole hipmain.tsv and hip2.tsv, plus the files star_fallbacks.py names. Hipparcos entries of V < 8 with
no astrometric solution (absent from I/311) get their position from Tycho-2: see star_fallbacks.py. Stars that are
not in Hipparcos at all are only added by build_sky_data.py (V < 6.6); fainter ones are in tycho2.bin.
Hipparcos is complete to about V 7.3 to 9 depending on colour and latitude, so the faintest half-magnitude is thinner
than the real sky.

Mira variables are taken at their GCVS maximum, as build_sky_data.py takes them (star_fallbacks.py, kind 4), so the
Miras that peak between V 6.6 and 8 come in here.

stars.csv may already have the radial-velocity column (rv_kms) and the variable-star column (var): old rows keep
theirs, new rows get empty cells. Run add_radial_velocities.py, apply_binary_motions.py and add_variable_stars.py
afterwards to fill them.
"""
import csv
import os
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))  # python -I leaves the script's folder off the path
import star_fallbacks  # noqa: E402
from build_sky_data import FALLBACK_NOTE  # noqa: E402
from add_radial_velocities import NOTE as RV_NOTE  # noqa: E402
from add_variable_stars import NOTE as VAR_NOTE  # noqa: E402

ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), "..", ".."))
LIMIT = 8.0


def read_tsv(path):
    with open(path, encoding="utf-8") as f:
        lines = [l.rstrip("\n") for l in f if not l.startswith("#") and l.strip()]
    header = [h.strip() for h in lines[0].split("\t")]
    rows = []
    for l in lines[3:]:
        cells = [c.strip() for c in l.split("\t")]
        if len(cells) == len(header):
            rows.append(dict(zip(header, cells)))
    return rows


def main(src):
    path = os.path.join(ROOT, "AstroTool.Core", "Data", "stars.csv")
    with open(path, encoding="utf-8") as f:
        rows = [r for r in csv.reader(f) if r and not r[0].startswith("#")]
    header, old = rows[0], rows[1:]
    have = {int(r[0]) for r in old}
    astro = {int(r["HIP"]): r for r in read_tsv(os.path.join(src, "hip2.tsv"))}
    new, missing = [], 0
    hipmain = {int(m["HIP"]): m for m in read_tsv(os.path.join(src, "hipmain.tsv")) if m["Vmag"]}
    # Mira variables at their GCVS maximum, as build_sky_data.py has them (star_fallbacks.py, kind 4).
    hipmain = star_fallbacks.at_maximum(hipmain, star_fallbacks.mira_maxima(src, hipmain, astro))
    for m in hipmain.values():
        if not m["Vmag"] or float(m["Vmag"]) >= LIMIT:
            continue
        hip = int(m["HIP"])
        if hip in have:
            continue
        a = astro.get(hip)
        if a is None or not a["_RAJ2000"]:
            missing += 1
            continue
        new.append([hip, f"{float(a['_RAJ2000']):.7f}", f"{float(a['_DEJ2000']):.7f}",
                    a["pmRA"] or "0", a["pmDE"] or "0", a["Plx"] or "0",
                    m["Vmag"], a["B-V"] or m["B-V"] or "", m["SpType"].strip(), m["HD"], "", "", "", ""])
    added = []
    new += star_fallbacks.hipparcos_without_astrometry(src, hipmain, old, LIMIT, log=added)
    for v, ident, row, why in sorted(added, key=lambda a: a[0]):
        print(f"  added V {v:5.2f} {ident:<18} HD {row[9] or '-':<7} {why}")
    for r in new:
        r += [""] * (len(header) - len(r))  # rv_kms, if the file has it: add_radial_velocities.py fills it
    out = old + new
    out.sort(key=lambda r: float(r[6]))  # brightest first: renderers stop early
    with open(path, "w", encoding="utf-8", newline="\n") as f:
        f.write("# Hipparcos (ESA 1997, VizieR I/239) V mag/spectral type + Hipparcos new reduction (van Leeuwen 2007,\n")
        f.write("# VizieR I/311) astrometry at epoch J2000, V < 8.0; names (V < 6.6 only) via d3-celestial starnames\n")
        f.write("# (BSD-3). See DECISIONS.md and scripts/data/extend_stars.py.\n")
        f.write(FALLBACK_NOTE)
        if RV_NOTE and "rv_kms" in header:
            f.write(RV_NOTE)
        if "var" in header:
            f.write(VAR_NOTE)
        w = csv.writer(f, lineterminator="\n")
        w.writerow(header)
        w.writerows(out)
    print(f"stars: {len(old)} kept, {len(new)} added ({len(added)} of them with fallback astrometry), "
          f"{missing} had no hip2 astrometry, {len(out)} total")


if __name__ == "__main__":
    main(sys.argv[1])
