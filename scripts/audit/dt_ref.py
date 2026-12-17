"""Deep-time audit: 50 reference epochs of Delta T from the authors' own files. Usage: python -I dt_ref.py <dir> <out>"""
import sys, os, re
src, out = sys.argv[1], sys.argv[2]
K, A = [], []
for line in open(os.path.join(src, "Table-S15.2020.txt")):
    m = re.match(r"\s*(\d+)\s+(-?\d+\.\d)\s+(-?\d+\.\d)\s+(-?[\d.]+)\s+(-?[\d.]+)\s+(-?[\d.]+)\s+(-?[\d.]+)\s*$", line)
    if m:
        K.append((float(m.group(2)), float(m.group(3))))
        A.append([float(m.group(i)) for i in range(4, 8)])
def spline(y):
    for (k0, k1), a in zip(K, A):
        if k0 <= y <= k1:
            t = (y - k0) / (k1 - k0)
            return a[0] + a[1] * t + a[2] * t * t + a[3] * t ** 3
    return None
table = {}
for line in open(os.path.join(src, "Table-DT-lod4500yrs.2020.txt")):
    m = re.match(r"\s*(-?\d+\.\d)\s+(-?[\d.]+)\s+([\d.]+)\s+(-?[\d.]+)\s+([\d.]+)\s*$", line)
    if m:
        table[float(m.group(1))] = (float(m.group(2)), float(m.group(3)))
rows_years = [-2000, -1900, -1700, -1500, -1300, -1100, -1000, -900, -800, -720, -700, -600, -500, -400, -300, -200,
              -100, 0, 100, 200, 300, 400, 500, 600, 700, 800, 900, 1000, 1100, 1200, 1300, 1400, 1500, 1600, 1700,
              1800, 1850, 1900, 1950, 1980, 2000, 2010, 2019, 2050, 2100, 2200, 2500]
extra = [-650.3, 123.7, 1777.7]
lines = ["# Delta T reference epochs (s). Source: Morrison, Stephenson, Hohenkerk & Zawilski, figshare 10.6084/m9.figshare.30111661",
         "# (Table-DT-lod4500yrs.2020.txt, md5 870b2d17...) and 10.6084/m9.figshare.29920388 (Table-S15.2020.txt, md5 2c8057ab...),",
         "# fetched 2026-12-11. table_s/err_s: the authors' table row (blank if not a row); spline_s: Table S15 cubic evaluated here",
         "# in Python (blank outside -720..2019).",
         "# year,table_s,err_s,spline_s"]
for y in sorted(rows_years + extra):
    t = table.get(float(y))
    s = spline(y)
    lines.append(f"{y},{'' if t is None else t[0]},{'' if t is None else t[1]},{'' if s is None else f'{s:.4f}'}")
open(out, "w", newline="\n").write("\n".join(lines) + "\n")
print(len(lines) - 5)
