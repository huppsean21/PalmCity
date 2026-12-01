"""Builds the leaf, palm frond and chain-link cut-out textures for Palm City.
Leaves come from ambientCG LeafSet022 (CC0, https://ambientcg.com/view?id=LeafSet022): the photographed leaves are cut
out, regraded to a dusty Californian olive, and scattered onto cards (leaf clusters) or laid along a stem (palm fronds)."""
import random, math, sys
from PIL import Image, ImageDraw, ImageEnhance, ImageFilter
import numpy as np

SRC = sys.argv[1] if len(sys.argv) > 1 else 'LeafSet022'
OUT = sys.argv[2] if len(sys.argv) > 2 else '.'
col = Image.open(f'{SRC}/LeafSet022_1K-PNG_Color.png').convert('RGB')
op = Image.open(f'{SRC}/LeafSet022_1K-PNG_Opacity.png').convert('L')
W, H = col.size
# the atlas is 3 x 2 leaves
leaves = []
for j in range(2):
    for i in range(3):
        box = (i * W // 3, j * H // 2, (i + 1) * W // 3, (j + 1) * H // 2)
        c = col.crop(box); a = op.crop(box)
        bb = a.getbbox(); c = c.crop(bb); a = a.crop(bb)
        leaf = c.convert('RGBA'); leaf.putalpha(a)
        leaves.append(leaf)

def grade(img, sat, bright, warm):
    rgb = img.convert('RGB'); alpha = img.getchannel('A')
    rgb = ImageEnhance.Color(rgb).enhance(sat)
    rgb = ImageEnhance.Brightness(rgb).enhance(bright)
    arr = np.asarray(rgb).astype(float)
    arr[..., 0] *= 1 + warm; arr[..., 2] *= 1 - warm
    out = Image.fromarray(np.clip(arr, 0, 255).astype('uint8')).convert('RGBA'); out.putalpha(alpha)
    return out

def bleed(img, back):
    # fill transparent texels with the leaf colour so mip maps have no dark halo
    rgb = Image.new('RGB', img.size, back); rgb.paste(img.convert('RGB'), (0, 0), img.getchannel('A'))
    blur = rgb.filter(ImageFilter.GaussianBlur(6))
    out = blur.copy(); out.paste(rgb, (0, 0), img.getchannel('A'))
    out = out.convert('RGBA'); out.putalpha(img.getchannel('A'))
    return out

rng = random.Random(7)
# --- leaf cluster card: twigs and ~70 leaves pointing outwards from a centre ---
S = 512
card = Image.new('RGBA', (S, S), (0, 0, 0, 0))
d = ImageDraw.Draw(card)
twigs = []
for k in range(7):
    ang = rng.uniform(0, 2 * math.pi); length = rng.uniform(150, 230)
    x0, y0 = S / 2 + rng.uniform(-20, 20), S / 2 + rng.uniform(-20, 20)
    x1, y1 = x0 + math.cos(ang) * length, y0 + math.sin(ang) * length
    d.line([(x0, y0), (x1, y1)], fill=(74, 60, 44, 255), width=4)
    twigs.append((x0, y0, x1, y1, ang))
for n in range(120):
    x0, y0, x1, y1, ang = rng.choice(twigs)
    t = rng.uniform(0.25, 1.0)
    px, py = x0 + (x1 - x0) * t, y0 + (y1 - y0) * t
    leaf = rng.choice(leaves)
    size = rng.uniform(60, 95)
    lw, lh = leaf.size
    sc = size / max(lw, lh)
    l = leaf.resize((max(4, int(lw * sc)), max(4, int(lh * sc))), Image.LANCZOS)
    l = grade(l, rng.uniform(0.55, 0.8), rng.uniform(0.62, 0.95), rng.uniform(0.02, 0.10))
    rot = math.degrees(-(ang + rng.uniform(-0.9, 0.9))) - 90 + rng.choice([0, 180]) * 0
    l = l.rotate(rot, expand=True, resample=Image.BICUBIC)
    card.alpha_composite(l, (int(px - l.width / 2), int(py - l.height / 2)))
a = np.asarray(card.getchannel('A')); card.putalpha(Image.fromarray(np.where(a > 110, 255, 0).astype('uint8')))
bleed(card, (70, 82, 40)).save(f'{OUT}/Leaves.png')

# --- palm frond: 128 x 512, stem down the middle (v runs along the frond), narrow leaflets slanting outwards ---
FW, FH = 128, 512
fr = Image.new('RGBA', (FW, FH), (0, 0, 0, 0))
d = ImageDraw.Draw(fr)
d.line([(FW / 2, 0), (FW / 2, FH)], fill=(150, 138, 84, 255), width=4)
for y in range(8, FH - 6, 7):
    t = y / FH
    span = 0.5 * math.sin(math.pi * min(1, t * 0.96 + 0.03)) ** 0.5 * FW
    for side in (-1, 1):
        leaf = rng.choice(leaves)
        length = span * rng.uniform(0.85, 1.05)
        if length < 6: continue
        l = leaf.resize((max(3, int(length * 0.16)), max(4, int(length))), Image.LANCZOS)   # stretched thin like a palm leaflet
        l = grade(l, rng.uniform(0.45, 0.7), rng.uniform(0.75, 1.05), rng.uniform(0.05, 0.14))
        if rng.random() < 0.08:   # a few dry brown leaflets
            l = grade(l, 0.3, 1.1, 0.25)
        ang = -side * rng.uniform(58, 72)
        l = l.rotate(ang, expand=True, resample=Image.BICUBIC)
        cx = FW / 2 + side * length * 0.45 * math.sin(math.radians(abs(ang)))
        cy = y + length * 0.42 * math.cos(math.radians(abs(ang)))
        fr.alpha_composite(l, (int(cx - l.width / 2), int(cy - l.height / 2)))
a = np.asarray(fr.getchannel('A')); fr.putalpha(Image.fromarray(np.where(a > 100, 255, 0).astype('uint8')))
bleed(fr, (110, 112, 60)).save(f'{OUT}/Frond.png')

# --- chain link: galvanised diamond mesh with alpha, one 256 tile = 4 x 4 diamonds ---
C = 256
cl = Image.new('RGBA', (C, C), (150, 152, 150, 0))
d = ImageDraw.Draw(cl)
step = C // 4
for k in range(-4, 9):
    d.line([(k * step, 0), (k * step + C, C)], fill=(158, 160, 158, 255), width=5)
    d.line([(k * step, C), (k * step + C, 0)], fill=(140, 142, 140, 255), width=5)
cl.save(f'{OUT}/ChainLink.png')
print('ok')
