# Vehicle models

All vehicles come from tevy.dev (CC0 1.0). To rebuild them:

1. Download `https://tevy.dev/models/<slug>/v<version>/lod1.glb` for each slug in `tevy_vehicles.json`, saved as `<work>/raw/<slug>.lod1.glb`.
2. Unpack each one (meshopt geometry and KTX2 textures) with Node, `@gltf-transform/core`, `@gltf-transform/extensions`, `@gltf-transform/functions`, `meshoptimizer` and the `ktx` tool from KTX-Software:
   `KTX=/path/to/ktx node decode.mjs <work>/raw/<slug>.lod1.glb <work>/plain/<slug>.glb`
3. Convert: `VEH_WORK=<work> blender -b -P tevy_convert.py`
4. Copy `<work>/out/*.fbx` to `Assets/Resources/Vehicles/`.

The converter puts the front at -Y and the left at +X, splits out the wheels with their pivots at the hubs, names the paint `body paint ...`, and exports at 1/0.87 scale (the game scales models by 0.87, so they arrive at true size).
