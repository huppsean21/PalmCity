"""Faithful numpy ports of SmokeTest.World.cs CloudQuality and CloudStepEdge (same classifiers, same maths)."""
import numpy as np

def _prep(px):
    r, g, b = px[..., 0], px[..., 1], px[..., 2]
    lum = r * 0.2126 + g * 0.7152 + b * 0.0722
    sat = px.max(-1) - px.min(-1)
    cloud = (sat < 0.12) & (lum > 0.35)
    sky = (~cloud) & (b > r)
    return lum, cloud, sky

def cloud_quality(px):
    H, W = px.shape[:2]; lum, cloud, sky = _prep(px)
    cover = cloud.sum() / (H * W)
    if cloud.sum() < 50 or sky.sum() < 50: return cover, 0.0, 0.0
    cl = np.sort(lum[cloud]); shade = cl[int(len(cl) * 0.9)] - cl[int(len(cl) * 0.1)]
    contrast = max(0.02, cl.mean() - lum[sky].mean())
    c = cloud[1:-1, 1:-1]
    interior = c & cloud[1:-1, :-2] & cloud[1:-1, 2:] & cloud[:-2, 1:-1] & cloud[2:, 1:-1]
    edge = c & ~interior
    gx = (lum[1:-1, 2:] - lum[1:-1, :-2]) * 0.5; gy = (lum[2:, 1:-1] - lum[:-2, 1:-1]) * 0.5
    g = np.sqrt(gx * gx + gy * gy)[edge]
    return cover, (g.mean() / contrast if len(g) else 0.0), shade

def step_edge(px):
    H, W = px.shape[:2]; lum, cloud, sky = _prep(px)
    if cloud.sum() < 50 or sky.sum() < 50: return 0.0
    contrast = max(0.02, lum[cloud].mean() - lum[sky].mean())
    tot = 0.0; n = 0
    c = cloud[1:-1, 1:-1]
    nbs = [(cloud[1:-1, :-2], lum[1:-1, :-2]), (cloud[1:-1, 2:], lum[1:-1, 2:]), (cloud[:-2, 1:-1], lum[:-2, 1:-1]), (cloud[2:, 1:-1], lum[2:, 1:-1])]
    best = np.zeros_like(lum[1:-1, 1:-1]); edge = np.zeros_like(c)
    for nc, nl in nbs:
        m = c & ~nc; edge |= m
        best = np.where(m, np.maximum(best, np.abs(lum[1:-1, 1:-1] - nl)), best)
    return best[edge].mean() / contrast if edge.any() else 0.0
