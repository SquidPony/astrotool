"""Add the fainter Hipparcos stars (V 6.6 to 7.99) to AstroTool.Core/Data/stars.csv.

Usage: python -I scripts/data/extend_stars.py <download-dir>

build_sky_data.py writes the naked-eye catalogue (V < 6.6, with names). This adds the stars binoculars reach, for the
sky view's "look deeper" setting. Existing rows (and their names) are kept as they are; new rows have no names.
<download-dir> must contain (VizieR ASU-TSV; the CfA mirror vizier.cfa.harvard.edu serves the same tables):
  hipmain.tsv  ?-source=I/239/hip_main&-out=HIP,Vmag,B-V,SpType,HD&Vmag=6.6..7.99&-out.max=unlimited
  hip2.tsv     ?-source=I/311/hip2&-out.add=_RAJ2000,_DEJ2000&-oc.form=d&-out=HIP,Plx,pmRA,pmDE,Hpmag,B-V
               &Hpmag=<9.6&-out.max=unlimited      (epoch J2000 positions, as build_sky_data.py uses)
Hipparcos is complete to about V 7.3 to 9 depending on colour and latitude, so the faintest half-magnitude is thinner
than the real sky.
"""
import csv
import os
import sys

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
    for m in read_tsv(os.path.join(src, "hipmain.tsv")):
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
    out = old + new
    out.sort(key=lambda r: float(r[6]))  # brightest first: renderers stop early
    with open(path, "w", encoding="utf-8", newline="\n") as f:
        f.write("# Hipparcos (ESA 1997, VizieR I/239) V mag/spectral type + Hipparcos new reduction (van Leeuwen 2007,\n")
        f.write("# VizieR I/311) astrometry at epoch J2000, V < 8.0; names (V < 6.6 only) via d3-celestial starnames\n")
        f.write("# (BSD-3). See DECISIONS.md and scripts/data/extend_stars.py.\n")
        w = csv.writer(f, lineterminator="\n")
        w.writerow(header)
        w.writerows(out)
    print(f"stars: {len(old)} kept, {len(new)} added, {missing} without hip2 astrometry, {len(out)} total")


if __name__ == "__main__":
    main(sys.argv[1])
