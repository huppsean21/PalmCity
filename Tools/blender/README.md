# Headless Blender storefront kit

Builds SA-style shopfronts from code with CC0 textures only (Poly Haven), renders four preview angles (front, 45 left,
45 right, close at eye height) for grading against San Andreas, and exports an FBX for Unity. Idea from the MIT
gta-scout preview-and-grade loop; no Rockstar or GTA files are used or needed.

    ./fetch_textures.sh && python3 signs.py   # signs and packaging use OFL Google fonts (Anton, Archivo Black, Bebas Neue, Alfa Slab One, Oswald)
    blender -b -P storefront.py -- --name gator_bites --sign "GATOR BITES"
    blender -b -P storefront.py -- --name binko_hood --sign "BINKO CLOTHES" --hood 1 --wall red_brick_03 --awning 0.12,0.3,0.45

Output goes to out/ (previews and FBX; not committed). Signs are parody names, fixed flat on the sign band.
