import numpy as np, sys
from PIL import Image
import sky_mock as s, metrics as m
from scipy.ndimage import gaussian_filter, zoom
# 1. synthetic cases for the proof: hard clean silhouette vs smeared, on a flat white blob field over flat blue
def synth(smear):
    H, W = 180, 320
    yy, xx = np.mgrid[0:H, 0:W].astype(np.float32)
    f = np.zeros((H, W), np.float32)
    for cx, cy, r in [(90, 70, 45), (220, 110, 55), (160, 40, 30)]:
        f = np.maximum(f, (((xx - cx) ** 2 + (yy - cy) ** 2) < r * r).astype(np.float32))
    if smear > 0: f = gaussian_filter(f, smear)
    sky = np.array([0.45, 0.62, 0.85]); cl = np.array([0.92, 0.92, 0.92])
    return f[..., None] * cl + (1 - f[..., None]) * sky
for name, sm in [('hard clean silhouette', 0), ('1px antialias', 0.6), ('smeared (sigma 2.5 px)', 2.5)]:
    px = synth(sm); c, e, sh = m.cloud_quality(px); st = m.step_edge(px)
    print(f'synthetic {name:26s} cover={c:.2f} edge={e:.2f} step={st:.2f}')
# 2. mock dome at the smoke view: eye pitched 42 deg toward -z at 13:00, 320x180, several wind times
sun, P = s.scenario('n', 13, 0.38, 0.0, 0.0)
sun_ang = np.arctan2(sun[2], sun[0])
for fov in (60,):
    for t in (60, 100, 120, 140, 200, 300):
        d = s.camera_dirs(320, 180, 42, 180, fov)
        rgb, a = s.sky(d, sun_ang, P, t=t, sun=sun)
        px = s.tonemap(rgb).astype(np.float32) / 255.0
        c, e, sh = m.cloud_quality(px); st = m.step_edge(px)
        print(f'dome noon fov{fov} t={t:4d} cover={c:.2f} edge={e:.2f} step={st:.2f} shade={sh:.2f}')
