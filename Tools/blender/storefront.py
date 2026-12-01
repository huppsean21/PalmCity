# Headless Blender: build a parametric SA-style storefront module from CC0 textures (Poly Haven), render four
# preview angles for grading, and export an FBX for Unity.  Usage:
#   blender -b -P storefront.py -- --name gator_bites --sign "GATOR BITES" --out out/
import bpy, sys, math, os, random, argparse
from mathutils import Vector

argv = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
ap = argparse.ArgumentParser()
ap.add_argument("--name", default="storefront"); ap.add_argument("--sign", default="GATOR BITES")
ap.add_argument("--out", default="out"); ap.add_argument("--wall", default="painted_plaster_wall")
ap.add_argument("--tint", default="0.70,0.58,0.42"); ap.add_argument("--awning", default="0.62,0.12,0.10")
ap.add_argument("--samples", type=int, default=24); ap.add_argument("--seed", type=int, default=7)
ap.add_argument("--render", type=int, default=1); ap.add_argument("--hood", type=int, default=0)
ap.add_argument("--signimg", default="")
a = ap.parse_args(argv)
HERE = os.path.dirname(os.path.abspath(__file__)); TEX = os.path.join(HERE, "tex")
OUT = os.path.join(HERE, a.out); os.makedirs(OUT, exist_ok=True)
rng = random.Random(a.seed)
tint = tuple(float(x) for x in a.tint.split(",")); awn = tuple(float(x) for x in a.awning.split(","))

bpy.ops.wm.read_factory_settings(use_empty=True)
scn = bpy.context.scene

def mat(name, color=(0.8, 0.8, 0.8), tex=None, scale=1.0, rough=0.8, metal=0.0, emit=0.0, alpha=1.0, trans=0.0, grime=0.0):
    m = bpy.data.materials.new(name); m.use_nodes = True
    nt = m.node_tree; b = nt.nodes["Principled BSDF"]
    b.inputs["Base Color"].default_value = (*color, 1); b.inputs["Roughness"].default_value = rough
    b.inputs["Metallic"].default_value = metal
    if trans > 0: b.inputs["Transmission Weight"].default_value = trans
    if emit > 0:
        b.inputs["Emission Color"].default_value = (*color, 1); b.inputs["Emission Strength"].default_value = emit
    if tex:
        t = nt.nodes.new("ShaderNodeTexImage"); t.image = bpy.data.images.load(os.path.join(TEX, tex + ".jpg"), check_existing=True)
        t.projection = "BOX"; t.projection_blend = 0.15
        tc = nt.nodes.new("ShaderNodeTexCoord"); mp = nt.nodes.new("ShaderNodeMapping")
        mp.inputs["Scale"].default_value = (scale, scale, scale)
        nt.links.new(tc.outputs["Object"], mp.inputs["Vector"]); nt.links.new(mp.outputs["Vector"], t.inputs["Vector"])
        mix = nt.nodes.new("ShaderNodeMixRGB"); mix.blend_type = "MULTIPLY"; mix.inputs["Fac"].default_value = 1.0
        mix.inputs["Color2"].default_value = (*color, 1)
        nt.links.new(t.outputs["Color"], mix.inputs["Color1"]); nt.links.new(mix.outputs["Color"], b.inputs["Base Color"])
        if grime > 0:
            # SA-style wear: darker in corners (AO) and a dirty band rising from the pavement, broken up by noise
            ao = nt.nodes.new("ShaderNodeAmbientOcclusion"); ao.inputs["Distance"].default_value = 0.4
            geo = nt.nodes.new("ShaderNodeNewGeometry"); sep = nt.nodes.new("ShaderNodeSeparateXYZ")
            nt.links.new(geo.outputs["Position"], sep.inputs["Vector"])
            ramp = nt.nodes.new("ShaderNodeMapRange"); ramp.inputs["From Min"].default_value = 0.0; ramp.inputs["From Max"].default_value = 1.6
            ramp.inputs["To Min"].default_value = 1.0 - 0.45 * grime; ramp.inputs["To Max"].default_value = 1.0
            nt.links.new(sep.outputs["Z"], ramp.inputs["Value"])
            nz = nt.nodes.new("ShaderNodeTexNoise"); nz.inputs["Scale"].default_value = 3.0; nz.inputs["Detail"].default_value = 8
            nm = nt.nodes.new("ShaderNodeMapRange"); nm.inputs["To Min"].default_value = 1.0 - 0.3 * grime; nm.inputs["To Max"].default_value = 1.0
            nt.links.new(nz.outputs["Fac"], nm.inputs["Value"])
            m1 = nt.nodes.new("ShaderNodeMath"); m1.operation = "MULTIPLY"; nt.links.new(ramp.outputs["Result"], m1.inputs[0]); nt.links.new(nm.outputs["Result"], m1.inputs[1])
            aom = nt.nodes.new("ShaderNodeMapRange"); aom.inputs["To Min"].default_value = 1.0 - 0.6 * grime; nt.links.new(ao.outputs["AO"], aom.inputs["Value"])
            m2 = nt.nodes.new("ShaderNodeMath"); m2.operation = "MULTIPLY"; nt.links.new(m1.outputs[0], m2.inputs[0]); nt.links.new(aom.outputs["Result"], m2.inputs[1])
            dirt = nt.nodes.new("ShaderNodeMixRGB"); dirt.blend_type = "MULTIPLY"; dirt.inputs["Fac"].default_value = 1.0
            nt.links.new(mix.outputs["Color"], dirt.inputs["Color1"]); nt.links.new(m2.outputs[0], dirt.inputs["Color2"])
            out = dirt.outputs["Color"]
            if os.path.exists(os.path.join(TEX, "Streaks.png")):
                # rain streaks running down from ledges and the roofline (our own CC0 streak texture, 4 m repeat)
                st = nt.nodes.new("ShaderNodeTexImage"); st.image = bpy.data.images.load(os.path.join(TEX, "Streaks.png"), check_existing=True)
                st.projection = "BOX"; st.projection_blend = 0.2
                sm = nt.nodes.new("ShaderNodeMapping"); sm.inputs["Scale"].default_value = (0.25, 0.25, 0.25)
                nt.links.new(geo.outputs["Position"], sm.inputs["Vector"]); nt.links.new(sm.outputs["Vector"], st.inputs["Vector"])
                sk = nt.nodes.new("ShaderNodeMixRGB"); sk.blend_type = "MULTIPLY"; sk.inputs["Fac"].default_value = min(1.0, 0.7 * grime)
                nt.links.new(out, sk.inputs["Color1"]); nt.links.new(st.outputs["Color"], sk.inputs["Color2"]); out = sk.outputs["Color"]
            nt.links.new(out, b.inputs["Base Color"])
    return m

def box(name, loc, size, m, parent=None):
    bpy.ops.mesh.primitive_cube_add(size=1, location=loc)
    o = bpy.context.object; o.name = name; o.scale = size
    bpy.ops.object.transform_apply(scale=True)
    o.data.materials.append(m)
    return o

def imgmat(name, png, rough=0.6, emit=0.0):
    m = bpy.data.materials.new(name); m.use_nodes = True; nt = m.node_tree; b = nt.nodes["Principled BSDF"]
    t = nt.nodes.new("ShaderNodeTexImage"); t.image = bpy.data.images.load(os.path.join(TEX, png), check_existing=True)
    nt.links.new(t.outputs["Color"], b.inputs["Base Color"]); b.inputs["Roughness"].default_value = rough
    if emit > 0: nt.links.new(t.outputs["Color"], b.inputs["Emission Color"]); b.inputs["Emission Strength"].default_value = emit
    return m

def face(name, loc, w, h, m):
    # a plane standing upright facing the street (-y), UVs 0-1 across it
    bpy.ops.mesh.primitive_plane_add(size=1, location=loc); o = bpy.context.object; o.name = name
    o.scale = (w, h, 1); o.rotation_euler = (math.radians(90), 0, 0); bpy.ops.object.transform_apply(scale=True, rotation=True)
    o.data.materials.append(m); o["keep_uv"] = 1
    return o

W, H, D = 10.0, 4.6, 0.5     # module width, storey height, wall depth; shop interior 6 m deep behind
wall = mat("Wall_" + a.wall, tint, a.wall, 0.35, grime=(1.6 if a.hood else 1.0))
trim = mat("Trim", tuple(c * 0.7 for c in tint), "concrete_floor_worn_001", 0.5, grime=(1.6 if a.hood else 1.0))
alu = mat("Aluminium", (0.55, 0.57, 0.6), None, rough=0.35, metal=0.9)
glass = mat("Glass", (0.96, 0.98, 0.98), None, rough=0.0, trans=1.0)
floor = mat("ShopFloor", (0.9, 0.88, 0.84), "laminate_floor_02", 0.4)
back = mat("ShopWall", (0.92, 0.90, 0.86), "painted_plaster_wall", 0.5)
kick = mat("Kickplate", (0.22, 0.22, 0.24), None, rough=0.45, metal=0.7)
awnm = mat("Awning", awn, None, rough=0.9)
signm = mat("SignBand", (0.12, 0.13, 0.16), None, rough=0.5)
letters = mat("Letters", (1.0, 0.85, 0.35), None, emit=2.5)
light = mat("Light", (1.0, 0.96, 0.88), None, emit=12.0)
pave = mat("Pavement", (0.78, 0.76, 0.72), "concrete_floor_worn_001", 0.25, grime=0.5)

# facade frame: pilasters, sign band, upper wall; the shopfront sits 0.35 m back in the opening
box("Pilaster L", (-W / 2 + 0.4, 0, H / 2), (0.8, D, H), wall); box("Pilaster R", (W / 2 - 0.4, 0, H / 2), (0.8, D, H), wall)
box("Sign Band", (0, -0.02, H - 0.55), (W - 1.6, D + 0.04, 1.1), signm)
box("Cornice", (0, -0.12, H + 0.1), (W + 0.3, D + 0.24, 0.2), trim)
box("Upper Wall", (0, 0, H + 1.6), (W, D, 3.0), wall)
box("Base Plinth L", (-W / 2 + 0.4, -0.03, 0.2), (0.86, D + 0.06, 0.4), trim); box("Base Plinth R", (W / 2 - 0.4, -0.03, 0.2), (0.86, D + 0.06, 0.4), trim)
# parody name: a painted sign panel on the band, or extruded letters fixed flat on it (never floating)
if a.signimg:
    face("Sign Panel", (0, -D / 2 - 0.045, H - 0.55), W - 1.8, (W - 1.8) / 8.0 if (W - 1.8) / 8.0 < 1.0 else 1.0, imgmat("SignArt", a.signimg, 0.5, 0.15))
if not a.signimg:
  bpy.ops.object.text_add(location=(0, -D / 2 - 0.06, H - 0.55));   t = bpy.context.object
  t.data.body = a.sign; t.data.align_x = "CENTER"; t.data.align_y = "CENTER"; t.data.extrude = 0.03; t.data.size = 0.7
  t.rotation_euler = (math.radians(90), 0, 0); t.data.materials.append(letters)
  bpy.ops.object.convert(target="MESH")
  if t.dimensions.x > W - 2.2: s = (W - 2.2) / t.dimensions.x; t.scale = (s, s, s)
# shopfront: kick plate, mullions, transom, glass, door
y0 = 0.1; sw = W - 1.6
box("Kickplate", (0, y0, 0.3), (sw, 0.08, 0.6), kick)
box("Transom", (0, y0, H - 1.15), (sw, 0.1, 0.1), alu)
box("Sill", (0, y0, 0.62), (sw, 0.12, 0.06), alu)
n = 4
for i in range(n + 1):
    x = -sw / 2 + i * sw / n
    box(f"Mullion {i}", (x, y0, (H - 1.1) / 2), (0.09, 0.12, H - 1.1), alu)
box("Glass", (0, y0, (H - 1.1 + 0.62) / 2), (sw, 0.02, H - 1.1 - 0.62), glass)
dx = sw / n * 0.5 - sw / 2 + sw / n   # door in the second bay
for fx in (-0.55, 0.55): box("Door Stile", (dx + fx, y0 - 0.03, 1.15), (0.07, 0.1, 2.3), alu)
box("Door Head", (dx, y0 - 0.03, 2.3), (1.17, 0.1, 0.07), alu); box("Door Rail", (dx, y0 - 0.03, 0.1), (1.17, 0.1, 0.2), alu)
box("Door Glass", (dx, y0 - 0.04, 1.2), (0.95, 0.02, 2.0), glass)
box("Door Bar", (dx + 0.3, y0 - 0.1, 1.05), (0.04, 0.06, 0.5), alu)
# awning: sloped fabric with a valance, on brackets into the wall
bpy.ops.mesh.primitive_plane_add(size=1, location=(0, -0.8, H - 1.62)); aw = bpy.context.object
aw.scale = (sw + 0.2, 1.7, 1); aw.rotation_euler = (math.radians(-22), 0, 0); bpy.ops.object.transform_apply(scale=True)
aw.data.materials.append(awnm); aw.modifiers.new("t", "SOLIDIFY").thickness = 0.03
box("Valance", (0, -1.6, H - 2.08), (sw + 0.2, 0.03, 0.28), awnm)
for x in (-sw / 2 + 0.2, sw / 2 - 0.2):
    box("Awning Arm", (x, -0.8, H - 1.95), (0.04, 1.6, 0.04), alu)
# interior that reads through the glass: floor, walls, ceiling lights, shelving with stock, a counter
box("Shop Floor", (0, 3.2, 0.01), (W - 0.2, 6.4, 0.02), floor)
box("Shop Back", (0, 6.4, H / 2), (W - 0.2, 0.1, H), back)
box("Shop Ceiling", (0, 3.2, H - 1.15), (W - 0.2, 6.4, 0.05), back)
for side in (-1, 1): box("Shop Side", (side * (W / 2 - 0.15), 3.2, H / 2), (0.1, 6.4, H), back)
for i in range(3):
    box(f"Ceiling Light {i}", (0, 1.5 + i * 1.8, H - 1.2), (W * 0.6, 0.25, 0.04), light)
bpy.ops.object.light_add(type="AREA", location=(0, 3.0, H - 1.3)); il = bpy.context.object; il.data.energy = 900; il.data.size = 6; il.data.color = (1.0, 0.95, 0.85)
stock = [(0.8, 0.2, 0.15), (0.15, 0.4, 0.75), (0.95, 0.75, 0.2), (0.2, 0.6, 0.3), (0.9, 0.9, 0.85), (0.5, 0.25, 0.6)]
smats = [mat(f"Stock{k}", c, None, rough=0.6) for k, c in enumerate(stock)]
packs = [imgmat(f"Pack{k}", f"pack_{k}.png", 0.5) for k in range(8) if os.path.exists(os.path.join(TEX, f"pack_{k}.png"))]
for row in range(2):
    sx = -2.2 + row * 4.4
    for lvl in range(4):
        z = 0.25 + lvl * 0.5
        box("Shelf", (sx, 4.2, z), (2.6, 0.5, 0.04), alu)
        x = sx - 1.2
        while x < sx + 1.2:
            wdt = rng.uniform(0.12, 0.3); hgt = rng.uniform(0.2, 0.42)
            k = rng.randrange(8); sy = 4.2 + rng.uniform(-0.1, 0.05)
            box("Stock", (x + wdt / 2, sy, z + 0.02 + hgt / 2), (wdt, 0.25, hgt), smats[k % len(smats)])
            if packs: face("Pack Front", (x + wdt / 2, sy - 0.126, z + 0.02 + hgt / 2), wdt, hgt, packs[k % len(packs)])
            x += wdt + 0.02
    box("Shelf Back", (sx, 4.45, 1.0), (2.6, 0.04, 2.0), alu)
box("Counter", (2.6, 1.9, 0.5), (2.4, 0.7, 1.0), trim); box("Counter Top", (2.6, 1.9, 1.02), (2.5, 0.8, 0.04), alu)
box("Till", (2.2, 1.9, 1.15), (0.4, 0.3, 0.22), signm)
# street detail SA shopfronts have: a roller-shutter box over the glass, posters stuck inside the windows, a tiled
# base, a step at the door, a wall lamp and an A/C unit; the hood variant gets security bars and a half-down shutter
box("Shutter Box", (0, y0 - 0.12, H - 1.32), (sw, 0.24, 0.26), kick)
tile = mat("BaseTile", (0.55, 0.32, 0.26), "red_brick_03", 1.2, grime=(1.6 if a.hood else 1.0))
box("Tile Base", (0, y0 - 0.05, 0.3), (sw, 0.04, 0.6), tile)
box("Step", (dx, -0.35, 0.06), (1.6, 0.6, 0.12), trim)
for k, (px, txt, col) in enumerate([(-sw / 2 + sw / n * 2.5, "SALE", (0.95, 0.85, 0.1)), (-sw / 2 + sw / n * 3.5, "2 FOR 1", (0.85, 0.12, 0.1))]):
    pm = mat(f"Poster{k}", col, None, rough=0.7)
    box(f"Poster {k}", (px, y0 + 0.03, 1.5), (1.0, 0.01, 1.3), pm)
    bpy.ops.object.text_add(location=(px, y0 + 0.02, 1.55)); pt = bpy.context.object
    pt.data.body = txt; pt.data.align_x = "CENTER"; pt.data.align_y = "CENTER"; pt.data.size = 0.28; pt.data.extrude = 0.002
    pt.rotation_euler = (math.radians(90), 0, 0); pt.data.materials.append(mat(f"PosterInk{k}", (0.08, 0.08, 0.1), None)); bpy.ops.object.convert(target="MESH")
box("Wall Lamp", (W / 2 - 0.4, -0.4, H - 1.6), (0.3, 0.3, 0.2), kick); box("Wall Lamp Glow", (W / 2 - 0.4, -0.4, H - 1.72), (0.24, 0.24, 0.04), light)
box("AC Unit", (-W / 2 + 1.6, -0.45, H + 1.2), (0.8, 0.5, 0.6), mat("ACMetal", (0.75, 0.75, 0.72), "metal_plate", 0.8, rough=0.6, metal=0.3))
if a.hood:
    bars = mat("Bars", (0.12, 0.12, 0.13), None, rough=0.5, metal=0.8)
    for i in range(n):
        if i == 1: continue
        x0 = -sw / 2 + i * sw / n
        for j in range(1, 9):
            box("Bar", (x0 + j * sw / n / 9, y0 - 0.12, 1.65), (0.03, 0.03, 2.0), bars)
        for zz in (0.75, 1.65, 2.55): box("Bar Rail", (x0 + sw / n / 2, y0 - 0.12, zz), (sw / n, 0.04, 0.04), bars)
    box("Shutter Half", (sw / n * 1.5, y0 - 0.1, H - 1.75), (sw / n * 1.0, 0.04, 0.9), mat("Shutter", (0.5, 0.52, 0.55), "metal_plate", 1.0, rough=0.6, metal=0.5))
# pavement in front for the previews
box("Pavement", (0, -3, -0.05), (W + 6, 6, 0.1), pave)

# world and render setup: a Nishita sky and a low SA-afternoon sun
w = bpy.data.worlds.new("Sky"); scn.world = w; w.use_nodes = True
sky = w.node_tree.nodes.new("ShaderNodeTexSky"); sky.sky_type = "NISHITA"; sky.sun_elevation = math.radians(38); sky.sun_rotation = math.radians(200)
w.node_tree.links.new(sky.outputs["Color"], w.node_tree.nodes["Background"].inputs["Color"])
w.node_tree.nodes["Background"].inputs["Strength"].default_value = 0.35
bpy.ops.object.light_add(type="SUN", rotation=(math.radians(52), 0, math.radians(200))); bpy.context.object.data.energy = 4.0
scn.render.engine = "CYCLES"; scn.cycles.device = "CPU"; scn.cycles.samples = a.samples; scn.cycles.use_denoising = True
scn.render.resolution_x, scn.render.resolution_y = 800, 500
scn.view_settings.view_transform = "Standard"; scn.view_settings.exposure = -1.3   # closest to Unity's colour

views = {"front": (0, -13, 1.7), "left45": (-9, -9.5, 1.7), "right45": (9, -9.5, 1.7), "close": (-1.5, -4.2, 1.65)}
bpy.ops.object.camera_add(); cam = bpy.context.object; scn.camera = cam; cam.data.lens = 28
if a.render:
    for k, p in views.items():
        cam.location = p
        tgt = Vector((0, 0.5, 2.0)) if k != "close" else Vector((0.5, 2.5, 1.5))
        cam.rotation_euler = (tgt - cam.location).to_track_quat("-Z", "Y").to_euler()
        scn.render.filepath = os.path.join(OUT, f"{a.name}_{k}.png")
        bpy.ops.render.render(write_still=True)
# metre-scale cube UVs on every mesh so the Unity materials tile the same as the previews
for o in bpy.data.objects:
    if o.type != "MESH" or o.get("keep_uv"): continue
    bpy.context.view_layer.objects.active = o; o.select_set(True)
    bpy.ops.object.mode_set(mode="EDIT"); bpy.ops.mesh.select_all(action="SELECT")
    bpy.ops.uv.cube_project(cube_size=1.0, scale_to_bounds=False); bpy.ops.object.mode_set(mode="OBJECT"); o.select_set(False)
# FBX for Unity: drop the preview-only pieces (pavement, the wall above the shop, the A/C up there), then join everything
# into one mesh with one submesh per material, so a shopfront costs a handful of draw calls
for nm in ("Pavement", "Upper Wall", "AC Unit", "Cornice"):
    if nm in bpy.data.objects: bpy.data.objects.remove(bpy.data.objects[nm], do_unlink=True)
bpy.ops.object.select_all(action="DESELECT")
meshes = [o for o in bpy.data.objects if o.type == "MESH"]
for o in meshes: o.select_set(True)
bpy.context.view_layer.objects.active = meshes[0]
bpy.ops.object.convert(target="MESH")   # applies the awning solidify
bpy.ops.object.join(); bpy.context.object.name = "Shopfront " + a.name
bpy.ops.object.select_all(action="DESELECT"); bpy.context.object.select_set(True)
bpy.ops.export_scene.fbx(filepath=os.path.join(OUT, f"{a.name}.fbx"), use_selection=True, apply_scale_options="FBX_SCALE_UNITS",
                         axis_forward="-Z", axis_up="Y", path_mode="COPY", embed_textures=True)
print("STOREFRONT DONE", a.name)
