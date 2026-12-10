"""Fetch JPL Horizons (DE441) reference samples used to fit and check AstroTool's long-term ephemeris corrections.

Usage: python -I scripts/data/fetch_de441_samples.py <out-dir>

Writes, for random epochs between 9501 BCE and 3000 CE (seeded, reproducible; Horizons serves DE441 from 9999 BCE):
  fit-10.txt / check-10.txt       geocentric astrometric RA/Dec of the Sun as Horizons CSV
  fit-g301.txt / check-g301.txt   geocentric geometric ICRF position vectors of the Moon. Geometric, not astrometric:
                                  the engine's Moon is the geometric one and is used as the apparent one; the
                                  astrometric direction is 20" from both (Earth's motion during the light time).
  fit-h<id>.txt / check-h<id>.txt heliocentric geometric ICRF position vectors (Mercury 199, Venus 299, Earth 399,
                                  Mars 4, Jupiter 5, Saturn 6, Uranus 7, Neptune 8 barycentres) as Horizons CSV
Then: ASTROTOOL_DE441_DIR=<out-dir> ASTROTOOL_WRITE_COEFFS=1 dotnet test --filter WriteCoefficients
Uses the public Horizons file API (no account). Be gentle: about 160 requests in total, one at a time (20 minutes).
Files already present are kept, so an interrupted run can be repeated.
"""
import os
import random
import sys
import time
import urllib.error
import urllib.request
import uuid

API = "https://ssd.jpl.nasa.gov/api/horizons_file.api"
JD_MIN, JD_MAX = -1748830.0, 2817152.3  # 9501 BCE .. 3000 CE (TT): T = -115 .. +10 centuries from J2000
CHUNK = 400


def epochs(seed, n):
    r = random.Random(seed)
    return sorted(r.uniform(JD_MIN, JD_MAX) for _ in range(n))


def request(lines):
    boundary = uuid.uuid4().hex
    body = (f"--{boundary}\r\nContent-Disposition: form-data; name=\"format\"\r\n\r\ntext\r\n"
            f"--{boundary}\r\nContent-Disposition: form-data; name=\"input\"; filename=\"in.txt\"\r\n"
            f"Content-Type: text/plain\r\n\r\n" + "\n".join(lines) + f"\r\n--{boundary}--\r\n").encode()
    req = urllib.request.Request(API, data=body, headers={"Content-Type": f"multipart/form-data; boundary={boundary}"})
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


def fetch(body_id, jds, centre):
    """centre: None for an observer table (RA/Dec from the geocentre), else the Horizons centre of a vector table."""
    head = ["!$$SOF", f"COMMAND='{body_id}'", "OBJ_DATA='NO'", "MAKE_EPHEM='YES'", "TLIST_TYPE='JD'", "TIME_TYPE='TT'",
            "CSV_FORMAT='YES'"]
    if centre:
        head += ["EPHEM_TYPE='VECTORS'", f"CENTER='{centre}'", "REF_PLANE='FRAME'", "VEC_TABLE='1'", "VEC_CORR='NONE'",
                 "OUT_UNITS='AU-D'"]
    else:
        head += ["EPHEM_TYPE='OBSERVER'", "CENTER='500@399'", "QUANTITIES='1'", "ANG_FORMAT='DEG'", "EXTRA_PREC='YES'",
                 "CAL_FORMAT='JD'"]
    rows = []
    for i in range(0, len(jds), CHUNK):
        text = request(head + ["TLIST="] + [f"'{j:.5f}'" for j in jds[i:i + CHUNK]] + ["!$$EOF"])
        inside = False
        for line in text.splitlines():
            if line.startswith("$$SOE"):
                inside = True
            elif line.startswith("$$EOE"):
                inside = False
            elif inside:
                rows.append(line)
    return "$$SOE\n" + "\n".join(rows) + "\n$$EOE\n"


def main(out):
    os.makedirs(out, exist_ok=True)
    sets = {"fit": epochs(1, 4800), "check": epochs(2, 800)}
    targets = [("10", "", None), ("301", "g", "500@399")] + [(b, "h", "500@10") for b in ("199", "299", "399", "4", "5", "6", "7", "8")]
    for name, jds in sets.items():
        for body_id, prefix, centre in targets:
            path = os.path.join(out, f"{name}-{prefix}{body_id}.txt")
            if os.path.exists(path):
                continue
            data = fetch(body_id, jds, centre)
            with open(path, "w", encoding="utf-8") as f:
                f.write(data)
            print(path, data.count("\n") - 2, "rows")


if __name__ == "__main__":
    main(sys.argv[1])
