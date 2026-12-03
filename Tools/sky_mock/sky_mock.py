"""Offline mock of PalmCity/Sky + dome cloud layer. Same math as the HLSL (Sky.shader), so looks and the cloud checks can be
tuned before spending a Unity ticket. Background is the real Poly Haven CC0 panoramas the game uses."""
import numpy as np
from PIL import Image

def read_hdr(path):
    f = open(path, 'rb'); w = h = 0
    while True:
        line = f.readline()
        if line.startswith(b'-Y'):
            p = line.split(); h = int(p[1]); w = int(p[3]); break
    img = np.zeros((h, w, 4), np.uint8)
    for y in range(h):
        a = f.read(4)
        assert a[0] == 2 and a[1] == 2, 'not new-RLE'
        for c in range(4):
            x = 0
            while x < w:
                n = f.read(1)[0]
                if n > 128:
                    v = f.read(1)[0]; n -= 128; img[y, x:x + n, c] = v
                else:
                    img[y, x:x + n, c] = np.frombuffer(f.read(n), np.uint8)
                x += n
    e = img[..., 3].astype(np.int32)
    scale = np.where(e == 0, 0.0, np.ldexp(1.0, e - 136))
    return (img[..., :3].astype(np.float32) * scale[..., None].astype(np.float32))

PANO = {k: read_hdr(f'{k}.hdr') for k in ('Day', 'Dusk', 'Night', 'Overcast')}
DOME = np.asarray(Image.open('CloudDome.png')).astype(np.float32) / 255.0   # H,W,4

def tex(uv, ch, lod_blur=0):
    """Repeat-wrapped bilinear sample of the dome texture channel (uv arrays, shape [...,2])."""
    H, W = DOME.shape[:2]
    x = (uv[..., 0] % 1.0) * W - 0.5; y = (uv[..., 1] % 1.0) * H - 0.5
    x0 = np.floor(x).astype(int); y0 = np.floor(y).astype(int); tx = (x - x0)[..., None] if False else (x - x0); ty = y - y0
    x1 = (x0 + 1) % W; y1 = (y0 + 1) % H; x0 %= W; y0 %= H
    T = DOME[..., ch]
    return (T[y0, x0] * (1 - tx) + T[y0, x1] * tx) * (1 - ty) + (T[y1, x0] * (1 - tx) + T[y1, x1] * tx) * ty

def pano(name, d, offset, sun_ang):
    ang = np.arctan2(d[..., 2], d[..., 0]) - sun_ang + offset
    u = (0.5 - ang / (2 * np.pi)) % 1.0
    v = 0.5 + np.arcsin(np.clip(d[..., 1], -1, 1)) / np.pi
    P = PANO[name]; H, W = P.shape[:2]
    x = np.clip((u * W).astype(int), 0, W - 1); y = np.clip(((1 - v) * H).astype(int), 0, H - 1)   # hdr rows go top-down
    return P[y, x]

OFFS = np.array([(0.5 - 0.5997), (0.5 - 0.6044), (0.5 - 0.6239), (0.5 - 0.582)]) * 2 * np.pi
SCALES = np.array([1.25, 1.0, 0.08, 0.95])

def smoothstep(a, b, x):
    t = np.clip((x - a) / (b - a), 0, 1); return t * t * (3 - 2 * t)

def lerp(a, b, t): return a + (b - a) * t

def clouds(d, P, t, sun, base_sky):
    """Returns (rgb after cloud layer, cloud alpha). P: dict of weather/tod params. d: unit dirs [...,3], sun: unit vec."""
    up = np.maximum(d[..., 1], 0.0)
    p = np.stack([d[..., 0], d[..., 2]], -1) / (up + 0.16)[..., None]
    wind = np.array([0.25, 0.083333]) * t + np.array(P.get('uv0', (0.0, 0.0)))   # t = game hour; 24 h = 6 x 2 tiles so midnight wraps seamlessly
    sunxz = np.array([sun[0], sun[2]]); sunxz = sunxz / max(np.linalg.norm(sunxz), 1e-4)
    cover, dark, duskW, nightW = P['cover'], P['dark'], P['duskW'], P['nightW']
    uv = p * 0.20 + wind
    macro = tex(p * 0.10 + 0.3 + wind * 0.5, 3)
    # low band of dark cloud at the horizon at dusk and under storms
    band = 1.0 - smoothstep(0.04, 0.50, up)
    cov = np.clip(cover + 0.22 * duskW + 0.40 * duskW * band + 0.2 * dark * band, 0, 1)
    dens = tex(uv, 0) * (0.55 + 0.9 * macro)
    dens -= (1.0 - tex(uv * 2.0, 1)) * 0.16
    thr = 1.0 - 0.94 * cov
    w = lerp(0.075, 0.30, np.clip(dark + (cover - 0.6) * 1.2, 0, 1))   # rim-glow width
    gy_, gx_ = np.gradient(dens) if dens.ndim == 2 else (0, 0)
    fw = (np.abs(gx_) + np.abs(gy_)) if dens.ndim == 2 else 0.0          # fwidth(dens): density change per screen pixel
    soft = np.clip(dark + (cover - 0.6) * 1.2, 0, 1)                    # storms and overcast are soft sheets, fair-weather cumulus rims are crisp
    alpha = smoothstep(thr, thr + lerp(0.004, 0.30, soft), dens)   # fair-weather rims are a hard cut (the density already carries the lobes); storms soften
    # light: thickness toward the sun makes shade, thin rims facing the sun glow
    base_d = tex(uv, 0) * (0.55 + 0.9 * macro)
    dS = tex(uv + sunxz * 0.028, 0) * (0.55 + 0.9 * macro)       # soft lobes: thickness toward the sun makes the shade, not pixel noise
    toward = np.clip(0.55 - (dS - base_d) * 13.0, 0, 1)
    core = np.clip((dens - thr) / 0.55, 0, 1)
    az0 = d[..., 0] * sunxz[0] + d[..., 2] * sunxz[1]
    toward = toward * lerp(1.0, 0.15 + 0.85 * smoothstep(-0.1, 0.9, az0), duskW)   # at dusk only the sun side of the bank is lit
    lit_col = np.array(P['lit']); shade_col = np.array(P['shade'])
    col = lerp(shade_col, lit_col, (toward * (1 - 0.85 * core))[..., None]) * (1.0 - lerp(0.46, 0.18, dark) * core)[..., None] * (0.86 + 0.28 * tex(uv * 2.0, 1))[..., None]
    col = col * (1.0 - 0.30 * (1.0 - dark) * core * smoothstep(0.85, 0.15, up))[..., None]
    rim = (1.0 - np.clip((dens - thr) / (w * 1.1 + 0.012), 0, 1)) * smoothstep(-0.3, 0.8, d[..., 0] * sunxz[0] + d[..., 2] * sunxz[1])
    col = col + (np.array(P['rim']) * (rim * toward)[..., None])
    # dusk underglow: the bottom edge of the dark bank burns orange toward the sun
    az = d[..., 0] * sunxz[0] + d[..., 2] * sunxz[1]
    glow = (duskW * (1 - core) * band * smoothstep(0.0, 1.0, az))[..., None] * np.array([1.0, 0.45, 0.16]) * 1.1
    col = col + glow * alpha[..., None]
    # wisps (cirrus) above, thin
    wuv = p * np.array([0.10, 0.34]) + wind * 2.0
    wi = tex(wuv, 2) * tex(p * 0.07 + 0.3, 3)
    wal = smoothstep(0.50, 0.95, wi) * 0.35 * (1 - nightW) * (1 - dark) * smoothstep(0.25, 0.7, up)
    # horizon fades into haze so the dome never ends in a hard line
    hazeK = (1.0 - smoothstep(0.0, 0.32, up)) * 0.60 * (1 - duskW) * (1 - nightW)
    col = lerp(col, np.array(P['haze'])[None, None, :] * 0.85 if col.ndim == 3 else np.array(P['haze']) * 0.85, hazeK[..., None])
    fade = smoothstep(0.015, 0.16, up)
    alpha = alpha * fade * (1 - 0.45 * nightW)
    out = base_sky * (1 - alpha[..., None]) + col * alpha[..., None]
    out = out * (1 - wal[..., None]) + np.array(P['lit'])[None, None, :] * 0.9 * wal[..., None]
    return out, alpha

def sky(d, sun_ang, P, t=0.0, sun=None, exposure=1.0):
    up = np.maximum(d[..., 1], 0.002); dd = d.copy(); dd[..., 1] = up
    dd = dd / np.linalg.norm(dd, axis=-1, keepdims=True)
    day = np.minimum(pano('Day', dd, OFFS[0], sun_ang) * SCALES[0], 12)
    dusk = np.minimum(pano('Dusk', dd, OFFS[1], sun_ang) * SCALES[1], 12)
    night = pano('Night', dd, OFFS[2], sun_ang) * SCALES[2]
    over = pano('Overcast', dd, OFFS[3], sun_ang) * SCALES[3]
    c = lerp(day, dusk, P['duskW']); c = lerp(c, over * lerp(1.0, 0.35, P['duskW']), P['_Cloud'])
    c = lerp(c, night * lerp(1.0, 0.6, P['_Cloud']), P['nightW'])
    # dusk: the clear sky away from the sun goes teal-dark, not peach
    az = (dd[..., 0] * sun[0] + dd[..., 2] * sun[2]) / max(np.hypot(sun[0], sun[2]), 1e-4)
    far = 1 - np.clip(az * 0.5 + 0.5, 0, 1)
    c = c * (1 - P['duskW'] * P['dusk_dark'] * (far * (0.55 + 0.45 * dd[..., 1]))[..., None]) * (1 - 0.30 * P['duskW'] * dd[..., 1])[..., None]
    c = c * lerp(np.ones(3), np.array([0.50, 0.70, 0.95]), (P['duskW'] * far)[..., None])   # away from the sun the clear gaps go teal, not peach
    h = np.clip(1 - dd[..., 1] * 3, 0, 1)
    c = lerp(c, np.array(P['haze']), (h * h * P['hazeAmt'])[..., None])
    c, a = clouds(dd, P, t, sun, c)
    return c * P.get('exposure', 1.0), a

def camera_dirs(W, H, pitch_deg, yaw_deg, vfov=60.0):
    f = 1.0 / np.tan(np.radians(vfov) / 2); asp = W / H
    xs = (np.arange(W) + 0.5) / W * 2 - 1; ys = 1 - (np.arange(H) + 0.5) / H * 2
    X, Y = np.meshgrid(xs * asp, ys)
    v = np.stack([X, Y, np.full_like(X, f)], -1)
    pt = np.radians(pitch_deg); yw = np.radians(yaw_deg)
    # pitch up about X, then yaw about Y (Unity LH: +z forward, +x right, +y up)
    v = np.stack([v[..., 0], v[..., 1] * np.cos(pt) + v[..., 2] * np.sin(pt), -v[..., 1] * np.sin(pt) + v[..., 2] * np.cos(pt)], -1)
    v = np.stack([v[..., 0] * np.cos(yw) + v[..., 2] * np.sin(yw), v[..., 1], -v[..., 0] * np.sin(yw) + v[..., 2] * np.cos(yw)], -1)
    return v / np.linalg.norm(v, axis=-1, keepdims=True)

def tonemap(rgb):
    x = np.clip(rgb, 0, None) * 0.85
    y = (x * (2.51 * x + 0.03)) / (x * (2.43 * x + 0.59) + 0.14)   # ACES-ish
    return (np.clip(y, 0, 1) ** (1 / 2.2) * 255).astype(np.uint8)

def sun_vec(hour):
    fr = (hour - 6) / 14.0
    raw = np.sin(np.pi * fr) * 68 if 0 < fr < 1 else -20
    el = 28 + (raw - 28) * 0.45 if raw > 28 else raw
    az = lerp(-110, 110, fr) if 0 < fr < 1 else 35
    e = np.radians(max(el, 1.5)); a = np.radians(az)
    fwd = np.array([np.sin(a) * np.cos(e), -np.sin(e), np.cos(a) * np.cos(e)])
    return -fwd, el

SCEN = {}
def scenario(name, hour, cover, dark=0.0, over=0.0):
    sun, el = sun_vec(hour)
    night = 1 - smoothstep(0, 1, np.clip((el + 5) / 13.0, 0, 1))
    dusk = (1 - np.clip(el / 28.0, 0, 1)) if 0 < (hour - 6) / 14 < 1 else 0
    duskW = np.clip(dusk * 1.3, 0, 1) * (1 - night)
    day = 1 - night
    P = dict(uv0=(0.82, 0.45), cover=cover, dark=dark, duskW=duskW, nightW=night, _Cloud=max(over, duskW * 0.0), dusk_dark=0.9,
             haze=tuple(lerp(np.array([0.78, 0.75, 0.66]), np.array([0.95, 0.55, 0.28]) * 0.8, duskW * 0.8)), hazeAmt=0.35, exposure=lerp(1.25, 1.05, duskW) * (1 - 0.45 * dark) * lerp(1, 0.08 / 1.25, night),
             lit=tuple(lerp(np.array([0.90, 0.90, 0.88]), np.array([0.50, 0.24, 0.14]), duskW) * (1 - dark * 0.25) * day + np.array([0.05, 0.06, 0.10]) * night),
             shade=tuple(lerp(lerp(np.array([0.30, 0.33, 0.40]), np.array([0.46, 0.48, 0.52]), dark), np.array([0.045, 0.040, 0.075]), duskW) * (1 - dark * 0.25) * day + np.array([0.03, 0.035, 0.06]) * night),
             rim=tuple(lerp(np.array([0.55, 0.52, 0.45]), np.array([0.85, 0.42, 0.16]), duskW) * day))
    return sun, P
