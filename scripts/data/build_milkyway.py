"""Build AstroTool's Milky Way brightness map from ESA's Gaia EDR3 all-sky picture.

Usage: python -I scripts/data/build_milkyway.py <Gaia_EDR3_flux_cartesian_4k.png> [--preview <dir>]

Source (download by hand; 17 MB):
  "The colour of the sky from Gaia's Early Data Release 3 - equirectangular projection", 4000 x 2000 px
  https://sci.esa.int/web/gaia/-/the-colour-of-the-sky-from-gaia-s-early-data-release-3-equirectangular-projection
  Credit: ESA/Gaia/DPAC; acknowledgement: A. Moitinho. Licence: CC BY-SA 3.0 IGO.
  The picture is the summed light of 1.8 billion stars in galactic coordinates (l = 0 in the middle, l growing
  to the left, north galactic pole at the top).

What this does (the changes made to the source, as the licence asks to be stated):
  1. luminance of the picture; 4 x 4 block medians and a 3 x 3 median take out the single bright stars
     (the app draws those itself from Hipparcos) and leave the diffuse glow, the dark clouds and the
     Magellanic Clouds;
  2. a light blur, then a tone curve that keeps only what a dark-adapted eye sees as the Milky Way
     (the faint halo far from the plane is cut to zero);
  3. resampled to a cube map in the J2000 equatorial frame: 6 faces of N x N texels with a 1-texel border
     (so the renderer can interpolate without crossing faces), one byte per texel.

Writes AstroTool/wwwroot/data/milkyway.bin: an ASCII header (format, attribution, licence) ended by a zero
byte, then 6 * (N + 2)^2 bytes. Face order +x, -x, +y, -y, +z, -z; for the face whose axis is a (x=0, y=1, z=2),
u = d[(a+1)%3] / |d[a]| and v = d[(a+2)%3] / |d[a]|, texel column 1 + (u+1)/2*N, row 1 + (v+1)/2*N.
The derived file is shared under the same licence as the source (CC BY-SA 3.0 IGO).
"""
import os
import sys

import numpy as np
from PIL import Image

ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), "..", ".."))
OUT = os.path.join(ROOT, "AstroTool", "wwwroot", "data", "milkyway.bin")

N = 128            # texels per cube face edge (about 0.7 degrees at the face centre)
L0, L1 = 0.33, 0.97  # picture luminance mapped to 0 and 1: below L0 is the halo no eye sees as "Milky Way"
GAMMA = 0.8          # lifts the faint winter Milky Way (Auriga, Perseus) a little

# J2000 equatorial -> galactic rotation (IAU 1958 system, Hipparcos Vol. 1 eq. 1.5.11).
EQ_TO_GAL = np.array([
    [-0.0548755604, -0.8734370902, -0.4838350155],
    [0.4941094279, -0.4448296300, 0.7469822445],
    [-0.8676661490, -0.1980763734, 0.4559837762],
])

HEADER = (
    "ASTROTOOL-MILKYWAY 1 N={n} border=1 frame=J2000-equatorial faces=+x,-x,+y,-y,+z,-z bytes=u8\n"
    "Milky Way brightness for AstroTool's sky view (0 = nothing to the naked eye, 255 = brightest star clouds).\n"
    "Adapted from \"The colour of the sky from Gaia's Early Data Release 3 - equirectangular projection\",\n"
    "credit ESA/Gaia/DPAC, acknowledgement A. Moitinho, licence CC BY-SA 3.0 IGO\n"
    "(https://creativecommons.org/licenses/by-sa/3.0/igo/), from\n"
    "https://sci.esa.int/web/gaia/-/the-colour-of-the-sky-from-gaia-s-early-data-release-3-equirectangular-projection\n"
    "Changes by AstroTool (scripts/data/build_milkyway.py): luminance only, single stars removed by median\n"
    "filtering, blurred, tone-mapped to naked-eye visibility, resampled to an equatorial cube map.\n"
    "This adapted file is shared under the same licence, CC BY-SA 3.0 IGO.\n"
)


def median3(a):
    """3 x 3 median; wraps in longitude, repeats the edge rows at the poles."""
    p = np.concatenate([a[:1], a, a[-1:]], axis=0)
    p = np.concatenate([p[:, -1:], p, p[:, :1]], axis=1)
    h, w = a.shape
    stack = [p[dy:dy + h, dx:dx + w] for dy in range(3) for dx in range(3)]
    return np.median(np.stack(stack), axis=0)


def blur(a, sigma):
    r = max(1, int(3 * sigma))
    k = np.exp(-0.5 * (np.arange(-r, r + 1) / sigma) ** 2)
    k /= k.sum()
    h, w = a.shape
    p = np.concatenate([a[:, -r:], a, a[:, :r]], axis=1)
    out = sum(k[i] * p[:, i:i + w] for i in range(2 * r + 1))
    p = np.concatenate([np.repeat(out[:1], r, axis=0), out, np.repeat(out[-1:], r, axis=0)], axis=0)
    return sum(k[i] * p[i:i + h] for i in range(2 * r + 1))


def sample_gal(m, d_eq):
    """Bilinear sample of the galactic equirectangular map m at J2000 unit vectors d_eq (..., 3)."""
    g = d_eq @ EQ_TO_GAL.T
    lon = np.degrees(np.arctan2(g[..., 1], g[..., 0]))
    lat = np.degrees(np.arcsin(np.clip(g[..., 2], -1, 1)))
    h, w = m.shape
    x = ((180.0 - lon) % 360.0) / 360.0 * w - 0.5
    y = np.clip((90.0 - lat) / 180.0 * h - 0.5, 0, h - 1)
    x0 = np.floor(x).astype(int)
    y0 = np.minimum(np.floor(y).astype(int), h - 2)
    fx, fy = x - x0, y - y0
    xa, xb = x0 % w, (x0 + 1) % w
    return (m[y0, xa] * (1 - fx) + m[y0, xb] * fx) * (1 - fy) + (m[y0 + 1, xa] * (1 - fx) + m[y0 + 1, xb] * fx) * fy


def build_map(png):
    Image.MAX_IMAGE_PIXELS = None
    im = np.asarray(Image.open(png).convert("RGB")).astype(np.float32) / 255.0
    lum = im @ np.array([0.2126, 0.7152, 0.0722], dtype=np.float32)
    h, w = lum.shape
    if (w, h) != (4000, 2000):
        raise SystemExit(f"expected the 4000 x 2000 picture, got {w} x {h}")
    blocks = lum.reshape(h // 4, 4, w // 4, 4).transpose(0, 2, 1, 3).reshape(h // 4, w // 4, 16)
    m = median3(np.median(blocks, axis=2))
    m = blur(m, 0.7)  # 0.7 px of 0.36 degrees
    return np.clip((m - L0) / (L1 - L0), 0, 1) ** GAMMA


def cube_dirs(n):
    """Unit vectors for the (n + 2)^2 texels of each face, border included: array (6, n + 2, n + 2, 3)."""
    c = (np.arange(n + 2) - 0.5) / n * 2 - 1  # texel centres, border ones just outside +-1
    u, v = np.meshgrid(c, c)                   # row = v, column = u
    out = np.zeros((6, n + 2, n + 2, 3))
    for a in range(3):
        for s in range(2):
            d = np.zeros((n + 2, n + 2, 3))
            d[..., a] = 1.0 if s == 0 else -1.0
            d[..., (a + 1) % 3] = u
            d[..., (a + 2) % 3] = v
            out[a * 2 + s] = d / np.linalg.norm(d, axis=-1, keepdims=True)
    return out


def cube_lookup(cube, n, d):
    """The renderer's lookup (bilinear inside one bordered face), for the previews. d: (..., 3) unit vectors."""
    ad = np.abs(d)
    a = np.argmax(ad, axis=-1)
    major = np.take_along_axis(d, a[..., None], -1)[..., 0]
    u = np.take_along_axis(d, ((a + 1) % 3)[..., None], -1)[..., 0] / np.abs(major)
    v = np.take_along_axis(d, ((a + 2) % 3)[..., None], -1)[..., 0] / np.abs(major)
    face = a * 2 + (major < 0)
    fx = (u + 1) * n / 2 + 0.5
    fy = (v + 1) * n / 2 + 0.5
    x0 = np.clip(np.floor(fx).astype(int), 0, n)
    y0 = np.clip(np.floor(fy).astype(int), 0, n)
    tx, ty = fx - x0, fy - y0
    c = cube.astype(np.float64) / 255.0
    return ((c[face, y0, x0] * (1 - tx) + c[face, y0, x0 + 1] * tx) * (1 - ty)
            + (c[face, y0 + 1, x0] * (1 - tx) + c[face, y0 + 1, x0 + 1] * tx) * ty)


def shade(v, floor=0.0):
    """Roughly what sky.js paints: brightness above the visibility floor, over the night-sky colour."""
    e = np.clip(v - floor, 0, 1)[..., None]
    a = 0.42 * e
    rgb = np.array([4, 7, 15]) * (1 - a) + np.array([206, 216, 236]) * a
    return np.clip(rgb, 0, 255).astype(np.uint8)


def previews(cube, n, folder):
    os.makedirs(folder, exist_ok=True)
    # Whole sky, equatorial: RA 24h at the left edge falling to 0h at the right (as on a star chart), Dec up.
    w, h = 1440, 720
    ra = np.radians(360.0 - (np.arange(w) + 0.5) / w * 360.0)
    dec = np.radians(90.0 - (np.arange(h) + 0.5) / h * 180.0)
    ra, dec = np.meshgrid(ra, dec)
    d = np.stack([np.cos(dec) * np.cos(ra), np.cos(dec) * np.sin(ra), np.sin(dec)], -1)
    v = cube_lookup(cube, n, d)
    Image.fromarray(shade(v)).save(os.path.join(folder, "milkyway_equatorial.png"))
    Image.fromarray(shade(v, 0.34)).save(os.path.join(folder, "milkyway_equatorial_nelm6.png"))
    Image.fromarray(shade(v, 0.59)).save(os.path.join(folder, "milkyway_equatorial_nelm5_5.png"))

    # Stereographic views 90 degrees across, like the app's: centre (RA, Dec) in degrees.
    def view(name, ra0, dec0, fov=90.0, size=720):
        r0, d0 = np.radians(ra0), np.radians(dec0)
        f = np.array([np.cos(d0) * np.cos(r0), np.cos(d0) * np.sin(r0), np.sin(d0)])
        east = np.array([-np.sin(r0), np.cos(r0), 0.0])
        north = np.cross(f, east)
        k = 2 * np.tan(np.radians(fov) / 4) / (size / 2)
        x = -((np.arange(size) + 0.5) - size / 2) * k   # east to the left
        y = -((np.arange(size) + 0.5) - size / 2) * k
        x, y = np.meshgrid(x, y)
        rho2 = x * x + y * y
        cz = (4 - rho2) / (4 + rho2)
        cx, cy = x * (1 + cz) / 2, y * (1 + cz) / 2
        d = cx[..., None] * east + cy[..., None] * north + cz[..., None] * f
        Image.fromarray(shade(cube_lookup(cube, n, d))).save(os.path.join(folder, name))

    view("milkyway_scorpius_sagittarius.png", 262, -28)   # galactic centre, Pipe / dark horse, rift
    view("milkyway_crux_carina.png", 187, -62)            # Coalsack, Carina, eta Car
    view("milkyway_cygnus_aquila.png", 300, 25)           # Great Rift
    view("milkyway_magellanic.png", 45, -72)              # LMC, SMC
    view("milkyway_auriga_orion.png", 85, 20)             # faint winter Milky Way


def main():
    if len(sys.argv) < 2:
        raise SystemExit(__doc__)
    m = build_map(sys.argv[1])
    dirs = cube_dirs(N)
    cube = np.clip(np.rint(sample_gal(m, dirs) * 255), 0, 255).astype(np.uint8)
    header = HEADER.format(n=N).encode("ascii")
    with open(OUT, "wb") as f:
        f.write(header + b"\0" + cube.tobytes())
    print(f"{OUT}: {os.path.getsize(OUT)} bytes, {np.count_nonzero(cube) * 100 // cube.size}% of texels lit")
    if "--preview" in sys.argv:
        previews(cube, N, sys.argv[sys.argv.index("--preview") + 1])


if __name__ == "__main__":
    main()
