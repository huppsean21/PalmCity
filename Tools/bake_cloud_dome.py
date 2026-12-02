#!/usr/bin/env python3
"""Bake the Palm City cloud dome texture offline (tileable Perlin-Worley fBm; no photos, no third-party assets).

Output: a 2048x2048 RGBA PNG, sampled as linear data by the PalmCity/Sky shader.
  R  cumulus density: Perlin fBm remapped by inverted Worley (the 'Perlin-Worley' of real-time cloud rendering)
  G  billow detail: finer inverted Worley used to erode edges into cauliflower lobes
  B  wisps: anisotropic stretched fBm (high thin streaks), used by the cirrus layer
  A  macro coverage: very low frequency fBm that decides where the sky is clear and where it is cloudy

Run:  python3 Tools/bake_cloud_dome.py Assets/Resources/Sky/CloudDome.png   (numpy + Pillow; seed is fixed so it is repeatable)
"""
import sys
import numpy as np
from PIL import Image

N = 2048
rng = np.random.default_rng(20261202)


def fade(t):
    return t * t * t * (t * (t * 6 - 15) + 10)


def perlin(fx, fy):
    """Tileable gradient noise, fx x fy lattice cells over the texture. Returns N x N in about -1..1."""
    ang = rng.uniform(0, 2 * np.pi, (fy, fx)).astype(np.float32)
    gx, gy = np.cos(ang), np.sin(ang)
    xs = (np.arange(N, dtype=np.float32) + 0.5) / N * fx
    ys = (np.arange(N, dtype=np.float32) + 0.5) / N * fy
    x0 = np.floor(xs).astype(int); y0 = np.floor(ys).astype(int)
    tx = (xs - x0).astype(np.float32); ty = (ys - y0).astype(np.float32)
    x1 = (x0 + 1) % fx; y1 = (y0 + 1) % fy; x0 %= fx; y0 %= fy

    def dot(ix, iy, dx, dy):
        return gx[np.ix_(iy, ix)] * dx[None, :] + gy[np.ix_(iy, ix)] * dy[:, None]

    n00 = dot(x0, y0, tx, ty); n10 = dot(x1, y0, tx - 1, ty)
    n01 = dot(x0, y1, tx, ty - 1); n11 = dot(x1, y1, tx - 1, ty - 1)
    u = fade(tx)[None, :]; v = fade(ty)[:, None]
    return ((n00 * (1 - u) + n10 * u) * (1 - v) + (n01 * (1 - u) + n11 * u) * v) * np.float32(1.41)


def fbm(freqs, amps, fy_scale=1.0):
    out = np.zeros((N, N), np.float32); tot = 0.0
    for f, a in zip(freqs, amps):
        out += a * perlin(max(1, int(round(f))), max(1, int(round(f * fy_scale))))
        tot += a
    return out / tot


def worley(cells):
    """Tileable cellular noise: distance to the nearest feature point, 0..~1 (cell units)."""
    pts = rng.uniform(0, 1, (cells, cells, 2)).astype(np.float32)
    xs = (np.arange(N, dtype=np.float32) + 0.5) / N * cells
    ys = (np.arange(N, dtype=np.float32) + 0.5) / N * cells
    cx = np.floor(xs).astype(int); cy = np.floor(ys).astype(int)
    best = np.full((N, N), 9.0, np.float32)
    for dy in (-1, 0, 1):
        for dx in (-1, 0, 1):
            ix = (cx + dx) % cells; iy = (cy + dy) % cells
            px = (cx + dx)[None, :] + pts[np.ix_(iy, ix)][..., 0] - xs[None, :]
            py = (cy + dy)[:, None] + pts[np.ix_(iy, ix)][..., 1] - ys[:, None]
            best = np.minimum(best, px * px + py * py)
    return np.sqrt(best)


def inv_worley_fbm(cells, weights):
    out = np.zeros((N, N), np.float32)
    for c, w in zip(cells, weights):
        out += w * (1.0 - np.clip(worley(c) * 1.1, 0, 1))
    return out / sum(weights)


def norm01(a, lo=2, hi=98):
    l, h = np.percentile(a, [lo, hi])
    return np.clip((a - l) / max(h - l, 1e-6), 0, 1).astype(np.float32)


def main(out):
    base = norm01(fbm([2, 4, 8, 16, 32, 64], [0.5, 0.32, 0.2, 0.1, 0.05, 0.025]))
    wor = norm01(inv_worley_fbm([3, 6, 12], [0.55, 0.30, 0.15]))
    # remap(perlin, 0, 1, worley, 1): perlin sets the big shapes, worley carves cauliflower lobes into them
    pw = wor + base * (1 - wor)
    pw = norm01(pw, 1, 99)
    billow = norm01(inv_worley_fbm([24, 48, 96], [0.5, 0.3, 0.2]))
    wisp = norm01(fbm([3, 6, 12, 24], [0.5, 0.3, 0.15, 0.05], fy_scale=4.0))
    macro = norm01(fbm([2, 4, 8], [0.55, 0.3, 0.15]))
    img = np.stack([pw, billow, wisp, macro], axis=-1)
    Image.fromarray((img * 255 + 0.5).astype(np.uint8), 'RGBA').save(out, optimize=True)
    print('wrote', out, 'mean RGBA', img.reshape(-1, 4).mean(0).round(3), 'p10/p90 R', np.percentile(pw, [10, 90]).round(3))


if __name__ == '__main__':
    main(sys.argv[1] if len(sys.argv) > 1 else 'CloudDome.png')
