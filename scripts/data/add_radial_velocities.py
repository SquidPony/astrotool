"""Give the stars of AstroTool.Core/Data/stars.csv a radial velocity (last column, rv_kms; empty = not known).

Usage: python -I scripts/data/add_radial_velocities.py <download-dir>

Run it after build_sky_data.py, extend_stars.py and build_tycho.py, before apply_binary_motions.py and
add_variable_stars.py (it can be run again: it replaces the column). Rows, ids and order are kept; only the rv_kms
column is added (before add_variable_stars.py's var column, if the file has it), and the two rows of alpha Centauri
are changed (below).

<download-dir> must contain (CDS catalogue files; the CfA mirror vizier.cfa.harvard.edu/ftp/cats/ serves them too):
  table8.dat.gz   III/252/table8.dat.gz   Pulkovo Compilation of Radial Velocities for 35,495 Hipparcos stars
                                          (Gontcharov 2006, Astronomy Letters 32, 759): by HIP number, 0.1 km/s
  catalog.gz      V/50/catalog.gz         Bright Star Catalogue, 5th ed. (Hoffleit & Warren 1991): by HD number,
                                          whole km/s; only for stars the Pulkovo list does not have (mostly
                                          spectroscopic binaries and hot stars, which it leaves out)

Why it matters: with a radial velocity, StarMotion.Propagate (SkyCatalog.cs) moves a star in a straight line in
three dimensions, so its proper motion grows as it nears and its path bends on the sky ("perspective acceleration").
For alpha Centauri that is 27 arcminutes at 3000 BCE; for nearly every other star it is far under one arcminute.

alpha Centauri A and B (HIP 71683, 71681) are two rows. Hipparcos measured each star's motion over three years of an
80-year orbit, so its two proper motions differ by 0.34 arcsec/yr and would carry the pair 28 arcminutes apart by
3000 BCE; the two never part by more than 22 arcsec. Both rows get the motion of the pair's centre of mass:
proper motion -3619.9, +693.8 mas/yr, parallax 747.17 mas, radial velocity -22.393 km/s (Kervella, Mignard, Merand
& Thevenin 2016, A&A 594, A107, table 1). Their J2000 places stay as Hipparcos has them.
"""
import csv
import gzip
import io
import os
import sys

ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), "..", ".."))
STARS_CSV = os.path.join(ROOT, "AstroTool.Core", "Data", "stars.csv")
COLUMN = "rv_kms"

# hip: (pmra_mas, pmdec_mas, plx_mas, rv_kms as written). See the docstring.
SYSTEM_MOTION = {
    71683: ("-3619.90", "693.80", "747.17", "-22.39"),
    71681: ("-3619.90", "693.80", "747.17", "-22.39"),
}

NOTE = (
    "# rv_kms: radial velocity, km/s, + = receding; empty = not known (taken as 0). One decimal: Pulkovo Compilation\n"
    "# of Radial Velocities (Gontcharov 2006, VizieR III/252). Whole number: Bright Star Catalogue (V/50), for stars\n"
    "# Pulkovo lacks. alpha Cen A and B (HIP 71683, 71681): proper motion, parallax and radial velocity are those of\n"
    "# the pair's centre of mass (Kervella et al. 2016, A&A 594, A107). See scripts/data/add_radial_velocities.py.\n")


def load_pulkovo(path):
    """{HIP: 'rv' with one decimal}. table8.dat: HIP 1-6, RV 14-20 (F7.1), e_RV 22-24."""
    out = {}
    with gzip.open(path, "rt", encoding="ascii") as f:
        for line in f:
            if line.strip():
                out[int(line[0:6])] = f"{float(line[13:20]):.1f}"
    return out


def load_bsc(path):
    """{HD: 'rv' as a whole number}. catalog: HD 26-31, RadVel 167-170 (I4); the first entry of an HD number wins."""
    out = {}
    with gzip.open(path, "rt", encoding="ascii", errors="replace") as f:
        for line in f:
            hd, rv = line[25:31].strip(), line[166:170].strip()
            if hd and rv and int(hd) not in out:
                out[int(hd)] = str(int(rv))
    return out


def main(src):
    pulkovo = load_pulkovo(os.path.join(src, "table8.dat.gz"))
    bsc = load_bsc(os.path.join(src, "catalog.gz"))
    with open(STARS_CSV, encoding="utf-8", newline="") as f:
        lines = f.read().split("\n")
    note_lines = set(NOTE.rstrip("\n").split("\n"))
    comments = [l for l in lines if l.startswith("#") and l not in note_lines]
    data = [l for l in lines if l and not l.startswith("#")]
    header = next(csv.reader([data[0]]))
    tail = ["var"] if header[-1] == "var" else []  # add_variable_stars.py's column, kept as it is
    header = header[:len(header) - len(tail)]
    if header[-1] == COLUMN:
        header = header[:-1]
    width = len(header)
    assert header[0] == "hip" and header[5] == "plx_mas" and header[9] == "hd" and width == 14, header

    out = io.StringIO()
    out.write("\n".join(comments) + "\n" + NOTE)
    w = csv.writer(out, lineterminator="\n")
    w.writerow(header + [COLUMN] + tail)
    n = dict(pulkovo=0, bsc=0, system=0, none=0)
    bright = dict(total=0, have=0)
    changed = []
    for line in data[1:]:
        cells = next(csv.reader([line]))
        row = cells[:width]
        assert len(row) == width, line
        kept = cells[-1:] if tail and len(cells) > width + 1 else [""] * len(tail)
        hip, hd, v = int(row[0]), row[9].strip(), float(row[6])
        if hip in SYSTEM_MOTION:
            row[3], row[4], row[5], rv = SYSTEM_MOTION[hip]
            n["system"] += 1
        elif hip in pulkovo:
            rv = pulkovo[hip]
            n["pulkovo"] += 1
        elif hd and int(hd) in bsc:
            rv = bsc[int(hd)]
            n["bsc"] += 1
        else:
            rv = ""
            n["none"] += 1
        if v < 6.0:
            bright["total"] += 1
            bright["have"] += rv != ""
        w.writerow(row + [rv] + kept)
        # Everything but the new cell must be the row as it was (the centre-of-mass rows apart).
        if row != cells[:width]:
            changed.append((hip, ",".join(cells[:width]), ",".join(row)))
    for hip, old, new in changed:
        print(f"  changed HIP {hip}:\n    was {old}\n    now {new}")
    assert {c[0] for c in changed} <= set(SYSTEM_MOTION), "a row changed that should not have"
    with open(STARS_CSV, "w", encoding="utf-8", newline="\n") as f:
        f.write(out.getvalue())
    total = len(data) - 1
    print(f"stars: {total}; radial velocity from Pulkovo {n['pulkovo']}, Bright Star Catalogue {n['bsc']}, "
          f"centre of mass {n['system']}, none {n['none']}; V < 6.0: {bright['have']} of {bright['total']}")


if __name__ == "__main__":
    main(sys.argv[1])
