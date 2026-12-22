"""Mark the variable stars of AstroTool.Core/Data/stars.csv (last column, var; empty = not a known variable).

Usage: python -I -X utf8 scripts/data/add_variable_stars.py <download-dir>

Run it last, after apply_binary_motions.py (it can be run again: it replaces the column). Rows, ids, order and every
other cell are kept; the script checks that.

<download-dir> must contain gcvs.tsv (General Catalogue of Variable Stars, GCVS 5.1: Samus, Kazarovets, Durlevich,
Kireeva & Pastukhova 2017, Astronomy Reports 61, 80; VizieR B/gcvs; query in star_fallbacks.py) and hipmain.tsv
(Hipparcos, I/239, as for build_sky_data.py).

A star of the list is the GCVS variable whose position is within 15 arcsec of it and whose range holds the star's V
(star_fallbacks.match_gcvs; entries in a band other than V must be within 2 arcsec). The cell is seven fields
separated by ';' (no commas, so the row needs no quoting):
    designation;type;max;min;band;period;hipparcos_v
    e.g.  ο Cet;M;2;10.1;V;331.96;6.47
designation  the GCVS name, Greek letters spelled out as letters (ο Cet, V973 Cyg)
type         the GCVS type code (M = Mira, SRB, EA, DCEP, ...; ':' = uncertain)
max, min     magnitudes at maximum and minimum in the band; min "(0.04)" = the GCVS gives an amplitude, not a minimum
band         the GCVS photometric band (V, B, p = photographic, Hp, ...)
period       days, empty if none
hipparcos_v  set only when stars.csv lists the star at its GCVS maximum rather than at Hipparcos's V (Mira variables:
             star_fallbacks.py, kind 4): Hipparcos's V, for the record
"""
import csv
import io
import os
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))  # python -I leaves the script's folder off the path
import star_fallbacks  # noqa: E402

ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), "..", ".."))
STARS_CSV = os.path.join(ROOT, "AstroTool.Core", "Data", "stars.csv")
COLUMN = "var"

NOTE = (
    "# var: variable star (General Catalogue of Variable Stars, GCVS 5.1, Samus et al. 2017, VizieR B/gcvs), empty if\n"
    "# none: designation;type;max;min;band;period_days;hipparcos_v. Mira variables are listed at their GCVS maximum\n"
    "# (vmag), with Hipparcos's mean V in the last field. See scripts/data/add_variable_stars.py and star_fallbacks.py.\n")


def num(x):
    return f"{x:.2f}".rstrip("0").rstrip(".") if x is not None else ""


def cell(g, hip_v):
    mn = ("(" + num(g["min"]) + ")") if g["amplitude"] and g["min"] is not None else num(g["min"])
    period = "" if g["period"] is None else f"{g['period']:.6f}".rstrip("0").rstrip(".")
    fields = [g["name"], g["type"], num(g["max"]), mn, g["band"], period, hip_v or ""]
    assert not any(c in f for f in fields for c in ',;"'), fields
    return ";".join(fields)


def main(src):
    hipmain = {int(r["HIP"]): r["Vmag"] for r in star_fallbacks.read_tsv(os.path.join(src, "hipmain.tsv")) if r["Vmag"]}
    gcvs = star_fallbacks.load_gcvs(src)
    with open(STARS_CSV, encoding="utf-8", newline="") as f:
        lines = f.read().split("\n")
    note_lines = set(NOTE.rstrip("\n").split("\n"))
    comments = [l for l in lines if l.startswith("#") and l not in note_lines]
    data = [l for l in lines if l and not l.startswith("#")]
    header = next(csv.reader([data[0]]))
    if header[-1] == COLUMN:
        header = header[:-1]
    width = len(header)
    assert header[0] == "hip" and header[6] == "vmag" and header[-1] == "rv_kms" and width == 15, header
    rows = [next(csv.reader([l]))[:width] for l in data[1:]]
    points = {}
    for i, r in enumerate(rows):
        hip = int(r[0])
        # Match on Hipparcos's own V where there is one (a Mira listed at maximum lies at the bright end of its range).
        v = float(hipmain[hip]) if hip < star_fallbacks.TYC_ID_BASE and hip in hipmain else float(r[6])
        points[i] = (float(r[1]), float(r[2]), v)
    matched = star_fallbacks.match_gcvs(gcvs, points)

    out = io.StringIO()
    out.write("\n".join(comments) + "\n" + NOTE)
    w = csv.writer(out, lineterminator="\n")
    w.writerow(header + [COLUMN])
    at_max, by_type = [], {}
    for i, r in enumerate(rows):
        g = matched.get(i)
        text = ""
        if g is not None:
            hip = int(r[0])
            hip_v = hipmain.get(hip) if hip < star_fallbacks.TYC_ID_BASE else None
            listed_at_max = hip_v is not None and float(r[6]) != float(hip_v) and abs(float(r[6]) - g["max"]) < 0.005
            text = cell(g, hip_v if listed_at_max else None)
            by_type[g["type"]] = by_type.get(g["type"], 0) + 1
            if listed_at_max:
                at_max.append((g["max"], hip, g["name"], hip_v, g["min"]))
        else:
            hip = int(r[0])
            assert hip >= star_fallbacks.TYC_ID_BASE or hip not in hipmain or abs(float(r[6]) - float(hipmain[hip])) < 0.005 \
                or r[5] == "0", f"HIP {hip}: V {r[6]} is not Hipparcos's {hipmain[hip]} and no GCVS entry says why"
        w.writerow(r + [text])
    with open(STARS_CSV, "w", encoding="utf-8", newline="\n") as f:
        f.write(out.getvalue())
    print(f"stars: {len(rows)}; GCVS variables: {len(matched)}; listed at maximum: {len(at_max)}")
    for mx, hip, name, hv, mn in sorted(at_max):
        print(f"  at maximum: HIP {hip:6d} {name:<10} V {mx:5.2f} (range to {mn}; Hipparcos {hv})")
    print("  types:", ", ".join(f"{t} {n}" for t, n in sorted(by_type.items(), key=lambda x: -x[1])[:25]))


if __name__ == "__main__":
    main(sys.argv[1])
