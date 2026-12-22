"""Build AstroTool's faint-star file (V about 8 to 10) from the Tycho-2 Catalogue.

Usage: python -I scripts/data/build_tycho.py <download-dir>

Source: The Tycho-2 Catalogue of the 2.5 Million Brightest Stars, Hog E., Fabricius C., Makarov V.V., Urban S.,
Corbin T., Wycoff G., Bastian U., Schwekendiek P., Wicenec A., Astron. Astrophys. 355, L27 (2000); CDS VizieR I/259.
Observations: ESA's Hipparcos satellite (star mapper). Credit: ESA. Licence: CC BY-NC 3.0 IGO (stated in the
catalogue's ReadMe at CDS and on https://www.cosmos.esa.int/web/hipparcos/catalogues): non-commercial use only.

<download-dir> must hold these VizieR ASU-TSV answers (one polite request each; the CfA mirror
https://vizier.cfa.harvard.edu/viz-bin/asu-tsv serves the same tables as CDS; about 58 MB in all, not kept in the repo):
  tyc2_vt.tsv    ?-source=I/259/tyc2&-out=TYC1,TYC2,TYC3,pflag,RAmdeg,DEmdeg,pmRA,pmDE,BTmag,VTmag,HIP,CCDM,
                 RA(ICRS),DE(ICRS),posflg,prox&VTmag=<10.4&-out.max=unlimited
  suppl_1.tsv    ?-source=I/259/suppl_1&-out.all&-out.max=unlimited
(Stars with no VT cannot be given a V magnitude and are left out: 2 in the main catalogue brighter than BT 11.5.)

What this does (the changes made to the source, as the licence asks to be stated):
  1. Leaves out every star whose Hipparcos number is already in AstroTool.Core/Data/stars.csv (the app draws those
     from Hipparcos, with Hipparcos astrometry; a wide companion that shares the number but is a star of its own
     stays: star_fallbacks.wide_components), every star stars.csv has under its Tycho-2 name (bright stars that
     are not in Hipparcos: scripts/data/star_fallbacks.py), every star within 3 arcsec of a stars.csv star that is
     brighter or no more than 0.3 mag fainter (a component of it: the stars.csv magnitude is the combined light),
     and every star with no VT magnitude.
  2. Johnson V = VT - 0.090 (BT - VT) and B-V = 0.850 (BT - VT): the catalogue's own approximate relation (ReadMe
     note 7; ESA SP-1200 vol. 1 sect. 1.3). With no BT: V = VT (or Hp, supplement-1 flag H), colour unknown.
     Keeps V_MIN <= V < V_LIMIT.
  3. Position: the catalogue's mean position at epoch J2000 (ICRS). Stars without one (pflag X) keep the observed
     position (epoch about 1991.5) and no proper motion. Supplement-1 positions (epoch J1991.25) are moved to
     J2000 with their proper motion where they have one.
  4. Packs the result, 10 bytes a star (below): positions to a fraction of an arcsecond, V to 0.01 mag, B-V to
     0.02 mag, proper motion to about 5 %. Everything else in the catalogue (errors, epochs, flags) is dropped.

Writes AstroTool/wwwroot/data/tycho2.bin (little-endian):
  ASCII header (format line, then attribution and licence), padded with spaces, ended by one zero byte; the data
  starts at the next byte, a multiple of 4 from the start of the file.
  Directory: 9537 tiles, tile t = GSC region t+1 = the first number of a TYC name. 16 bytes each:
     float32 ra0, float32 dec0 (degrees), uint16 raSpan, uint16 decSpan (0.01 degree), uint16 count, uint16 0.
  Then six columns, each `stars` long, tiles one after another, within a tile brightest first:
     uint16 x     RA  = ra0 + x / 65535 * raSpan / 100   (mod 360)
     uint16 y     Dec = dec0 + y / 65535 * decSpan / 100
     uint16 id    TYC2 * 4 + (TYC3 - 1)
     uint16 mc    low 9 bits: V = vmin + 0.01 * (mc & 511); high 7 bits: B-V = -0.50 + 0.02 * (mc >> 9), 127 = unknown
     int8   pmRA, int8 pmDec    proper motion in RA*cos(Dec) and Dec = sign(c) * c*c * 0.25 mas/yr
The derived file is shared under the same licence as the source (CC BY-NC 3.0 IGO).
"""
import csv
import math
import os
import struct
import sys
from array import array

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))  # python -I leaves the script's folder off the path
from star_fallbacks import COMPONENT_ARCSEC, COMPONENT_MAG, TYC_ID_BASE, load_tycho, tyc_id, wide_components  # noqa: E402

ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), "..", ".."))
OUT = os.path.join(ROOT, "AstroTool", "wwwroot", "data", "tycho2.bin")
STARS_CSV = os.path.join(ROOT, "AstroTool.Core", "Data", "stars.csv")

TILES = 9537
V_MIN = 4.90     # magnitude code 0 (9 bits reach V 10.01); the few brighter stars not in stars.csv are listed and left out
V_LIMIT = 10.00  # V < this
PM_K = 0.25      # mas/yr; proper motion = sign(c) * c^2 * PM_K
SUPPL_EPOCH_TO_J2000 = 2000.0 - 1991.25


def read_tsv(path):
    """Rows of a VizieR TSV as dicts of stripped strings."""
    with open(path, encoding="utf-8") as f:
        lines = [l.rstrip("\n") for l in f if not l.startswith("#") and l.strip()]
    header = [h.strip() for h in lines[0].split("\t")]
    for l in lines[3:]:
        cells = l.split("\t")
        if len(cells) == len(header):
            yield {h: c.strip() for h, c in zip(header, cells)}


def f32(x):
    return struct.unpack("<f", struct.pack("<f", x))[0]


def f32_at_or_below(x):
    y = f32(x)
    while y > x:
        y = f32(y - abs(y) * 1e-7 - 1e-7)
    return y


def pm_code(pm):
    c = int(round(math.sqrt(abs(pm) / PM_K)))
    return max(-127, min(127, c if pm >= 0 else -c))


def sep_arcsec(ra1, dec1, ra2, dec2):
    d = math.radians(dec1 - dec2)
    a = math.radians(ra1 - ra2) * math.cos(math.radians((dec1 + dec2) / 2))
    return math.hypot(d, a) * 206264.806


def main(src):
    # Stars the app already has (Hipparcos): never repeated here.
    have, bright = set(), {}
    with open(STARS_CSV, encoding="utf-8") as f:
        rows = [r for r in csv.reader(f) if r and not r[0].startswith("#")][1:]
    for r in rows:
        have.add(int(r[0]))
        ra, dec = float(r[1]), float(r[2])
        bright.setdefault((int(ra * 20), int((dec + 90) * 20)), []).append((ra, dec, float(r[6]), int(r[0])))

    # Wide companions that carry a stars.csv star's Hipparcos number but are stars of their own: kept.
    listed = {int(r[0]): (float(r[1]), float(r[2]), float(r[6])) for r in rows if int(r[0]) < TYC_ID_BASE}
    separate = {t["tyc"] for t in wide_components(load_tycho(src, only_hips=listed), listed)}

    stats = dict(main=0, suppl=0, in_stars_csv=0, wide_companions_kept=0, in_stars_csv_by_tyc_name=0, component_of_a_stars_csv_star=0, no_vt=0,
                 too_faint=0, too_bright=0, no_mean_pos=0, no_colour=0, pm_clamped=0, bv_clamped=0, hip_kept=0)
    tiles = [[] for _ in range(TILES)]
    brights, merged = [], []

    def take(tyc1, tyc2, tyc3, ra, dec, pmra, pmdec, vt, bt, hip, v_is_hp=False):
        if hip and hip in have and (tyc1, tyc2, tyc3) not in separate:
            stats["in_stars_csv"] += 1
            return False
        if tyc_id(tyc1, tyc2, tyc3) in have:
            stats["in_stars_csv_by_tyc_name"] += 1
            return False
        if vt is None:
            stats["no_vt"] += 1
            return False
        if bt is None or v_is_hp:
            v, bv = vt, None
        else:
            v, bv = vt - 0.090 * (bt - vt), 0.850 * (bt - vt)
        mag = int(round((v - V_MIN) / 0.01))
        if v >= V_LIMIT or mag > 511:
            stats["too_faint"] += 1
            return False
        cx, cy = int((ra % 360.0) * 20), int((dec + 90) * 20)
        for dx in (-1, 0, 1):
            for dy in (-1, 0, 1):
                for (bra, bdec, bv_, bhip) in bright.get((cx + dx, cy + dy), ()):
                    if bv_ <= v + COMPONENT_MAG and sep_arcsec(ra, dec, bra, bdec) < COMPONENT_ARCSEC:
                        stats["component_of_a_stars_csv_star"] += 1
                        merged.append((v, f"TYC {tyc1}-{tyc2}-{tyc3}", hip, sep_arcsec(ra, dec, bra, bdec), bhip, bv_))
                        return False
        if mag < 0:
            stats["too_bright"] += 1
            brights.append((v, f"TYC {tyc1}-{tyc2}-{tyc3}", hip, ra, dec))
            return False
        if bv is None:
            stats["no_colour"] += 1
            bvb = 127
        else:
            bvb = int(round((bv + 0.5) / 0.02))
            if not 0 <= bvb <= 126:
                stats["bv_clamped"] += 1
                bvb = max(0, min(126, bvb))
        ca, cd = pm_code(pmra), pm_code(pmdec)
        if abs(pmra) > 127 * 127 * PM_K + 30 or abs(pmdec) > 127 * 127 * PM_K + 30:
            stats["pm_clamped"] += 1
        if hip:
            stats["hip_kept"] += 1
        if hip in have:
            stats["wide_companions_kept"] += 1
            print(f"  wide companion kept: TYC {tyc1}-{tyc2}-{tyc3} V {v:.2f}, of HIP {hip} V {listed[hip][2]:.2f}")
        assert 1 <= tyc1 <= TILES and 1 <= tyc2 < 16384 and 1 <= tyc3 <= 4
        tiles[tyc1 - 1].append((mag, tyc2 * 4 + tyc3 - 1, ra % 360.0, dec, bvb, ca, cd))
        return True

    def num(s):
        return float(s) if s else None

    for r in read_tsv(os.path.join(src, "tyc2_vt.tsv")):
        hip = int(r["HIP"]) if r["HIP"] else 0
        if r["pflag"] == "X" or not r["RAmdeg"]:
            ra, dec, pmra, pmdec = float(r["RA(ICRS)"]), float(r["DE(ICRS)"]), 0.0, 0.0
            mean = False
        else:
            ra, dec, pmra, pmdec = float(r["RAmdeg"]), float(r["DEmdeg"]), num(r["pmRA"]) or 0.0, num(r["pmDE"]) or 0.0
            mean = True
        if take(int(r["TYC1"]), int(r["TYC2"]), int(r["TYC3"]), ra, dec, pmra, pmdec, num(r["VTmag"]), num(r["BTmag"]), hip):
            stats["main"] += 1
            if not mean:
                stats["no_mean_pos"] += 1

    for r in read_tsv(os.path.join(src, "suppl_1.tsv")):
        hip = int(r["HIP"]) if r["HIP"] else 0
        ra, dec = float(r["RA(ICRS)"]), float(r["DE(ICRS)"])
        pmra, pmdec = num(r["pmRA"]) or 0.0, num(r["pmDE"]) or 0.0
        dec += pmdec * SUPPL_EPOCH_TO_J2000 / 3.6e6
        ra += pmra * SUPPL_EPOCH_TO_J2000 / 3.6e6 / max(1e-6, math.cos(math.radians(dec)))
        vt = None if r["mflag"] == "B" else num(r["VTmag"])
        if take(int(r["TYC1"]), int(r["TYC2"]), int(r["TYC3"]), ra, dec, pmra, pmdec, vt, num(r["BTmag"]), hip,
                v_is_hp=r["mflag"] == "H"):
            stats["suppl"] += 1

    for m in sorted(merged):
        print(f"  component of a stars.csv star, left out: {m[1]} V {m[0]:.2f} HIP {m[2] or '-'}, {m[3]:.1f} arcsec from "
              f"{m[4]} V {m[5]:.2f}")
    # What is left within 3 arcsec of a stars.csv star: brighter than it by more than 0.3 mag (it stays).
    near = 0
    for ti, t in enumerate(tiles):
        for (mag, sid, ra, dec, *_rest) in t:
            cx, cy = int(ra * 20), int((dec + 90) * 20)
            for dx in (-1, 0, 1):
                for dy in (-1, 0, 1):
                    for (bra, bdec, bv, bhip) in bright.get((cx + dx, cy + dy), ()):
                        if sep_arcsec(ra, dec, bra, bdec) < 3.0:
                            near += 1
                            print(f"  near a stars.csv star: TYC {ti + 1}-{sid >> 2}-{(sid & 3) + 1} V {V_MIN + mag * 0.01:.2f}, "
                                  f"{sep_arcsec(ra, dec, bra, bdec):.1f} arcsec from HIP {bhip} V {bv:.2f}")
    stats["within_3_arcsec_of_a_stars_csv_star"] = near

    total = sum(len(t) for t in tiles)
    directory = bytearray()
    xs, ys, ids = array("H"), array("H"), array("H")
    mcs = array("H")
    pma, pmd = array("b"), array("b")
    worst = 0.0
    hist = [0] * 512
    for t in tiles:
        if not t:
            directory += struct.pack("<ffHHHH", 0.0, 0.0, 0, 0, 0, 0)
            continue
        t.sort()
        assert len(t) < 65536
        # The shortest arc of right ascension that holds the tile's stars (it may run through 0h).
        ras = sorted(s[2] for s in t)
        gap, start = 360.0 - (ras[-1] - ras[0]), ras[0]
        for a, b in zip(ras, ras[1:]):
            if b - a > gap:
                gap, start = b - a, b
        ra0 = f32_at_or_below(start - 1e-4)
        if ra0 < 0:
            ra0 = f32_at_or_below(ra0 + 360.0)
        dec0 = f32_at_or_below(min(s[3] for s in t) - 1e-4)
        ra_span = min(36000, int(math.ceil(max((s[2] - ra0) % 360.0 for s in t) * 100)) + 1)
        dec_span = int(math.ceil((max(s[3] for s in t) - dec0) * 100)) + 1
        directory += struct.pack("<ffHHHH", ra0, dec0, ra_span, dec_span, len(t), 0)
        for (mag, sid, ra, dec, bvb, ca, cd) in t:
            x = int(round((ra - ra0) % 360.0 / (ra_span / 100.0) * 65535))
            y = int(round((dec - dec0) / (dec_span / 100.0) * 65535))
            assert 0 <= x <= 65535 and 0 <= y <= 65535, (ra, dec, ra0, dec0, ra_span, dec_span)
            back_ra = (ra0 + x / 65535 * ra_span / 100.0) % 360.0
            back_dec = dec0 + y / 65535 * dec_span / 100.0
            worst = max(worst, sep_arcsec(ra, dec, back_ra, back_dec))
            xs.append(x); ys.append(y); ids.append(sid); mcs.append(mag | bvb << 9); pma.append(ca); pmd.append(cd)
            hist[mag] += 1

    if sys.byteorder != "little":
        for a in (xs, ys, ids, mcs):
            a.byteswap()
    head = (
        f"ASTROTOOL-TYCHO2 1 tiles={TILES} stars={total} vmin={V_MIN:.2f} vstep=0.01 bv0=-0.50 bvstep=0.02 pmk={PM_K}\n"
        f"Stars of V {V_MIN:.1f} to {V_LIMIT:.1f} that are not in AstroTool's Hipparcos list.\n"
        "Adapted from: The Tycho-2 Catalogue (Hog E., Fabricius C., Makarov V.V., Urban S., Corbin T., Wycoff G.,\n"
        "Bastian U., Schwekendiek P., Wicenec A., 2000, Astron. Astrophys. 355, L27), CDS VizieR I/259. Credit: ESA.\n"
        "Licence: CC BY-NC 3.0 IGO (https://creativecommons.org/licenses/by-nc/3.0/igo/). Non-commercial use only.\n"
        "Changes: selection by magnitude, stars of the app's own list and their components left out, V and B-V from\n"
        "BT and VT, positions at epoch J2000, values rounded and packed. See scripts/data/build_tycho.py.\n"
        "This adapted file is shared under the same licence.\n"
    ).encode("ascii")
    head += b" " * ((-(len(head) + 1)) % 4) + b"\0"
    assert len(head) % 4 == 0
    blob = head + bytes(directory) + xs.tobytes() + ys.tobytes() + ids.tobytes() + mcs.tobytes() \
        + pma.tobytes() + pmd.tobytes()
    assert len(blob) == len(head) + 16 * TILES + 10 * total
    with open(OUT, "wb") as f:
        f.write(blob)

    print(f"wrote {OUT}: {len(blob):,} bytes, {total:,} stars")
    for k, v in stats.items():
        print(f"  {k}: {v:,}")
    counts = [len(t) for t in tiles]
    print(f"  tiles with stars: {sum(1 for c in counts if c):,}; most in one tile: {max(counts)}")
    print(f"  worst position rounding: {worst:.3f} arcsec")
    cum = 0
    for i, n in enumerate(hist):
        cum += n
        if i % 50 == 9 or i == 511:
            print(f"  V <= {V_MIN + 0.01 * i:.2f}: {cum:,}")
    if brights:
        print(f"  brighter than V {V_MIN} and not in stars.csv (left out): {len(brights)}")
        for b in sorted(brights)[:40]:
            print(f"    V {b[0]:.2f} {b[1]} HIP {b[2] or '-'} at {b[3]:.4f} {b[4]:+.4f}")


if __name__ == "__main__":
    main(sys.argv[1])
