"""
Seamless surface textures for the "lived in" pass. Pale on purpose: Unity tints each one (StylePassBuilder.LivedIn.cs).

Run:  python3 tools/textures/make_surfaces.py      (needs numpy and Pillow)
"""
import os
import numpy as np
from PIL import Image, ImageDraw, ImageFilter

OUT = os.path.join(os.path.dirname(__file__), "..", "..", "unity", "Assets", "Textures", "LivedIn")
N = 1024
rng = np.random.default_rng(13)


def noise(cells, seed):
    """Smooth noise that repeats at the edges."""
    g = np.random.default_rng(seed).random((cells, cells))
    t = np.arange(N) * cells / N
    i = t.astype(int)
    f = t - i
    f = f * f * (3 - 2 * f)
    j = (i + 1) % cells
    a = g[np.ix_(i, i)] * (1 - f)[None, :] + g[np.ix_(i, j)] * f[None, :]
    b = g[np.ix_(j, i)] * (1 - f)[None, :] + g[np.ix_(j, j)] * f[None, :]
    return a * (1 - f)[:, None] + b * f[:, None]


def cloud(seed, start=4, octaves=4):
    out, amp, total = np.zeros((N, N)), 1.0, 0.0
    for o in range(octaves):
        out += noise(start * 2 ** o, seed + o) * amp
        total += amp
        amp *= 0.55
    return out / total


def save(name, rgb):
    Image.fromarray(np.clip(rgb * 255, 0, 255).astype(np.uint8)).save(os.path.join(OUT, name + ".png"))
    print(name)


def grey(v, tint=(1, 1, 1)):
    return v[..., None] * np.array(tint)[None, None, :]


def speckle(seed, size, amount):
    """Little blobs, wrapped at the edges."""
    r = np.random.default_rng(seed)
    im = Image.new("L", (N * 3, N * 3), 0)
    d = ImageDraw.Draw(im)
    for _ in range(amount):
        x, y = r.integers(0, N, 2)
        w, h = r.integers(1, size + 1, 2)
        v = int(r.integers(90, 255))
        for ox in (0, N, 2 * N):
            for oy in (0, N, 2 * N):
                d.ellipse((x + ox - w, y + oy - h, x + ox + w, y + oy + h), fill=v)
    return np.asarray(im.crop((N, N, 2 * N, 2 * N)), float) / 255


def carpet():
    base = 0.80 + (rng.random((N, N)) - 0.5) * 0.30
    base = np.asarray(Image.fromarray((base * 255).astype(np.uint8)).filter(ImageFilter.GaussianBlur(1.1)), float) / 255
    worn = cloud(3, 3, 3)
    c = grey(base * (0.86 + worn * 0.24))
    for seed, tint in ((5, (.30, .02, -.06)), (6, (-.10, -.12, -.10)), (7, (.12, .10, .02))):
        c += speckle(seed, 2, 5200)[..., None] * np.array(tint) * 0.8
    stain = np.clip((cloud(40, 3, 3) - 0.60) * 5, 0, 1)
    return c * (1 - 0.13 * stain[..., None])


def planks():
    """Eight boards across, 2.4 m square."""
    out = np.zeros((N, N, 3))
    rows = 8
    h = N // rows
    yy, xx = np.mgrid[0:h, 0:N]
    for r in range(rows):
        g = np.random.default_rng(100 + r)
        cuts = np.sort(g.choice(np.arange(1, 8), 2, replace=False)) * N // 8
        edges = [cuts[0], cuts[1], cuts[0] + N]
        fine = noise(64, 200 + r)[:h, :]
        # Grain: noise stretched along the board.
        grain = np.asarray(Image.fromarray((g.random((h, 32)) * 255).astype(np.uint8)).resize((N, h), Image.BICUBIC), float) / 255
        grain = (grain + np.roll(grain, N // 2, 1)) / 2
        row = np.zeros((h, N, 3))
        for a, b in zip(edges, edges[1:]):
            tone = g.uniform(0.72, 1.0)
            warm = g.uniform(-0.03, 0.05)
            idx = np.arange(a, b) % N
            row[:, idx] = np.array([1 + warm, 0.98, 0.95 - warm]) * tone
        row *= (0.88 + grain * 0.20 + fine * 0.05)[..., None]
        row[:3] *= 0.45
        for c in cuts:
            row[:, max(0, c - 1):c + 2] *= 0.45
        out[r * h:(r + 1) * h] = row
    return out


def granite():
    """Two by two polished slabs, 2 m square."""
    c = grey(0.62 + cloud(50, 6, 4) * 0.35)
    c += speckle(51, 2, 9000)[..., None] * 0.34
    c -= speckle(52, 2, 7000)[..., None] * 0.26
    for a in (0, 1):
        for b in (0, 1):
            c[a * 512:(a + 1) * 512, b * 512:(b + 1) * 512] *= (0.93, 1.0, 1.03, 0.97)[a * 2 + b]
    for k in (0, 512):
        c[k:k + 3] *= 0.45
        c[:, k:k + 3] *= 0.45
    return c


def epoxy():
    c = grey(0.74 + (cloud(60, 8, 3) - 0.5) * 0.10)
    c += speckle(61, 3, 9000)[..., None] * 0.25
    c -= speckle(62, 3, 9000)[..., None] * 0.34
    return c


def ceiling_tiles():
    """Eight by eight metre-wide tiles, two of them stained by something upstairs."""
    c = grey(0.90 + (rng.random((N, N)) - 0.5) * 0.05)
    c -= speckle(70, 1, 15000)[..., None] * 0.26
    q = N // 8
    r = np.random.default_rng(71)
    for a in range(8):
        for b in range(8):
            c[a * q:(a + 1) * q, b * q:(b + 1) * q] *= r.uniform(0.93, 1.0)
    yy, xx = np.mgrid[0:q, 0:q] / q
    for a, b, cx, cy, size in ((1, 5, .35, .6, .30), (6, 2, .6, .4, .24)):
        d = np.hypot(xx - cx, yy - cy) + (cloud(72 + a, 8, 3)[:q, :q] - 0.5) * 0.25
        ring = np.exp(-((d - size) / 0.025) ** 2) * 0.55 + (d < size) * 0.22
        c[a * q:(a + 1) * q, b * q:(b + 1) * q] *= 1 - ring[..., None] * np.array([.22, .42, .70])
    return c


def brick():
    """Six bricks by sixteen courses, 1.5 by 1.2 m."""
    c = np.ones((N, N, 3)) * 0.80
    r = np.random.default_rng(80)
    h, w = N // 16, N / 6
    for row in range(16):
        for k in range(-1, 7):
            x0 = int((k + (row % 2) * 0.5) * w) + 5
            x1 = int((k + 1 + (row % 2) * 0.5) * w) - 4
            tone = r.uniform(0.68, 0.98) if 0 <= k < 6 or row % 2 == 0 else None
            if tone is None:
                continue
            idx = np.arange(x0, x1) % N
            c[row * h + 5:(row + 1) * h - 4][:, idx] = np.array([1, r.uniform(.90, 1), r.uniform(.86, .98)]) * tone * 0.86
    return c * (0.88 + cloud(81, 32, 3) * 0.22)[..., None]


def marble():
    a = cloud(90, 3, 5)
    vein = np.exp(-((np.abs(a - 0.5)) / 0.012) ** 2) * 0.28 + np.exp(-((np.abs(cloud(97, 5, 5) - 0.47)) / 0.008) ** 2) * 0.16
    return grey(0.95 - vein - (cloud(95, 3, 3) - 0.5) * 0.14, (1, .995, .985))


def concrete():
    c = grey(0.80 + (cloud(110, 4, 5) - 0.5) * 0.34)
    return c - speckle(111, 2, 2500)[..., None] * 0.12


def asphalt():
    c = grey(0.74 + (cloud(120, 5, 4) - 0.5) * 0.24)
    return c + (speckle(121, 1, 12000) - speckle(122, 1, 12000))[..., None] * 0.16


def checker():
    """Two by two vinyl tiles."""
    c = grey(0.95 + (cloud(130, 10, 3) - 0.5) * 0.08)
    half = N // 2
    for a, b in ((0, 0), (1, 1)):
        c[a * half:(a + 1) * half, b * half:(b + 1) * half] *= np.array([.42, .58, .50])
    for k in (0, half):
        c[k:k + 2] *= 0.8
        c[:, k:k + 2] *= 0.8
    return c


if __name__ == "__main__":
    os.makedirs(OUT, exist_ok=True)
    for name, make in {"Carpet": carpet, "Planks": planks, "Granite": granite, "Epoxy": epoxy, "CeilingTiles": ceiling_tiles, "Brick": brick, "Marble": marble,
                       "Concrete": concrete, "Asphalt": asphalt, "Checker": checker}.items():
        save(name, make())
