"""Build AstroTool's Pluto ephemeris (Chebyshev series fitted to JPL DE441) for 9999 BCE - 9999 CE
(all of DE441 that Horizons serves).

Usage: python -I scripts/data/build_pluto_fit.py <work-dir> [--write]

Fetches from JPL Horizons (DE441; public file API, no account; 31 requests, one at a time), keeping what is
already in <work-dir>:
  pluto-nodes-b9.txt   Pluto system barycentre (Horizons id 9), geometric ICRF position from the solar-system
                       barycentre (500@0), at 32 Chebyshev nodes in each of 200 pieces of T = -119.977 ... +79.998 (TT
                       centuries from J2000; a piece is 36,520.4 days)
  pluto-check-b9.txt   the same at 3,000 random instants (seeded), to measure what the series leaves
  pluto-check-h9.txt   heliocentric (500@10) at those instants, to compare the engine's HelioVector(Pluto) with
Then fits, per piece and coordinate, a Chebyshev series, prints the residuals on the check instants for a range
of degrees, and with --write rewrites AstroTool.Core/Vendor/AstronomyEngine/PlutoFit.Coefficients.cs with degree
DEGREE (integers, unit 1e-7 AU).
Needs numpy.
"""
import os
import random
import sys
import time
import urllib.error
import urllib.request
import uuid

import numpy as np

API = "https://ssd.jpl.nasa.gov/api/horizons_file.api"
J2000 = 2451545.0
T_MIN, T_MAX = -119.977, 79.998  # centuries: the span of the other corrections (LongTermFit.MinT, MaxT)
SEGMENTS = 200
SEGMENT_DAYS = (T_MAX - T_MIN) * 36525 / SEGMENTS
NODES = 32
DEGREE = 15
UNIT = 1e-7                      # AU per stored integer step
CHUNK = 400


def request(lines):
    boundary = uuid.uuid4().hex
    body = (f"--{boundary}\r\nContent-Disposition: form-data; name=\"format\"\r\n\r\ntext\r\n"
            f"--{boundary}\r\nContent-Disposition: form-data; name=\"input\"; filename=\"in.txt\"\r\n"
            f"Content-Type: text/plain\r\n\r\n" + "\n".join(lines) + f"\r\n--{boundary}--\r\n").encode()
    req = urllib.request.Request(API, data=body, headers={
        "Content-Type": f"multipart/form-data; boundary={boundary}", "User-Agent": "ephemeris-fit-script/1.0"})
    for attempt in range(6):  # Horizons answers 503 when busy: wait and try again
        try:
            with urllib.request.urlopen(req, timeout=300) as resp:
                text = resp.read().decode()
            time.sleep(2)
            return text
        except urllib.error.HTTPError as e:
            if e.code != 503 or attempt == 5:
                raise
            time.sleep(30 * (attempt + 1))


def fetch(path, jds, centre):
    if os.path.exists(path):
        return
    head = ["!$$SOF", "COMMAND='9'", "OBJ_DATA='NO'", "MAKE_EPHEM='YES'", "TLIST_TYPE='JD'", "TIME_TYPE='TT'",
            "CSV_FORMAT='YES'", "EPHEM_TYPE='VECTORS'", f"CENTER='{centre}'", "REF_PLANE='FRAME'", "VEC_TABLE='1'",
            "VEC_CORR='NONE'", "OUT_UNITS='AU-D'"]
    rows = []
    for i in range(0, len(jds), CHUNK):
        text = request(head + ["TLIST="] + [f"'{j:.5f}'" for j in jds[i:i + CHUNK]] + ["!$$EOF"])
        inside = False
        got = 0
        for line in text.splitlines():
            if line.startswith("$$SOE"):
                inside = True
            elif line.startswith("$$EOE"):
                inside = False
            elif inside:
                rows.append(line)
                got += 1
        if got != len(jds[i:i + CHUNK]):
            raise RuntimeError(f"{path}: chunk {i}: asked for {len(jds[i:i + CHUNK])} instants, got {got}:\n{text[:3000]}")
    with open(path, "w", encoding="utf-8") as f:
        f.write("$$SOE\n" + "\n".join(rows) + "\n$$EOE\n")
    print(path, len(rows), "rows")


def load(path):
    """Rows of (TT days from J2000, x, y, z in AU)."""
    out = []
    with open(path, encoding="utf-8") as f:
        for line in f:
            p = line.split(",")
            if len(p) >= 5 and not line.startswith("$$"):
                out.append((float(p[0]) - J2000, float(p[2]), float(p[3]), float(p[4])))
    return np.array(out)


def segments():
    return SEGMENTS


def node_jds():
    k = np.arange(NODES)
    u = np.cos(np.pi * (k + 0.5) / NODES)[::-1]
    start = J2000 + T_MIN * 36525
    return [start + (s + (x + 1) / 2) * SEGMENT_DAYS for s in range(segments()) for x in u]


def fit(nodes, degree):
    """Coefficients [segment, coordinate, degree+1] in AU (least squares on the nodes of each segment)."""
    start = T_MIN * 36525
    coeffs = np.zeros((segments(), 3, degree + 1))
    for s in range(segments()):
        rows = nodes[s * NODES:(s + 1) * NODES]
        u = 2 * (rows[:, 0] - start - s * SEGMENT_DAYS) / SEGMENT_DAYS - 1
        if u.min() < -1 or u.max() > 1:
            raise RuntimeError("node outside its segment")
        a = np.polynomial.chebyshev.chebvander(u, degree)
        for c in range(3):
            coeffs[s, c] = np.linalg.lstsq(a, rows[:, 1 + c], rcond=None)[0]
    return coeffs


def evaluate(coeffs, tt):
    start = T_MIN * 36525
    s = np.clip(((tt - start) // SEGMENT_DAYS).astype(int), 0, segments() - 1)
    u = 2 * (tt - start - s * SEGMENT_DAYS) / SEGMENT_DAYS - 1
    return np.array([[np.polynomial.chebyshev.chebval(u[i], coeffs[s[i], c]) for c in range(3)] for i in range(len(tt))])


def main(work, write):
    os.makedirs(work, exist_ok=True)
    r = random.Random(9)
    check_jds = sorted(r.uniform(J2000 + T_MIN * 36525, J2000 + T_MAX * 36525) for _ in range(3000))
    fetch(os.path.join(work, "pluto-nodes-b9.txt"), node_jds(), "500@0")
    fetch(os.path.join(work, "pluto-check-b9.txt"), check_jds, "500@0")
    fetch(os.path.join(work, "pluto-check-h9.txt"), check_jds, "500@10")
    nodes = load(os.path.join(work, "pluto-nodes-b9.txt"))
    check = load(os.path.join(work, "pluto-check-b9.txt"))
    for degree in ([DEGREE] if write else range(8, 20)):
        coeffs = np.round(fit(nodes, degree) / UNIT) * UNIT
        d = np.linalg.norm(evaluate(coeffs, check[:, 0]) - check[:, 1:], axis=1)
        dist = np.linalg.norm(check[:, 1:], axis=1)
        arcsec = d / dist * 206265
        print(f"degree {degree}: residual on {len(check)} check instants: RMS {np.sqrt((d ** 2).mean()):.2e} AU, "
              f"worst {d.max():.2e} AU; as an angle from the barycentre RMS {np.sqrt((arcsec ** 2).mean()):.3f}\", "
              f"worst {arcsec.max():.3f}\"")
    if not write:
        return
    here = os.path.dirname(os.path.abspath(__file__))
    out = os.path.join(here, "..", "..", "AstroTool.Core", "Vendor", "AstronomyEngine", "PlutoFit.Coefficients.cs")
    ints = np.round(fit(nodes, DEGREE) / UNIT).astype(np.int64)
    lines = [
        "// Generated by scripts/data/build_pluto_fit.py from JPL Horizons DE441: Pluto system barycentre, geometric",
        "// ICRF position from the solar-system barycentre. Chebyshev series per piece and coordinate. Do not edit.",
        "namespace CosineKitty",
        "{",
        "    internal static partial class PlutoFit",
        "    {",
        f"        internal const double MinT = {T_MIN!r};          // TT centuries from J2000",
        f"        internal const double MaxT = {T_MAX!r};",
        f"        internal const double SegmentDays = {SEGMENT_DAYS!r};",
        f"        internal const int Terms = {DEGREE + 1};            // per coordinate",
        f"        internal const double Unit = {UNIT!r};          // AU",
        "",
        "        // [segment * 3 * Terms + coordinate * Terms + k]: coefficient of T_k(u), u = -1 ... +1 across the segment.",
        "        internal static readonly int[] Data =",
        "        {",
    ]
    for s in range(segments()):
        for c in range(3):
            lines.append("            " + ",".join(str(int(v)) for v in ints[s, c]) + ",")
    lines += ["        };", "    }", "}", ""]
    with open(out, "w", encoding="utf-8", newline="\n") as f:
        f.write("\n".join(lines))
    print("wrote", os.path.normpath(out), os.path.getsize(out), "bytes")


if __name__ == "__main__":
    main(sys.argv[1], "--write" in sys.argv[2:])
