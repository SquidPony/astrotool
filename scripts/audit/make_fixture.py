import sys, os
src, dst = sys.argv[1], sys.argv[2]
names = {"10": "Sun", "301": "Moon", "199": "Mercury", "299": "Venus", "4": "Mars", "5": "Jupiter", "6": "Saturn", "7": "Uranus", "8": "Neptune", "9": "Pluto"}
out = ["# JPL Horizons (DE441), geocentric, TT instants. Fetched 2026-12-11. See README.md.",
       "# body,jd_tt,astrometric_ra_deg,astrometric_dec_deg,apparent_ra_deg,apparent_dec_deg  (Moon rows: + geometric ICRF x,y,z au)"]
vec = {}
for line in open(os.path.join(src, "vec-301.csv")):
    c = [x.strip() for x in line.split(",")]
    vec[c[0]] = c[2:5]
for bid, name in names.items():
    for line in open(os.path.join(src, f"obs-{bid}.csv")):
        c = [x.strip() for x in line.split(",")]
        jd = c[0]
        row = [name, jd, c[3], c[4], c[5], c[6]]
        if name == "Moon":
            row += vec[jd]
        out.append(",".join(row))
open(dst, "w", newline="\n").write("\n".join(out) + "\n")
print(len(out))
