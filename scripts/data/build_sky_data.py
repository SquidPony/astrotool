"""Build AstroTool's bundled sky data from downloaded source files.

Usage: python -I scripts/data/build_sky_data.py <download-dir>

<download-dir> must contain (VizieR ASU-TSV, whole tables; the CfA mirror vizier.cfa.harvard.edu serves them too):
  hipmain.tsv   VizieR I/239/hip_main  (at least HIP, Vmag, B-V, SpType, HD); this script keeps Vmag < 6.6
  hip2.tsv      VizieR I/311/hip2      (_RAJ2000, _DEJ2000, HIP, Plx, pmRA, pmDE, Hpmag, B-V), epoch J2000 positions
                ?-source=I/311/hip2&-out.add=_RAJ2000,_DEJ2000&-oc.form=d&-out=HIP,Plx,pmRA,pmDE,Hpmag,B-V&-out.max=unlimited
  hip_noastro.tsv, tyc2_vt.tsv, suppl_1.tsv, bsc.tsv   for the bright stars that join cannot give: star_fallbacks.py
  gcvs.tsv      Mira variables are listed at their GCVS maximum, not Hipparcos's mean: star_fallbacks.py (kind 4)
  starnames.json, constellations.json, constellations.lines.json, constellations.bounds.json, messier.json
                from github.com/ofrohn/d3-celestial (BSD-3-Clause)

Writes:
  AstroTool.Core/Data/stars.csv        one row per star (embedded resource; C# is the single source of truth);
                                       then run extend_stars.py, build_tycho.py, add_radial_velocities.py (adds
                                       rv_kms), apply_binary_motions.py and, last, add_variable_stars.py (adds var)
  AstroTool.Core/Data/messier.csv      Messier objects
  AstroTool.Core/Data/deepsky.csv      OpenNGC objects to magnitude 12.5 plus all Messier/named ones (CC BY-SA 4.0)
  AstroTool/wwwroot/data/constellations.json   lines, boundaries and label points (render-only data)
"""
import csv
import json
import os
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))  # python -I leaves the script's folder off the path
import star_fallbacks  # noqa: E402

ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), "..", ".."))


def read_tsv(path):
    """VizieR ASU-TSV: '#' comments, then header, units, dashes, rows."""
    rows = []
    with open(path, encoding="utf-8") as f:
        lines = [l.rstrip("\n") for l in f if not l.startswith("#") and l.strip()]
    header = [h.strip() for h in lines[0].split("\t")]
    for l in lines[3:]:
        cells = [c.strip() for c in l.split("\t")]
        if len(cells) == len(header):
            rows.append(dict(zip(header, cells)))
    return rows


def ra_from_lon(lon):
    """d3-celestial stores RA as GeoJSON longitude in -180..180."""
    return lon % 360.0


# Corrections to the upstream sources (d3-celestial names, Hipparcos spectral types), checked against SIMBAD/IAU WGSN.
NAME_FIXES = {97804: "", 26221: ""}  # eta Aql was labelled Tarazed (that is gamma Aql); theta1 Ori C was "Becklin's Star"
NAME_FIXES[78727] = ""  # xi Sco was labelled Grafias, as zeta2 Sco (HIP 82729) already is; the IAU list has no name for it
SPTYPE_FIXES = {72105: "K0II-III+A2V"}  # epsilon Boo: Hipparcos field gave only "A0" (the companion)


LIMIT = star_fallbacks.NAKED_EYE_LIMIT  # V < this here; extend_stars.py adds the Hipparcos stars from here to V 8

FALLBACK_NOTE = (
    "# Hipparcos entries with no astrometric solution (plx_mas 0): position and motion from Tycho-2 (Hog et al. 2000,\n"
    "# VizieR I/259). Stars with no Hipparcos entry of their own (hip >= 1000000000 = 1e9 + ((TYC1 * 16384 + TYC2) * 4\n"
    "# + TYC3 - 1)): Tycho-2 astrometry; V, type, HD and designation from the Bright Star Catalogue (Hoffleit & Warren\n"
    "# 1991, V/50) where it lists them. See scripts/data/star_fallbacks.py.\n")


def main(src):
    all_rows = {int(r["HIP"]): r for r in read_tsv(os.path.join(src, "hipmain.tsv")) if r["Vmag"]}
    astro = {int(r["HIP"]): r for r in read_tsv(os.path.join(src, "hip2.tsv"))}
    # Mira variables at their GCVS maximum, not Hipparcos's mean (star_fallbacks.py, kind 4).
    maxima = star_fallbacks.mira_maxima(src, all_rows, astro)
    for hip, g in sorted(maxima.items(), key=lambda x: x[1]["max"]):
        print(f"  Mira at maximum: HIP {hip:6d} {g['name']:<10} V {g['max']:5.2f} (Hipparcos {all_rows[hip]['Vmag']})")
    all_rows = star_fallbacks.at_maximum(all_rows, maxima)
    main_rows = {hip: r for hip, r in all_rows.items() if float(r["Vmag"]) < LIMIT}
    names = json.load(open(os.path.join(src, "starnames.json"), encoding="utf-8"))

    out = []
    missing = 0
    for hip, m in main_rows.items():
        a = astro.get(hip)
        if a is None or not a["_RAJ2000"]:
            missing += 1  # no astrometric solution: star_fallbacks, below
            continue
        n = names.get(str(hip), {})
        bv = a["B-V"] or m["B-V"] or ""
        out.append([
            hip,
            f"{float(a['_RAJ2000']):.7f}",
            f"{float(a['_DEJ2000']):.7f}",
            a["pmRA"] or "0", a["pmDE"] or "0", a["Plx"] or "0",
            m["Vmag"], bv, SPTYPE_FIXES.get(hip, m["SpType"].strip()), m["HD"],
            NAME_FIXES.get(hip, (n.get("name") or "").strip()),
            (n.get("bayer") or "").strip(),
            (n.get("flam") or "").strip(),
            (n.get("c") or "").strip(),
        ])
    # The stars this join cannot give: Hipparcos entries with no astrometric solution, and stars not in Hipparcos.
    added = []
    tycho = star_fallbacks.load_tycho(src)
    out += star_fallbacks.hipparcos_without_astrometry(src, all_rows, out, LIMIT, names, NAME_FIXES, SPTYPE_FIXES,
                                                       tycho, added)
    solved = {hip: (float(a["_RAJ2000"]), float(a["_DEJ2000"]), float(all_rows[hip]["Vmag"]))
              for hip, a in astro.items() if a["_RAJ2000"] and hip in all_rows}
    out += star_fallbacks.not_in_hipparcos(src, out, all_rows, solved, tycho, added)
    for v, ident, row, why in sorted(added, key=lambda a: a[0]):
        label = " ".join(x for x in (row[10], row[11], row[12], row[13]) if x) or "-"
        print(f"  added V {v:5.2f} {ident:<18} HD {row[9] or '-':<7} {label:<14} {why}")
    out.sort(key=lambda r: float(r[6]))  # brightest first: renderers can stop early
    data_dir = os.path.join(ROOT, "AstroTool.Core", "Data")
    os.makedirs(data_dir, exist_ok=True)
    with open(os.path.join(data_dir, "stars.csv"), "w", encoding="utf-8", newline="\n") as f:
        f.write("# Hipparcos (ESA 1997, VizieR I/239) V mag/spectral type + Hipparcos new reduction (van Leeuwen 2007,\n")
        f.write("# VizieR I/311) astrometry at epoch J2000; names via d3-celestial starnames (BSD-3). See DECISIONS.md.\n")
        f.write(FALLBACK_NOTE)
        w = csv.writer(f, lineterminator="\n")
        w.writerow(["hip", "ra_deg", "dec_deg", "pmra_mas", "pmdec_mas", "plx_mas", "vmag", "bv", "sptype", "hd",
                    "name", "bayer", "flamsteed", "con"])
        w.writerows(out)
    print(f"stars: {len(out)} written; {missing} had no hip2 astrometry, {len(added)} added from the fallback sources")

    messier = json.load(open(os.path.join(src, "messier.json"), encoding="utf-8"))["features"]
    with open(os.path.join(data_dir, "messier.csv"), "w", encoding="utf-8", newline="\n") as f:
        f.write("# Messier catalogue facts via d3-celestial messier.json (BSD-3; data after SEDS/H. Frommert).\n")
        w = csv.writer(f, lineterminator="\n")
        w.writerow(["id", "ngc", "common", "type", "mag", "dim_arcmin", "ra_deg", "dec_deg"])
        for o in messier:
            p = o["properties"]
            lon, lat = o["geometry"]["coordinates"]
            w.writerow([p["name"], p.get("desig", ""), p.get("alt", ""), p.get("type", ""), p.get("mag", ""),
                        p.get("dim", ""), f"{ra_from_lon(lon):.4f}", f"{lat:.4f}"])
    print(f"messier: {len(messier)}")

    meta = {c["id"]: c for c in json.load(open(os.path.join(src, "constellations.json"), encoding="utf-8"))["features"]}
    lines = {c["id"]: c for c in json.load(open(os.path.join(src, "constellations.lines.json"), encoding="utf-8"))["features"]}
    bounds = {c["id"]: c for c in json.load(open(os.path.join(src, "constellations.bounds.json"), encoding="utf-8"))["features"]}

    def pts(seq):
        return [[round(ra_from_lon(lon), 3), round(lat, 3)] for lon, lat in seq]

    # Tie constellation-figure vertices to their stars (nearest catalogue star within 0.15 deg), so figures follow
    # proper motion at other epochs. Grid index on 1-degree cells for speed.
    import math
    grid = {}
    for r in out:
        ra, dec = float(r[1]), float(r[2])
        grid.setdefault((int(dec + 90), int(ra) % 360), []).append((ra, dec, r[0]))

    def nearest_hip(ra, dec):
        best, best_d = None, 0.15
        for dd in (-1, 0, 1):
            for dr in (-1, 0, 1):
                for sra, sdec, hip in grid.get((int(dec + 90) + dd, (int(ra) + dr) % 360), []):
                    d = math.degrees(math.acos(max(-1, min(1, math.sin(math.radians(dec)) * math.sin(math.radians(sdec)) +
                        math.cos(math.radians(dec)) * math.cos(math.radians(sdec)) * math.cos(math.radians(ra - sra))))))
                    if d < best_d:
                        best, best_d = hip, d
        return best

    def line_pts(seq):
        res = []
        for lon, lat in seq:
            ra = ra_from_lon(lon)
            hip = nearest_hip(ra, lat)
            res.append([round(ra, 3), round(lat, 3)] + ([hip] if hip else []))
        return res

    cons = []
    for cid, c in sorted(meta.items()):
        if cid not in lines:
            continue  # e.g. Serpens halves share one entry
        p = c["properties"]
        lon, lat = c["geometry"]["coordinates"]
        g = bounds.get(cid, {}).get("geometry")
        rings = []
        if g:
            polys = g["coordinates"] if g["type"] == "MultiPolygon" else [g["coordinates"]]
            for poly in polys:
                rings.extend(pts(r) for r in poly)
        cons.append({
            "id": cid, "name": p["name"], "gen": p.get("gen", ""), "rank": int(p.get("rank", 3)),
            "label": [round(ra_from_lon(lon), 3), round(lat, 3)],
            "lines": [line_pts(l) for l in lines[cid]["geometry"]["coordinates"]],
            "bounds": rings,
        })
    web = os.path.join(ROOT, "AstroTool", "wwwroot", "data")
    os.makedirs(web, exist_ok=True)
    with open(os.path.join(web, "constellations.json"), "w", encoding="utf-8", newline="\n") as f:
        json.dump({"source": "d3-celestial (BSD-3-Clause, (c) 2015 Olaf Frohn): IAU figures; boundaries Davenhall & Leggett 1989",
                   "constellations": cons}, f, ensure_ascii=False, separators=(",", ":"))
    print(f"constellations: {len(cons)}")
    build_deepsky(src)


DSO_TYPES = {
    "G": "g", "GPair": "g", "GTrpl": "g", "GGroup": "g", "OCl": "oc", "GCl": "gc", "Cl+N": "cln", "PN": "pn",
    "HII": "en", "EmN": "en", "Neb": "bn", "RfN": "rn", "SNR": "snr", "*Ass": "as", "Nova": "nova",
}


def sexa(text, hours):
    sign = -1 if text.strip().startswith("-") else 1
    parts = [float(p) for p in text.strip().lstrip("+-").split(":")]
    v = parts[0] + parts[1] / 60 + (parts[2] if len(parts) > 2 else 0) / 3600
    return sign * v * (15 if hours else 1)


def build_deepsky(src):
    rows = []
    for name in ("NGC.csv", "addendum.csv"):
        path = os.path.join(src, name)
        if not os.path.exists(path):
            return
        with open(path, encoding="utf-8") as f:
            for r in csv.DictReader(f, delimiter=";"):
                t = DSO_TYPES.get(r["Type"])
                if not t or not r["RA"] or not r["Dec"]:
                    continue
                mag = r["V-Mag"] or r["B-Mag"]
                messier = f"M{int(r['M'])}" if r["M"] else ""
                common = (r["Common names"] or "").split(",")[0].strip()
                magv = float(mag) if mag else None
                if not (messier or common or (magv is not None and magv <= 12.5)):
                    continue
                ident = r["Name"]
                if ident.startswith(("NGC", "IC")):
                    prefix = "NGC" if ident.startswith("NGC") else "IC"
                    ident = f"{prefix} {ident[len(prefix):].lstrip('0')}"
                rows.append([ident, messier, common, t, mag, r["MajAx"], r["MinAx"], r["PosAng"],
                             f"{sexa(r['RA'], True):.5f}", f"{sexa(r['Dec'], False):.5f}"])
    data_dir = os.path.join(ROOT, "AstroTool.Core", "Data")
    with open(os.path.join(data_dir, "deepsky.csv"), "w", encoding="utf-8", newline="\n") as f:
        f.write("# From OpenNGC by Mattia Verga (https://github.com/mattiaverga/OpenNGC), CC BY-SA 4.0.\n")
        f.write("# Adapted (filtered, reformatted) by AstroTool; this file is shared under CC BY-SA 4.0.\n")
        w = csv.writer(f, lineterminator="\n")
        w.writerow(["id", "messier", "common", "type", "mag", "maj_arcmin", "min_arcmin", "pa_deg", "ra_deg", "dec_deg"])
        w.writerows(rows)
    print(f"deepsky: {len(rows)} (messier {sum(1 for r in rows if r[1])})")


if __name__ == "__main__":
    main(sys.argv[1])
