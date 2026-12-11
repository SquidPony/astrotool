"""Deep-time audit: fetch JPL Horizons (DE441) geocentric places at 44 new random TT instants, 4 per era.

Avoids the fit/check instants of scripts/data/fetch_de441_samples.py (same seeds regenerated here) by >= 3 days,
and the instants of DeepTimeAccuracyTests / AncientSkyJplTests.
Usage: python -I fetch_audit.py <out-dir>
"""
import json
import os
import random
import sys
import time
import urllib.error
import urllib.request
import uuid

API = "https://ssd.jpl.nasa.gov/api/horizons_file.api"
J2000 = 2451545.0
JD_MIN, JD_MAX = -1748830.0, 2817152.3
JD_START = J2000 - 119.977 * 36525
JD_END = J2000 + 79.998 * 36525
SETS = [(1, JD_MIN, JD_MAX, 4800), (3, JD_START, JD_MIN, 400), (4, JD_MAX, JD_END, 2800),
        (5, JD_MIN, JD_MIN + 15 * 36525, 600), (2, JD_MIN, JD_MAX, 800), (6, JD_START, JD_MIN, 60),
        (7, JD_MAX, JD_END, 450)]
OTHER_TESTS = [2086308.0, 1721058.0, 1538432.0, 1356001.0, 991095.25, 625885.0]


def used():
    out = list(OTHER_TESTS)
    for seed, lo, hi, n in SETS:
        r = random.Random(seed)
        out += [r.uniform(lo, hi) for _ in range(n)]
    return sorted(out)


def jd_of_year(y):  # astronomical year, Julian-year scale; good enough for era bounds
    return J2000 + (y - 2000) * 365.25


ERAS = [(-9998, -9500), (-9500, -8500), (-8500, -7000), (-7000, -5000), (-5000, -3000), (-3000, -1000),
        (-1000, 1000), (1000, 3000), (3000, 5500), (5500, 8000), (8000, 9999)]


def audit_instants():
    taken = used()
    r = random.Random(20261211)
    out = []
    for lo, hi in ERAS:
        a, b = max(jd_of_year(lo), JD_START + 5), min(jd_of_year(hi), JD_END - 5)
        got = 0
        while got < 4:
            j = round(r.uniform(a, b), 4)
            if min(abs(j - t) for t in taken) < 3:
                continue
            out.append(j)
            got += 1
    return sorted(out)


def request(lines):
    boundary = uuid.uuid4().hex
    body = (f"--{boundary}\r\nContent-Disposition: form-data; name=\"format\"\r\n\r\ntext\r\n"
            f"--{boundary}\r\nContent-Disposition: form-data; name=\"input\"; filename=\"in.txt\"\r\n"
            f"Content-Type: text/plain\r\n\r\n" + "\n".join(lines) + f"\r\n--{boundary}--\r\n").encode()
    req = urllib.request.Request(API, data=body, headers={
        "Content-Type": f"multipart/form-data; boundary={boundary}", "User-Agent": "ephemeris-audit-script/1.0"})
    for attempt in range(5):
        try:
            with urllib.request.urlopen(req, timeout=300) as resp:
                text = resp.read().decode()
            time.sleep(3)
            return text
        except urllib.error.HTTPError as e:
            if e.code != 503 or attempt == 4:
                raise
            time.sleep(30 * (attempt + 1))


def fetch(body_id, jds, vectors):
    head = ["!$$SOF", f"COMMAND='{body_id}'", "OBJ_DATA='NO'", "MAKE_EPHEM='YES'", "TLIST_TYPE='JD'",
            "TIME_TYPE='TT'", "CSV_FORMAT='YES'"]
    if vectors:
        head += ["EPHEM_TYPE='VECTORS'", "CENTER='500@399'", "REF_PLANE='FRAME'", "VEC_TABLE='1'",
                 "VEC_CORR='NONE'", "OUT_UNITS='AU-D'"]
    else:
        head += ["EPHEM_TYPE='OBSERVER'", "CENTER='500@399'", "QUANTITIES='1,2'", "ANG_FORMAT='DEG'",
                 "EXTRA_PREC='YES'", "CAL_FORMAT='JD'", "APPARENT='AIRLESS'"]
    text = request(head + ["TLIST="] + [f"'{j:.4f}'" for j in jds] + ["!$$EOF"])
    rows, inside = [], False
    for line in text.splitlines():
        if line.startswith("$$SOE"):
            inside = True
        elif line.startswith("$$EOE"):
            inside = False
        elif inside:
            rows.append(line)
    if len(rows) != len(jds):
        raise RuntimeError(f"{body_id}: asked {len(jds)}, got {len(rows)}\n{text[:3000]}")
    return rows


def main(out):
    os.makedirs(out, exist_ok=True)
    jds = audit_instants()
    with open(os.path.join(out, "instants.json"), "w") as f:
        json.dump(jds, f)
    for body_id in ["10", "301", "199", "299", "4", "5", "6", "7", "8", "9"]:
        path = os.path.join(out, f"obs-{body_id}.csv")
        if not os.path.exists(path):
            with open(path, "w", encoding="utf-8") as f:
                f.write("\n".join(fetch(body_id, jds, False)) + "\n")
            print(path)
    path = os.path.join(out, "vec-301.csv")
    if not os.path.exists(path):
        with open(path, "w", encoding="utf-8") as f:
            f.write("\n".join(fetch("301", jds, True)) + "\n")
        print(path)


if __name__ == "__main__":
    main(sys.argv[1])
