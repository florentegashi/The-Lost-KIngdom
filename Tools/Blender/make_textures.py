"""Generates tileable bark (albedo+normal) and alpha-cutout leaf/needle textures.
Run:  python3 make_textures.py   ->  ./textures/*.png   (needs numpy + Pillow)"""
import math, os, random
import numpy as np
from PIL import Image, ImageDraw

OUT = os.path.join(os.path.dirname(os.path.abspath(__file__)), "textures")
os.makedirs(OUT, exist_ok=True)
SIZE = 512

def noise(rng, sx, sy, n=SIZE):
    f = np.fft.fft2(rng.standard_normal((n, n)))
    fy = np.fft.fftfreq(n)[:, None]; fx = np.fft.fftfreq(n)[None, :]
    g = np.exp(-2 * np.pi**2 * ((fx * sx) ** 2 + (fy * sy) ** 2))
    o = np.real(np.fft.ifft2(f * g)); o -= o.min(); return o / max(o.max(), 1e-6)

def lerp(a, b, t): return a + (b - a) * t[..., None]

def bark(name, dark, light, crack=0.5, streak=40, seed=1, birch=False):
    rng = np.random.default_rng(seed)
    base = noise(rng, 3, streak); mid = noise(rng, 8, streak / 3); fine = noise(rng, 1.5, 4)
    ridge = 1 - np.clip(np.abs(base - 0.5) * 5, 0, 1)
    h = crack * ridge + (1 - crack) * (0.6 * mid + 0.4 * fine)
    h = (h - h.min()) / (h.max() - h.min())
    col = lerp(np.array(dark, float), np.array(light, float), h)
    if birch:  # white bark with dark horizontal lenticels
        marks = noise(rng, 30, 2); m = np.clip((marks - 0.62) * 6, 0, 1)
        col = lerp(col, np.array([35, 33, 30], float), m * 0.85)
        h = h * (1 - 0.5 * m)
    col *= (0.85 + 0.3 * fine)[..., None]
    Image.fromarray(np.clip(col, 0, 255).astype(np.uint8)).save(f"{OUT}/{name}_albedo.png")
    dx = (np.roll(h, -1, 1) - np.roll(h, 1, 1)) * 6; dy = (np.roll(h, -1, 0) - np.roll(h, 1, 0)) * 6
    nrm = np.dstack([-dx, -dy, np.ones_like(h)]); nrm /= np.linalg.norm(nrm, axis=2, keepdims=True)
    Image.fromarray(((nrm * 0.5 + 0.5) * 255).astype(np.uint8)).save(f"{OUT}/{name}_normal.png")

def finish(img, name):
    a = np.array(img.resize((SIZE, SIZE), Image.LANCZOS))
    mask = a[..., 3] > 8
    if mask.any():
        a[~mask, :3] = a[mask, :3].mean(axis=0).astype(np.uint8)  # no dark fringes on cutouts
    Image.fromarray(a).save(f"{OUT}/{name}.png")

def shade(c, rnd, j=0.18):
    k = 1 + rnd.uniform(-j, j); return tuple(int(max(0, min(255, v * k))) for v in c)

def broad(name, color, seed, nleaves=34):
    rnd = random.Random(seed); S = 1024
    img = Image.new("RGBA", (S, S), (0, 0, 0, 0)); d = ImageDraw.Draw(img)
    d.line([(S / 2, S - 20), (S / 2, S * 0.25)], fill=(70, 50, 30, 255), width=10)
    for _ in range(nleaves):
        t = rnd.random(); cx = S / 2 + rnd.uniform(-1, 1) * S * 0.28 * (0.4 + t)
        cy = S * (0.92 - 0.8 * t) + rnd.uniform(-30, 30)
        ang = rnd.uniform(-1.2, 1.2) + math.pi / 2 * (1 if cx > S / 2 else -1) * 0.5
        L = rnd.uniform(130, 200); W = L * rnd.uniform(0.32, 0.48)
        pts = [(L * s, W * math.sin(math.pi * s) ** 0.8 * (1 - 0.25 * s)) for s in np.linspace(0, 1, 14)]
        pts += [(x, -y) for x, y in reversed(pts)]
        ca, sa = math.cos(ang - math.pi / 2), math.sin(ang - math.pi / 2)
        poly = [(cx + x * ca - y * sa, cy - (x * sa + y * ca)) for x, y in pts]
        c = shade(color, rnd); d.polygon(poly, fill=c + (255,))
        vein = tuple(min(255, int(v * 1.25)) for v in c)
        d.line([poly[0], poly[len(poly) // 2 - 1]], fill=vein + (255,), width=3)
    finish(img, name)

def needles(name, color, seed, n=170):
    rnd = random.Random(seed); S = 1024
    img = Image.new("RGBA", (S, S), (0, 0, 0, 0)); d = ImageDraw.Draw(img)
    d.line([(S / 2, S - 10), (S / 2, 40)], fill=(60, 42, 28, 255), width=12)
    for _ in range(n):
        y = rnd.uniform(60, S - 60); side = rnd.choice((-1, 1))
        a = math.radians(rnd.uniform(30, 75)); L = rnd.uniform(110, 190) * (0.55 + 0.45 * y / S)
        x1 = S / 2 + side * math.sin(a) * L; y1 = y - math.cos(a) * L * 0.8
        d.line([(S / 2, y), (x1, y1)], fill=shade(color, rnd, 0.22) + (255,), width=rnd.choice((5, 6, 7)))
    finish(img, name)

bark("bark_oak",    (28, 20, 15), (105, 82, 62), crack=0.7, streak=45, seed=1)
bark("bark_pine",   (60, 33, 22), (150, 90, 58), crack=0.6, streak=60, seed=2)
bark("bark_spruce", (38, 30, 27), (112, 94, 80), crack=0.5, streak=50, seed=3)
bark("bark_beech",  (92, 90, 84), (160, 158, 150), crack=0.15, streak=30, seed=4)
bark("bark_birch",  (200, 198, 190), (240, 238, 232), crack=0.2, streak=25, seed=5, birch=True)
bark("bark_young",  (70, 58, 40), (125, 108, 78), crack=0.3, streak=30, seed=6)
broad("leaf_broad_a", (88, 140, 38), 11)
broad("leaf_broad_b", (50, 105, 36), 12)
broad("leaf_broad_c", (128, 154, 40), 13)
needles("needle_a", (34, 82, 62), 21)
needles("needle_b", (70, 100, 40), 22)
print(sorted(os.listdir(OUT)))