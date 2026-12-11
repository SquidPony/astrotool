"""Bright stars that the Hipparcos join (I/239 magnitudes + I/311 astrometry) cannot give, for stars.csv.

Used by build_sky_data.py (V < 6.6), extend_stars.py (V 6.6 to 8) and build_tycho.py. Three kinds of star are missing
from that join:

1. Hipparcos entries with no astrometric solution. 263 entries of the Hipparcos Catalogue (ESA 1997, I/239) have a
   magnitude but no position, parallax or proper motion: components of double and multiple systems the reduction
   could not solve (xi UMa, xi Sco ...). The new reduction (van Leeuwen 2007, I/311) leaves all 263 out.
   Such an entry is looked for in the Tycho-2 Catalogue (Hog et al. 2000, I/259): the nearest Tycho-2 star that
   has no Hipparcos number of its own, within 15 arcsec of the entry's identifier position (I/239 fields
   RAhms/DEdms, epoch J1991.25; the Tycho-2 star is taken back to that epoch first). Found: position (J2000) and
   proper motion from Tycho-2, no parallax; B-V, spectral type and HD from I/239. V is the I/239 value when it
   agrees within 0.3 mag with Tycho-2 (V = VT - 0.090 (BT - VT), the light of components within 3 arcsec added
   up); otherwise Tycho-2's, because the I/239 magnitude of an unsolved entry is often the blended light of the
   entry and a neighbour 10 to 20 arcsec away that has its own entry (94 Aqr B is listed at V 5.19, which is A).
   Not found in Tycho-2: left out; those are such blended companions, and nothing gives their own brightness.

2. Stars that are not in Hipparcos at all (gamma1 Vel, eta Car, the fifth-magnitude star beside Acrux ...): mostly
   companions of brighter stars, less than a few arcminutes away. Every Tycho-2 star with no Hipparcos number that
   is brighter than V 6.6, or that is a Bright Star Catalogue star (Hoffleit & Warren 1991, V/50), is taken:
   position and proper motion from Tycho-2; V, B-V, spectral type, HD number and Bayer/Flamsteed designation from
   the Bright Star Catalogue where it lists the star (within 6 arcsec and 1 mag), else V = VT - 0.090 (BT - VT) and
   B-V = 0.850 (BT - VT) (Tycho-2 ReadMe note 7), as build_tycho.py does. A Tycho-2 star within 3 arcsec of a
   Hipparcos star that is brighter (or within 0.3 mag) is a component of it and is not added: the Hipparcos V is
   the combined light. A designation another star of the list already carries is not repeated.
   These rows have no Hipparcos number: the first column holds TYC_ID_BASE + a packed Tycho-2 name instead
   (tyc_id below; CatalogStar in SkyCatalog.cs unpacks it).

3. Wide companions inside one Hipparcos entry (Mizar B, 14 arcsec from Mizar A and under the same number HIP 65378;
   p Eri B; one star of phi2 Cnc). The main catalogue row is one star, and for these its V is that star's alone.
   Tycho-2 lists the components separately under the same Hipparcos number. A component 5 arcsec or more from the
   entry's position is taken as a star of its own when the entry's V is nearer, by 0.1 mag or more, to the V of
   the Tycho-2 component at its position than to the summed light of all the entry's Tycho-2 components. Brighter
   than V 6.6 it gets a row like kind 2 (Tycho-2 astrometry, Tycho-2 name as id); fainter, build_tycho.py keeps
   it in tycho2.bin. Closer than 5 arcsec, or where the entry's V is the summed light (most pairs under 10 arcsec:
   gamma Ari, gamma And, Castor), or where the companion is too faint to tell (under 0.1 mag of the sum), the
   pair stays one star.

Files in <download-dir> beyond the Hipparcos tables (VizieR ASU-TSV; CfA mirror vizier.cfa.harvard.edu/viz-bin/asu-tsv):
  hip_noastro.tsv  ?-source=I/239/hip_main&-out=HIP,RAhms,DEdms,Vmag,HD&RAICRS=%3D&-out.max=unlimited
                   (the entries with no astrometry: "RAICRS=%3D" is VizieR's test for an empty field)
  tyc2_vt.tsv, suppl_1.tsv   as for build_tycho.py
  bsc.tsv          ?-source=V/50/catalog&-out.add=_RAJ2000,_DEJ2000&-oc.form=d
                   &-out=HR,Name,DM,HD,SAO,ADS,VarID,Vmag,B-V,SpType,pmRA,pmDE,Dmag,Sep,MultID&-out.max=unlimited
  gcvs.tsv         ?-source=B/gcvs/gcvs_cat&-out=GCVS,RAJ2000,DEJ2000,u_DEJ2000,VarType,l_magMax,magMax,u_magMax,
                   l_Min1,Min1,u_Min1,n_Min1,flt,Period,u_Period&magMax=%3C11&-out.max=unlimited
                   (General Catalogue of Variable Stars, GCVS 5.1, Samus et al. 2017, VizieR B/gcvs; 13,847 rows)

4. Mira variables (and the magnitude they are drawn at). The list has one magnitude per star. Hipparcos's V of a
   Mira is the mean of its measurements over three years, three to six magnitudes below the star at maximum: Mira
   itself is listed at 6.47, R Leo at 10.35, chi Cyg at 7.91, so R Leo, R Hya's peers and half a dozen more fell below
   the list's limits and the rest sat at the faint end, while the Bright Star Catalogue lists them as naked-eye
   stars. mira_maxima() below: a Hipparcos star that the GCVS lists as a Mira (type M) with a V maximum under
   VAR_MAX_LIMIT and that is matched to it (match_gcvs) gets the GCVS maximum as its V when that is brighter than
   Hipparcos's by MIRA_MIN_GAIN or more. The maximum is the brightest the GCVS gives, not a typical one: the star at
   its best, which is when anyone saw it. The add_variable_stars.py column says so on the star's sheet. Other
   variables keep Hipparcos's V (T CrB, a recurrent nova of V 2.0 at outburst and 10 between, stays in tycho2.bin).
"""
import math
import os
import re

TYC_ID_BASE = 1_000_000_000   # first column of stars.csv at or above this: a packed Tycho-2 name, not a HIP number
NAKED_EYE_LIMIT = 6.6         # build_sky_data.py's limit; Tycho-only stars fainter than this stay in tycho2.bin
IDENT_EPOCH_TO_J2000 = 2000.0 - 1991.25
COMPONENT_ARCSEC = 3.0        # closer than this to a star of the list: a component of it, not another star
COMPONENT_MAG = 0.3           # ... unless it is brighter than that star by more than this
WIDE_ARCSEC = 5.0             # a component of a Hipparcos entry this far from it can be a star of its own (kind 3)

GREEK = {
    "Alp": "α", "Bet": "β", "Gam": "γ", "Del": "δ", "Eps": "ε", "Zet": "ζ", "Eta": "η", "The": "θ", "Iot": "ι",
    "Kap": "κ", "Lam": "λ", "Mu": "μ", "Nu": "ν", "Xi": "ξ", "Omi": "ο", "Pi": "π", "Rho": "ρ", "Sig": "σ",
    "Tau": "τ", "Ups": "υ", "Phi": "φ", "Chi": "χ", "Psi": "ψ", "Ome": "ω",
}


def tyc_id(tyc1, tyc2, tyc3):
    """The stars.csv id of a star with no Hipparcos number: fits a signed 32-bit integer."""
    return TYC_ID_BASE + (((tyc1 << 14) | tyc2) << 2 | (tyc3 - 1))


def tyc_name(star_id):
    n = star_id - TYC_ID_BASE
    return f"TYC {n >> 16}-{(n >> 2) & 16383}-{(n & 3) + 1}"


def read_tsv(path):
    """Rows of a VizieR ASU-TSV answer as dicts of stripped strings."""
    with open(path, encoding="utf-8") as f:
        lines = [l.rstrip("\n") for l in f if not l.startswith("#") and l.strip()]
    header = [h.strip() for h in lines[0].split("\t")]
    for l in lines[3:]:
        cells = l.split("\t")
        if len(cells) == len(header):
            yield {h: c.strip() for h, c in zip(header, cells)}


def sep_arcsec(ra1, dec1, ra2, dec2):
    d = math.radians(dec1 - dec2)
    a = math.radians((ra1 - ra2 + 180.0) % 360.0 - 180.0) * math.cos(math.radians((dec1 + dec2) / 2))
    return math.hypot(d, a) * 206264.806


class Grid:
    """Points on the sky in 0.05 degree cells, for searches of up to a few arcminutes."""

    def __init__(self):
        self.cells = {}

    def add(self, ra, dec, item):
        self.cells.setdefault((int(ra * 20), int((dec + 90) * 20)), []).append((ra, dec, item))

    def near(self, ra, dec, radius):
        """(separation in arcsec, item), nearest first."""
        out = []
        reach = int(radius / 180.0) + 1
        wide = int(reach / max(0.02, math.cos(math.radians(dec)))) + 1
        cx, cy = int(ra * 20), int((dec + 90) * 20)
        for dx in range(-wide, wide + 1):
            for dy in range(-reach, reach + 1):
                for (r, d, item) in self.cells.get(((cx + dx) % 7200, cy + dy), ()):
                    s = sep_arcsec(ra, dec, r, d)
                    if s <= radius:
                        out.append((s, item))
        out.sort(key=lambda x: x[0])
        return out


def sexa_deg(text, hours):
    sign = -1 if text.strip().startswith("-") else 1
    p = [float(x) for x in text.strip().lstrip("+-").split()]
    return sign * (p[0] + p[1] / 60 + p[2] / 3600) * (15 if hours else 1)


def load_tycho(src, vt_max=9.5, only_hips=None):
    """Tycho-2 stars (and supplement 1) with VT < vt_max: dicts with J2000 position, motion, derived V and B-V.

    only_hips: keep only the stars that carry one of these Hipparcos numbers.
    """
    def num(s):
        return float(s) if s else None

    stars = []
    for r in read_tsv(os.path.join(src, "tyc2_vt.tsv")):
        vt, bt = num(r["VTmag"]), num(r["BTmag"])
        if vt is None or vt >= vt_max:
            continue
        if only_hips is not None and (not r["HIP"] or int(r["HIP"]) not in only_hips):
            continue
        if r["pflag"] == "X" or not r["RAmdeg"]:
            ra, dec, pmra, pmdec = float(r["RA(ICRS)"]), float(r["DE(ICRS)"]), 0.0, 0.0
        else:
            ra, dec, pmra, pmdec = float(r["RAmdeg"]), float(r["DEmdeg"]), num(r["pmRA"]) or 0.0, num(r["pmDE"]) or 0.0
        stars.append(dict(tyc=(int(r["TYC1"]), int(r["TYC2"]), int(r["TYC3"])), hip=int(r["HIP"]) if r["HIP"] else 0,
                          ra=ra, dec=dec, pmra=pmra, pmdec=pmdec,
                          v=vt if bt is None else vt - 0.090 * (bt - vt), bv=None if bt is None else 0.850 * (bt - vt)))
    for r in read_tsv(os.path.join(src, "suppl_1.tsv")):
        vt, bt = (None if r["mflag"] == "B" else num(r["VTmag"])), num(r["BTmag"])
        if vt is None or vt >= vt_max:
            continue
        if only_hips is not None and (not r["HIP"] or int(r["HIP"]) not in only_hips):
            continue
        ra, dec = float(r["RA(ICRS)"]), float(r["DE(ICRS)"])
        pmra, pmdec = num(r["pmRA"]) or 0.0, num(r["pmDE"]) or 0.0
        dec += pmdec * IDENT_EPOCH_TO_J2000 / 3.6e6
        ra += pmra * IDENT_EPOCH_TO_J2000 / 3.6e6 / max(1e-6, math.cos(math.radians(dec)))
        hp = bt is None or r["mflag"] == "H"
        stars.append(dict(tyc=(int(r["TYC1"]), int(r["TYC2"]), int(r["TYC3"])), hip=int(r["HIP"]) if r["HIP"] else 0,
                          ra=ra % 360.0, dec=dec, pmra=pmra, pmdec=pmdec,
                          v=vt if hp else vt - 0.090 * (bt - vt), bv=None if hp else 0.850 * (bt - vt)))
    return stars


def bsc_designation(name):
    """Bright Star Catalogue name field ("53Xi  UMa", "Gam1Vel", "41    Aur") -> (bayer, flamsteed, constellation)."""
    m = re.match(r"^(\d+)?\s*([A-Z][a-z]{1,2})?\s*(\d)?\s*([A-Z][A-Za-z]{2})$", name.strip())
    if not m:
        return "", "", ""
    flam, letter, index, con = m.groups()
    bayer = GREEK.get(letter or "", "")
    if not bayer and not flam:
        return "", "", ""
    return (bayer + (index or "") if bayer else ""), flam or "", con


def fmt_pos(x):
    return f"{x:.7f}"


def summed(stars):
    return -2.5 * math.log10(sum(10 ** (-0.4 * t["v"]) for t in stars))


def wide_components(tycho, positions):
    """Kind 3 above: the Tycho-2 stars that carry a listed star's Hipparcos number but are a star of their own.

    positions: {HIP: (ra, dec, V)} as the list has them.
    """
    by = {}
    for t in tycho:
        if t["hip"] in positions:
            by.setdefault(t["hip"], []).append(t)
    out = []
    for hip, parts in sorted(by.items()):
        if len(parts) < 2:
            continue
        ra, dec, v = positions[hip]
        seps = [(sep_arcsec(ra, dec, t["ra"], t["dec"]), t) for t in parts]
        primary = [t for s, t in seps if s < COMPONENT_ARCSEC]
        if not primary or abs(v - summed(primary)) + 0.1 > abs(v - summed(parts)):
            continue  # no component at the entry's position, or the entry's V is (or may be) the summed light
        out += [dict(t, of_hip=hip) for s, t in seps if s >= WIDE_ARCSEC]
    return out


def load_bsc(src):
    bsc = Grid()
    for b in read_tsv(os.path.join(src, "bsc.tsv")):
        if b["_RAJ2000"] and b["Vmag"]:
            bsc.add(float(b["_RAJ2000"]), float(b["_DEJ2000"]), b)
    return bsc


def resolve_unsolved(src, hipmain, tycho):
    """Kind 1 above: {HIP: dict(ra, dec, pmra, pmdec, v, bv, tycs, note)} for the unsolved entries Tycho-2 has."""
    tgrid = Grid()
    for t in tycho:
        if not t["hip"]:
            tgrid.add(t["ra"], t["dec"], t)
    best = {}  # Tycho-2 name -> (separation, HIP): a Tycho-2 star goes to the nearest entry only
    cands = {}
    for r in read_tsv(os.path.join(src, "hip_noastro.tsv")):
        hip = int(r["HIP"])
        if hip not in hipmain or not hipmain[hip]["Vmag"]:
            continue
        ra91, dec91 = sexa_deg(r["RAhms"], True), sexa_deg(r["DEdms"], False)
        found = []
        for _, t in tgrid.near(ra91, dec91, 40.0):
            tdec = t["dec"] - t["pmdec"] * IDENT_EPOCH_TO_J2000 / 3.6e6
            tra = t["ra"] - t["pmra"] * IDENT_EPOCH_TO_J2000 / 3.6e6 / max(1e-6, math.cos(math.radians(tdec)))
            s = sep_arcsec(ra91, dec91, tra, tdec)
            if s < 15.0:
                found.append((s, t))
        if not found:
            continue
        s, t = min(found, key=lambda x: x[0])
        if t["tyc"] not in best or s < best[t["tyc"]][0]:
            best[t["tyc"]] = (s, hip)
        cands[hip] = (s, t)
    out = {}
    for hip, (s, t) in cands.items():
        if best[t["tyc"]][1] != hip:
            continue
        m = hipmain[hip]
        parts = [x for _, x in tgrid.near(t["ra"], t["dec"], COMPONENT_ARCSEC)]
        parts.sort(key=lambda x: x["v"])
        tv = -2.5 * math.log10(sum(10 ** (-0.4 * x["v"]) for x in parts))
        hv = float(m["Vmag"])
        names = " + ".join("TYC %d-%d-%d" % x["tyc"] for x in parts)
        if abs(hv - tv) <= 0.3:
            v, note = hv, f"V from I/239 (Tycho-2 gives {tv:.2f})"
        else:
            v, note = tv, f"V from Tycho-2: the I/239 value {hv:.2f} does not agree (blended light)"
        out[hip] = dict(ra=parts[0]["ra"], dec=parts[0]["dec"], pmra=parts[0]["pmra"], pmdec=parts[0]["pmdec"], v=v,
                        bv=parts[0]["bv"], tycs=[x["tyc"] for x in parts],
                        note=f"position from Tycho-2 {names} ({s:.1f} arcsec from the identifier position); {note}")
    return out


def hipparcos_without_astrometry(src, hipmain, rows, v_max, names=None, name_fixes=None, sptype_fixes=None,
                                 tycho=None, log=None):
    """stars.csv rows for Hipparcos entries of V < v_max with no astrometric solution (kind 1 above).

    hipmain: {HIP: I/239 row}. rows: the list so far. names: d3-celestial starnames (or None: no names).
    """
    tycho = tycho if tycho is not None else load_tycho(src)
    have = {int(r[0]) for r in rows}
    used_bayer = {(r[11], r[13]) for r in rows if r[11]}
    used_flam = {(r[12], r[13]) for r in rows if r[12]}
    bsc = load_bsc(src)
    out = []
    for hip, u in sorted(resolve_unsolved(src, hipmain, tycho).items()):
        if hip in have or u["v"] >= v_max:
            continue
        m = hipmain[hip]
        near = bsc.near(u["ra"], u["dec"], 6.0)
        n = (names or {}).get(str(hip), {})
        bayer, flam, con = (n.get("bayer") or "").strip(), (n.get("flam") or "").strip(), (n.get("c") or "").strip()
        if names is not None and not bayer and not flam and near:
            bayer, flam, bcon = bsc_designation(near[0][1]["Name"])
            bayer = "" if (bayer, bcon) in used_bayer else bayer
            flam = "" if (flam, bcon) in used_flam else flam
            con = bcon if bayer or flam else con
        bv = m["B-V"] or ("" if u["bv"] is None else f"{u['bv']:.3f}")
        out.append([hip, fmt_pos(u["ra"]), fmt_pos(u["dec"]), f"{u['pmra']:.2f}", f"{u['pmdec']:.2f}", "0",
                    f"{u['v']:.2f}", bv, (sptype_fixes or {}).get(hip, m["SpType"].strip()),
                    m["HD"] or (near[0][1]["HD"] if near else ""),
                    (name_fixes or {}).get(hip, (n.get("name") or "").strip()), bayer, flam, con])
        if log is not None:
            log.append((u["v"], f"HIP {hip}", out[-1],
                        "Hipparcos entry with no astrometric solution (absent from I/311); " + u["note"]))
    return out


def not_in_hipparcos(src, rows, hipmain, hip_positions, tycho=None, log=None):
    """stars.csv rows for Tycho-2 stars that have no Hipparcos entry of their own (kinds 2 and 3 above).

    rows: the list so far. hip_positions: {HIP: (ra, dec, V)} of every Hipparcos star that has astrometry, whatever
    its magnitude, so that a component of a star extend_stars.py adds later is not taken for a star of its own.
    """
    tycho = tycho if tycho is not None else load_tycho(src)
    have = Grid()
    for ra, dec, v in hip_positions.values():
        have.add(ra, dec, v)
    unsolved = resolve_unsolved(src, hipmain, tycho)
    spoken = {tyc for u in unsolved.values() for tyc in u["tycs"]}
    for u in unsolved.values():
        have.add(u["ra"], u["dec"], u["v"])
    used_bayer = {(r[11], r[13]) for r in rows if r[11]}
    used_flam = {(r[12], r[13]) for r in rows if r[12]}
    used_hd = {str(r[9]).strip() for r in rows if r[9]}
    bsc = load_bsc(src)
    out, taken_hr = [], set()
    candidates = [t for t in tycho if not t["hip"] and t["tyc"] not in spoken] + wide_components(tycho, hip_positions)
    for t in sorted(candidates, key=lambda t: t["v"]):
        if any(v <= t["v"] + COMPONENT_MAG for _, v in have.near(t["ra"], t["dec"], COMPONENT_ARCSEC)):
            continue  # a component of a star the list already has
        b = None
        for s, cand in bsc.near(t["ra"], t["dec"], 6.0):
            # The catalogue star is this one unless a Hipparcos star lies as close to its position.
            # (and unless the magnitudes are a magnitude apart: then it is a neighbour of the catalogue's star).
            if (cand["HR"] not in taken_hr and abs(float(cand["Vmag"]) - t["v"]) < 1.0
                    and not have.near(float(cand["_RAJ2000"]), float(cand["_DEJ2000"]), max(s, 3.0))):
                b = cand
            break
        if b is None and t["v"] >= NAKED_EYE_LIMIT:
            continue
        v, bv = t["v"], t["bv"]
        sptype = hd = bayer = flam = con = ""
        note = "V and B-V from Tycho-2 BT, VT"
        if b is not None:
            taken_hr.add(b["HR"])
            v = float(b["Vmag"])
            bv = float(b["B-V"]) if b["B-V"] else bv
            sptype = b["SpType"].strip()
            hd = b["HD"] if b["HD"] not in used_hd else ""
            bayer, flam, con = bsc_designation(b["Name"])
            if bayer and (bayer, con) in used_bayer:
                bayer = ""
            if flam and (flam, con) in used_flam:
                flam = ""
            if not bayer and not flam:
                con = ""
            note = f"V, B-V, type and designation from the Bright Star Catalogue (HR {b['HR']}; Tycho-2 gives V {t['v']:.2f})"
        if hd:
            used_hd.add(hd)
        if bayer:
            used_bayer.add((bayer, con))
        if flam:
            used_flam.add((flam, con))
        out.append([tyc_id(*t["tyc"]), fmt_pos(t["ra"]), fmt_pos(t["dec"]), f"{t['pmra']:.2f}", f"{t['pmdec']:.2f}", "0",
                    f"{v:.2f}", "" if bv is None else f"{bv:.3f}", sptype, hd, "", bayer, flam, con])
        have.add(t["ra"], t["dec"], v)
        if log is not None:
            kind = (f"a component inside the entry HIP {t['of_hip']}, whose V is the other star's alone" if "of_hip" in t
                    else "not in Hipparcos")
            log.append((v, "TYC %d-%d-%d" % t["tyc"], out[-1], f"{kind}; position and proper motion from Tycho-2; {note}"))
    return out


# ---------- variable stars (kind 4 in the docstring; the var column: add_variable_stars.py) ----------

VAR_MAX_LIMIT = 8.0    # stars.csv's limit: a Mira brighter than this at maximum is in the list
MIRA_MIN_GAIN = 1.0    # drawn at maximum when that is at least this much brighter than Hipparcos's V
GCVS_RADIUS = 15.0     # arcsec: a GCVS entry farther than this from a star of the list is not that star
GCVS_SAME_PLACE = 2.0  # arcsec: closer than this, a GCVS entry in another band (B, R, K ...) is taken as the star
GCVS_V_BANDS = {"V", "Hp", "v", "vis", "VT"}
GCVS_GREEK = {
    "alf": "α", "bet": "β", "gam": "γ", "del": "δ", "eps": "ε", "zet": "ζ", "eta": "η", "tet": "θ", "iot": "ι",
    "kap": "κ", "lam": "λ", "mu.": "μ", "nu.": "ν", "ksi": "ξ", "omi": "ο", "pi.": "π", "rho": "ρ", "sig": "σ",
    "tau": "τ", "ups": "υ", "phi": "φ", "khi": "χ", "psi": "ψ", "ome": "ω",
}


def gcvs_name(name):
    """'omi Cet' -> 'ο Cet', 'V0973 Cyg' -> 'V973 Cyg', 'alf02 CVn' -> 'α2 CVn'."""
    p = name.split()
    if len(p) != 2:
        return " ".join(p)
    star, con = p
    for k, g in GCVS_GREEK.items():
        if star.startswith(k):
            star = g + star[len(k):].lstrip("0")
            break
    m = re.match(r"^V0*(\d+)$", star)
    if m:
        star = "V" + m.group(1)
    return f"{star} {con}"


def _num(text):
    return float(text) if text else None


def load_gcvs(src):
    """GCVS entries with a position and a maximum: dicts with ra, dec (J2000 degrees), name, type, max, min (None if
    not given), amplitude (True when the GCVS gives an amplitude in place of a minimum), band, period (days or None)."""
    out = []
    for g in read_tsv(os.path.join(src, "gcvs.tsv")):
        if not g["RAJ2000"] or not g["DEJ2000"] or not g["magMax"]:
            continue
        out.append(dict(ra=sexa_deg(g["RAJ2000"], True), dec=sexa_deg(g["DEJ2000"], False), name=gcvs_name(g["GCVS"]),
                        type=g["VarType"], max=float(g["magMax"]), min=_num(g["Min1"]), amplitude=g["l_Min1"] == "(",
                        band=g["flt"], period=_num(g["Period"])))
    return out


def match_gcvs(gcvs, points):
    """{id: GCVS entry} for the points {id: (ra, dec, V)} the GCVS lists: the nearest point within GCVS_RADIUS whose V
    lies in the GCVS range (0.6 mag to spare); in a band other than V, only an entry within GCVS_SAME_PLACE.
    Entries of type CST (found constant) are not variables. One entry per point, the nearest."""
    grid = Grid()
    for ident, (ra, dec, v) in points.items():
        grid.add(ra, dec, (ident, v))
    best = {}
    for g in gcvs:
        if g["type"].startswith("CST"):
            continue
        faintest = None if g["min"] is None else g["min"] + (g["max"] if g["amplitude"] else 0.0)
        for s, (ident, v) in grid.near(g["ra"], g["dec"], GCVS_RADIUS):
            if g["band"] in GCVS_V_BANDS:
                if faintest is None or not (g["max"] - 0.6 <= v <= faintest + 0.6):
                    continue
            elif s > GCVS_SAME_PLACE:
                continue
            if ident not in best or s < best[ident][0]:
                best[ident] = (s, g)
            break
    return {ident: g for ident, (s, g) in best.items()}


def is_mira(g):
    return g["type"].rstrip(":").split("+")[0] == "M"


def mira_maxima(src, hipmain, astro):
    """{HIP: GCVS entry} for the Hipparcos stars to be drawn at their GCVS maximum (kind 4 in the docstring).

    hipmain: {HIP: I/239 row}; astro: {HIP: I/311 row with _RAJ2000, _DEJ2000}."""
    gcvs = [g for g in load_gcvs(src) if is_mira(g) and g["band"] == "V" and g["max"] < VAR_MAX_LIMIT]
    points = {hip: (float(a["_RAJ2000"]), float(a["_DEJ2000"]), float(hipmain[hip]["Vmag"]))
              for hip, a in astro.items() if a["_RAJ2000"] and hip in hipmain and hipmain[hip]["Vmag"]}
    return {hip: g for hip, g in match_gcvs(gcvs, points).items()
            if float(hipmain[hip]["Vmag"]) - g["max"] >= MIRA_MIN_GAIN}


def at_maximum(hipmain, maxima):
    """hipmain with the V of each star in maxima replaced by its GCVS maximum (rows copied; hipmain is not changed)."""
    out = dict(hipmain)
    for hip, g in maxima.items():
        out[hip] = dict(hipmain[hip], Vmag=f"{g['max']:.2f}")
    return out
