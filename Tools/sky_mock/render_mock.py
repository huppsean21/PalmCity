import sys, numpy as np
from PIL import Image
import sky_mock as s
W, H = 960, 540
def shot(name, hour, cover, dark, over, pitch, yaw, t=0.0, size=(W, H)):
    sun, P = s.scenario(name, hour, cover, dark, over)
    sun_ang = np.arctan2(sun[2], sun[0])
    d = s.camera_dirs(size[0], size[1], pitch, yaw)
    rgb, a = s.sky(d, sun_ang, P, t=hour, sun=sun)
    return s.tonemap(rgb), a, sun
out = {}
sunyaw = lambda sun: np.degrees(np.arctan2(sun[0], sun[2]))
for name, hour, cover, dark, over, pitch, yawoff in [
    ('noon', 13, 0.38, 0.0, 0.0, 42, 0),           # the smoke check's view: toward the sun side, pitched 42 up
    ('noon_low', 13, 0.38, 0.0, 0.0, 12, 90),
    ('dusk_sun', 19.5, 0.55, 0.0, 0.0, 10, 0),
    ('dusk_away', 19.5, 0.55, 0.0, 0.0, 14, 120),
    ('storm', 14, 1.0, 0.9, 1.0, 20, 40),
    ('night', 1, 0.4, 0.0, 0.0, 25, 0)]:
    sun, _ = s.scenario(name, hour, cover, dark, over)
    img, a, _ = shot(name, hour, cover, dark, over, pitch, sunyaw(sun) + yawoff)
    Image.fromarray(img).save(f'mock_{name}.png'); out[name] = (img, a)
    print(name, 'cloud alpha mean', round(float(a.mean()), 3), 'sun', np.round(sun, 2))
names = list(out)
sheet = Image.new('RGB', (960 * 2, 540 * 3))
for i, n in enumerate(names):
    sheet.paste(Image.fromarray(out[n][0]), ((i % 2) * 960, (i // 2) * 540))
sheet.resize((1280, 1080)).save('mock_sheet.jpg', quality=90)
