import numpy as np, sky_mock as s, metrics as m, sys
d = s.camera_dirs(320, 180, 42, 180, 60)
def run(uv0, hour_list, cover=0.38, verbose=False):
    sun, P = s.scenario('n', 13, cover, 0.0, 0.0); P['uv0'] = uv0; sa = np.arctan2(sun[2], sun[0])
    out = []
    for h in hour_list:
        rgb, a = s.sky(d, sa, P, t=h, sun=sun); px = s.tonemap(rgb).astype(np.float32) / 255
        c, e, sh = m.cloud_quality(px); st = m.step_edge(px); out.append((h, c, e, st, sh))
    return np.array(out)
if __name__ == '__main__':
    hours = np.arange(9, 17.01, 0.25)   # the day hours the sky is judged in
    for uv0 in [(0, 0), (0.13, 0.31), (0.37, 0.12), (0.61, 0.77), (0.82, 0.45), (0.29, 0.93), (0.5, 0.5), (0.91, 0.07)]:
        R = run(uv0, hours); ok = (R[:, 1] >= .08) & (R[:, 1] <= .9)
        good = ok & (R[:, 3] >= .6) & (R[:, 4] >= .12)
        r13 = run(uv0, [13.0])[0]
        print(uv0, 'cover ok %d/%d, step>=.6&shade>=.12 %d/%d, step median %.2f | at 13:00 cover=%.2f edge=%.2f step=%.2f shade=%.2f' % (ok.sum(), len(R), good.sum(), len(R), np.median(R[:, 3]), r13[1], r13[2], r13[3], r13[4]))
