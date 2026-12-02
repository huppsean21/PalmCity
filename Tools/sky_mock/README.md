# Sky dome mock (offline)

`sky_mock.py` is a numpy port of the cloud-dome maths in `Assets/Resources/Shaders/Sky.shader` (same constants), rendered over the same
CC0 panoramas the game uses (`Assets/Resources/Sky/*.hdr`, copy them next to the scripts). `metrics.py` ports `CloudQuality` and
`CloudStepEdge` from `SmokeTest.World.cs` exactly. `run_metrics.py` prints synthetic reference cases (hard silhouette, 1 px antialias, smear)
and the dome at the smoke view; `sweep2.py` sweeps the game hour. The cloud texture is baked by `Tools/bake_cloud_dome.py`
(numpy + Pillow, fixed seed, no photos). Needs numpy, scipy, Pillow.
