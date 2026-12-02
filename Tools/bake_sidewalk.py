"""Bakes the sidewalk Concrete albedo + normal (2048 px, tileable, one tile = 4 m on a sidewalk).
Base is CC0 ambientCG Concrete034 (colour + NormalGL), darkened and greyed, then 3x3 slabs (1.33 m) with per-slab tint,
grimy joints and slab-edge soot, hairline cracks, oil and rust stains, gum spots, tyre-dirt streaks.  numpy + PIL only."""
import sys, numpy as np
from PIL import Image, ImageDraw, ImageFilter
rng = np.random.default_rng(1993)
S = 2048
src = sys.argv[1]; out = sys.argv[2]
col = np.asarray(Image.open(f'{src}/Concrete034_1K-JPG_Color.jpg').convert('RGB').resize((S, S), Image.LANCZOS), np.float32) / 255
nrm = np.asarray(Image.open(f'{src}/Concrete034_1K-JPG_NormalGL.jpg').convert('RGB').resize((S, S), Image.LANCZOS), np.float32) / 255
def blur(a, r):
    im = Image.fromarray((np.clip(a, 0, 1) * 255).astype(np.uint8)); 
    # wrap-safe blur: tile 3x3, blur, crop
    big = Image.new(im.mode, (S * 3, S * 3))
    for i in range(3):
        for j in range(3): big.paste(im, (i * S, j * S))
    big = big.filter(ImageFilter.GaussianBlur(r))
    return np.asarray(big.crop((S, S, 2 * S, 2 * S)), np.float32) / 255
def fbm(freq, oct=5, seed=0):
    r = np.random.default_rng(seed); acc = np.zeros((S, S), np.float32); amp = 1; tot = 0
    for o in range(oct):
        f = freq * 2 ** o
        g = r.random((f, f)).astype(np.float32)
        up = np.asarray(Image.fromarray(g).resize((S, S), Image.BICUBIC), np.float32)
        acc += up * amp; tot += amp; amp *= 0.5
    acc /= tot; return (acc - acc.min()) / (acc.max() - acc.min())
lum0 = col.mean(2, keepdims=True)
# grey, warm-neutral, mid-dark concrete (CC0 base is near white)
base = lum0 * np.array([1.0, 0.985, 0.955], np.float32)
base = (base - base.mean()) * 1.35 + 0.545
# slab layout: 3x3 slabs per tile
N = 3; yy, xx = np.mgrid[0:S, 0:S].astype(np.float32)
sx = (xx / S * N); sy = (yy / S * N)
fx = sx - np.floor(sx); fy = sy - np.floor(sy)
slab_id = (np.floor(sx).astype(int) * 7 + np.floor(sy).astype(int) * 13)
tint = rng.uniform(-0.07, 0.07, 64).astype(np.float32)[slab_id % 64]
warm = rng.uniform(-0.02, 0.02, 64).astype(np.float32)[(slab_id * 3) % 64]
base = base + tint[..., None] + np.stack([warm, 0 * warm, -warm], -1)
# edge distance in slab (0 at joint)
ed = np.minimum(np.minimum(fx, 1 - fx), np.minimum(fy, 1 - fy)) * (S / N)   # px
joint = np.clip(1 - ed / 4.5, 0, 1) ** 1.2                  # ~1 cm dark groove
soot = np.clip(1 - ed / 60, 0, 1) ** 2                      # grime gathers at slab edges
big = fbm(6, 5, 3); mid = fbm(24, 4, 9); fine = fbm(96, 3, 5)
dirt = np.clip((big - 0.35) * 1.6, 0, 1) * 0.16 + np.clip((mid - 0.5) * 2.0, 0, 1) * 0.07
img = base * (1 - dirt[..., None]) 
img = img * (1 - soot[..., None] * (0.10 + 0.10 * big[..., None]))
img = img * (1 - joint[..., None] * 0.55)
img = img + (fine[..., None] - 0.5) * 0.05
# tyre / shoe streaks: faint elongated darker bands
st = fbm(3, 3, 21); strk = np.asarray(Image.fromarray(fbm(48, 2, 31)).resize((S, S // 16), Image.BICUBIC).resize((S, S), Image.BICUBIC), np.float32)
img = img * (1 - np.clip((strk - 0.55) * 2, 0, 1)[..., None] * 0.10)
# stains: oil (dark brown-black, soft), rust (orange-brown), gum (dark grey/pink-grey, hard edge)
canvas = Image.new('RGBA', (S, S), (0, 0, 0, 0)); d = ImageDraw.Draw(canvas)
def wrapdraw(fn):
    for ox in (-S, 0, S):
        for oy in (-S, 0, S): fn(ox, oy)
for _ in range(26):   # oil
    cx, cy, r = rng.uniform(0, S), rng.uniform(0, S), rng.uniform(25, 95)
    def f(ox, oy): d.ellipse([cx + ox - r, cy + oy - r * rng.uniform(.5, 1), cx + ox + r, cy + oy + r], fill=(25, 22, 20, int(rng.uniform(45, 95))))
    wrapdraw(f)
oil = canvas.filter(ImageFilter.GaussianBlur(14))
canvas2 = Image.new('RGBA', (S, S), (0, 0, 0, 0)); d2 = ImageDraw.Draw(canvas2)
for _ in range(14):   # rust
    cx, cy, r = rng.uniform(0, S), rng.uniform(0, S), rng.uniform(15, 45)
    def f(ox, oy): d2.ellipse([cx + ox - r, cy + oy - r, cx + ox + r, cy + oy + r * 1.4], fill=(120, 62, 30, int(rng.uniform(40, 80))))
    wrapdraw(f)
rust = canvas2.filter(ImageFilter.GaussianBlur(10))
canvas3 = Image.new('RGBA', (S, S), (0, 0, 0, 0)); d3 = ImageDraw.Draw(canvas3)
gum = np.zeros((S, S), np.float32)
pts = []
for _ in range(70):  # gum: clusters near the slab joints and walking lines
    cx, cy = rng.uniform(0, S), rng.uniform(0, S); r = rng.uniform(5, 12)
    c = int(rng.uniform(85, 125)); tintp = int(rng.uniform(0, 14))
    def f(ox, oy): d3.ellipse([cx + ox - r, cy + oy - r * rng.uniform(.7, 1), cx + ox + r, cy + oy + r], fill=(c + tintp, c, c + 2, 235))
    wrapdraw(f); pts.append((cx, cy, r))
gumimg = canvas3.filter(ImageFilter.GaussianBlur(1.1))
def over(a, layer, k=1.0):
    la = np.asarray(layer, np.float32) / 255; rgb = la[..., :3]; al = la[..., 3:4] * k
    return a * (1 - al) + rgb * al
img = over(img, oil, 1.0); img = over(img, rust, 1.0); img = over(img, gumimg, 1.0)
# cracks: hairline random walks, some running joint to joint, drawn wrapped, dark with a lighter lip
cr = Image.new('L', (S, S), 0); dc = ImageDraw.Draw(cr)
hh = np.zeros((S, S), np.float32)
for k in range(22):
    x, y = rng.uniform(0, S), rng.uniform(0, S); a = rng.uniform(0, 6.283); L = rng.integers(120, 520); pts = [(x, y)]
    w = rng.uniform(1.4, 2.8)
    for i in range(int(L / 6)):
        a += rng.normal(0, 0.28); x += np.cos(a) * 6; y += np.sin(a) * 6; pts.append((x, y))
        if rng.random() < 0.012 and i > 8:   # branch
            bx, by, ba = x, y, a + rng.choice([-1, 1]) * rng.uniform(.5, 1.1); bp = [(bx, by)]
            for j in range(rng.integers(6, 24)): ba += rng.normal(0, 0.3); bx += np.cos(ba) * 6; by += np.sin(ba) * 6; bp.append((bx, by))
            for ox in (-S, 0, S):
                for oy in (-S, 0, S): dc.line([(px + ox, py + oy) for px, py in bp], fill=255, width=1)
    for ox in (-S, 0, S):
        for oy in (-S, 0, S): dc.line([(px + ox, py + oy) for px, py in pts], fill=255, width=int(round(w)))
crm = np.asarray(cr.filter(ImageFilter.GaussianBlur(0.8)), np.float32) / 255
img = img * (1 - crm[..., None] * 0.62)
img = np.clip(img, 0, 1)
Image.fromarray((img * 255).astype(np.uint8)).save(out + '/Concrete.jpg', quality=93)
# normal: base CC0 normal (GL) + height of joints/cracks/gum
hgt = -joint * 1.0 - crm * 0.7 + (np.asarray(Image.fromarray(gum), np.float32))
gh = blur(np.clip(-joint * 0.5 - crm * 0.35 + 0.5, 0, 1), 0.9) * 2 - 1
dx = np.roll(gh, -1, 1) - np.roll(gh, 1, 1); dy = np.roll(gh, -1, 0) - np.roll(gh, 1, 0)
n = nrm * 2 - 1
n[..., 0] += -dx * 9.0; n[..., 1] += dy * 9.0     # image y runs down; GL green = up
n /= np.linalg.norm(n, axis=2, keepdims=True)
Image.fromarray(((n * 0.5 + 0.5) * 255).astype(np.uint8)).save(out + '/Concrete_n.jpg', quality=93)
print('mean', img.mean(axis=(0, 1)))
