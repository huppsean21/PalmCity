# Parody shop signs and product packaging textures for the storefront kit (OFL fonts, our own brands; no real or GTA brands)
import os, random, sys
from PIL import Image, ImageDraw, ImageFont, ImageFilter
G = "/usr/share/fonts/truetype/sand-box/google/"
def font(name, size):
    for root, _, files in os.walk(G + name):
        for f in sorted(files):
            if f.endswith(".ttf"): return ImageFont.truetype(os.path.join(root, f), size)
    return ImageFont.load_default()
OUT = os.path.join(os.path.dirname(os.path.abspath(__file__)), "tex"); os.makedirs(OUT, exist_ok=True)

def weather(img, rng, amount=1.0):
    # sun fade, dirt specks and rain streaks from the top edge
    w, h = img.size
    fade = Image.new("RGB", (w, h), (235, 225, 205)); img = Image.blend(img, fade, 0.10 * amount)
    d = ImageDraw.Draw(img, "RGBA")
    for _ in range(int(900 * amount)):
        x, y = rng.randrange(w), rng.randrange(h); r = rng.choice((1, 1, 2, 3))
        d.ellipse((x, y, x + r, y + r), fill=(40, 34, 28, rng.randrange(30, 110)))
    for _ in range(int(60 * amount)):
        x = rng.randrange(w); L = rng.randrange(h // 4, h)
        d.rectangle((x, 0, x + rng.choice((2, 3, 5)), L), fill=(30, 26, 22, rng.randrange(18, 45)))
    return img.filter(ImageFilter.GaussianBlur(0.6))

SIGNS = {
    # name: (text, sub, bg, fg, accent, font, emblem)
    "gator_bites": ("GATOR BITES", "BURGERS  FRIES  SHAKES", (24, 92, 40), (255, 214, 64), (200, 40, 30), "Anton", "gator"),
    "binko_hood": ("BINKO", "CLOTHES FOR LESS", (20, 40, 110), (255, 255, 255), (230, 60, 50), "Archivo Black", "tag"),
    "liquor_hut": ("LIQUOR HUT", "COLD BEER  LOTTO  ATM", (130, 20, 22), (255, 236, 200), (250, 190, 40), "Bebas Neue", "bottle"),
    "palm_mart": ("PALM MART 24/7", "OPEN ALL NIGHT", (240, 240, 232), (210, 30, 30), (20, 120, 60), "Alfa Slab One", "palm"),
}

def emblem(d, kind, box, fg, accent):
    x0, y0, x1, y1 = box; cx, cy = (x0 + x1) // 2, (y0 + y1) // 2; r = (y1 - y0) // 2
    d.ellipse((cx - r, cy - r, cx + r, cy + r), fill=accent, outline=fg, width=8)
    if kind == "gator":   # a cartoon jaw
        d.polygon([(cx - r * .7, cy), (cx + r * .7, cy - r * .35), (cx + r * .7, cy - r * .05)], fill=fg)
        d.polygon([(cx - r * .7, cy + 6), (cx + r * .7, cy + r * .35), (cx + r * .7, cy + r * .05)], fill=fg)
        for k in range(5): d.polygon([(cx - r * .4 + k * r * .25, cy - 6), (cx - r * .3 + k * r * .25, cy + 10), (cx - r * .2 + k * r * .25, cy - 6)], fill=(255, 255, 255))
    elif kind == "tag":
        d.rectangle((cx - r * .5, cy - r * .6, cx + r * .5, cy + r * .6), fill=fg); d.ellipse((cx - 10, cy - r * .45, cx + 10, cy - r * .45 + 20), fill=accent)
    elif kind == "bottle":
        d.rectangle((cx - r * .2, cy - r * .2, cx + r * .2, cy + r * .7), fill=fg); d.rectangle((cx - r * .08, cy - r * .7, cx + r * .08, cy - r * .2), fill=fg)
    elif kind == "palm":
        d.rectangle((cx - 6, cy - r * .2, cx + 6, cy + r * .75), fill=(110, 70, 30))
        for a in range(6):
            import math; t = math.pi * (0.1 + a / 6.5)
            d.line((cx, cy - r * .2, cx + math.cos(t) * r * .8, cy - r * .2 - math.sin(t) * r * .55), fill=fg, width=14)

for key, (text, sub, bg, fg, accent, fname, kind) in SIGNS.items():
    rng = random.Random(key)
    W, H = 2048, 256
    img = Image.new("RGB", (W, H), bg); d = ImageDraw.Draw(img)
    d.rectangle((6, 6, W - 7, H - 7), outline=accent, width=10)
    emblem(d, kind, (40, 28, 240, 228), fg, accent)
    f = font(fname, 128)
    tw = d.textlength(text, font=f)
    while tw > W - 640: f = font(fname, f.size - 8); tw = d.textlength(text, font=f)
    x = 280 + (W - 320 - 280 - tw) / 2
    d.text((x + 6, 26 + 6), text, font=f, fill=tuple(int(c * 0.35) for c in bg))   # drop shadow
    d.text((x, 26), text, font=f, fill=fg)
    fs = font("Oswald", 46); d.text((W - 300 - d.textlength(sub, font=fs) / 2, 200), "", font=fs)
    d.text((280 + (W - 600 - d.textlength(sub, font=fs)) / 2, 196), sub, font=fs, fill=fg)
    img = weather(img, rng, 1.0 if "hood" in key else 0.6)
    img.save(os.path.join(OUT, f"sign_{key}.png"))

# packaging: eight product faces, each its own little parody brand
BRANDS = [("FIZZLE", (220, 30, 40), (255, 255, 255)), ("PALM PUFFS", (250, 200, 30), (120, 30, 20)), ("KRUNCH-O", (30, 110, 200), (255, 230, 60)),
          ("GATOR GUM", (40, 160, 70), (255, 255, 255)), ("SURF SODA", (20, 170, 200), (255, 255, 255)), ("BAYOU JERKY", (120, 60, 30), (255, 200, 120)),
          ("DUST BUNNY", (240, 240, 235), (60, 60, 160)), ("NITRO NUTS", (30, 30, 34), (255, 120, 20))]
for i, (name, bg, fg) in enumerate(BRANDS):
    rng = random.Random(name)
    img = Image.new("RGB", (256, 384), bg); d = ImageDraw.Draw(img)
    d.rectangle((0, 250, 256, 384), fill=tuple(min(255, int(c * 0.75 + 40)) for c in bg))
    d.ellipse((60, 260, 196, 370), fill=fg)
    f = font("Anton", 64); tw = d.textlength(name, font=f)
    while tw > 236: f = font("Anton", f.size - 4); tw = d.textlength(name, font=f)
    d.text(((256 - tw) / 2, 60), name, font=f, fill=fg)
    d.rectangle((20, 170, 236, 190), fill=fg); d.text((30, 200), "NEW!  BIG SIZE", font=font("Oswald", 30), fill=fg)
    img = weather(img, rng, 0.25)
    img.save(os.path.join(OUT, f"pack_{i}.png"))
print("signs and packs done")
