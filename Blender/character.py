# Builds the player's body parts as smooth, organic shapes and exports them for Unity.
# Each part is made by merging overlapping rounded blobs (like clay), then smoothing.
# Blender space: Z up, the character faces -Y. Each part's origin is at its joint.
import bpy, bmesh, math, os
try:
    OUT
except NameError:
    OUT = os.environ.get("PC_OUT", os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "Assets", "Resources", "Models"))
from mathutils import Matrix, Vector

def clear_scene():
    for o in list(bpy.data.objects):
        bpy.data.objects.remove(o, do_unlink=True)
    for m in list(bpy.data.meshes):
        if m.users == 0:
            bpy.data.meshes.remove(m)

def material(name, rgb):
    m = bpy.data.materials.get(name) or bpy.data.materials.new(name)
    m.diffuse_color = (rgb[0], rgb[1], rgb[2], 1.0)
    return m

def blob_mesh(name, blobs, segments=24):
    bm = bmesh.new()
    for (cx, cy, cz, rx, ry, rz) in blobs:
        mat = Matrix.Translation(Vector((cx, cy, cz))) @ Matrix.Diagonal(Vector((rx, ry, rz, 1.0)))
        bmesh.ops.create_uvsphere(bm, u_segments=segments, v_segments=segments // 2, radius=1.0, matrix=mat)
    me = bpy.data.meshes.new(name + "_raw")
    bm.to_mesh(me)
    bm.free()
    return me

def organic(name, blobs, voxel=0.011, smooth=8, ratio=0.2):
    """Merge blobs into one skin, smooth it, and thin out the triangles."""
    raw = bpy.data.objects.new(name + "_raw", blob_mesh(name, blobs))
    bpy.context.scene.collection.objects.link(raw)
    r = raw.modifiers.new("remesh", 'REMESH'); r.mode = 'VOXEL'; r.voxel_size = voxel
    s = raw.modifiers.new("smooth", 'SMOOTH'); s.factor = 0.7; s.iterations = smooth
    d = raw.modifiers.new("decimate", 'DECIMATE'); d.ratio = ratio
    dg = bpy.context.evaluated_depsgraph_get(); dg.update()
    me = bpy.data.meshes.new_from_object(raw.evaluated_get(dg))
    me.name = name
    bpy.data.objects.remove(raw, do_unlink=True)
    for p in me.polygons:
        p.use_smooth = True
    obj = bpy.data.objects.new(name, me)
    bpy.context.scene.collection.objects.link(obj)
    return obj

def mirror(blobs):
    out = []
    for b in blobs:
        out.append(b)
        if abs(b[0]) > 1e-6:
            out.append((-b[0],) + b[1:])
    return out


def chain(knots, ox=0.0, spacing=0.014, rz=0.034):
    """A smooth tapered tube: knots are (z, radius_x, radius_y[, offset_y])."""
    out = []
    for a, b in zip(knots, knots[1:]):
        n = max(1, int(abs(b[0] - a[0]) / spacing))
        for i in range(n + 1):
            t = i / n
            f = lambda k: a[k] + (b[k] - a[k]) * t
            oy = (a[3] if len(a) > 3 else 0.0) + ((b[3] if len(b) > 3 else 0.0) - (a[3] if len(a) > 3 else 0.0)) * t
            out.append((ox, oy, f(0), f(1), f(2), rz))
    return out

def split_materials(obj, planes, pick):
    """Cut clean edges along planes, then choose a material slot per face."""
    bm = bmesh.new(); bm.from_mesh(obj.data)
    for co, no in planes:
        bmesh.ops.bisect_plane(bm, geom=bm.verts[:] + bm.edges[:] + bm.faces[:], plane_co=co, plane_no=no, dist=0.0001)
    for f in bm.faces:
        f.material_index = pick(f.calc_center_median())
    bm.to_mesh(obj.data); bm.free()

clear_scene()
skin = material("skin", (0.50, 0.36, 0.27)); shirt = material("shirt", (0.93, 0.93, 0.91))
jeans = material("jeans", (0.19, 0.27, 0.45)); shoe = material("shoe", (0.92, 0.92, 0.90))
dark = material("dark", (0.07, 0.06, 0.05)); white = material("eyewhite", (0.95, 0.95, 0.93))
lip = material("lips", (0.42, 0.25, 0.21)); belt = material("belt", (0.10, 0.08, 0.06))
parts = {}

pelvis = organic("Pelvis", chain([(-0.10, 0.10, 0.085), (-0.04, 0.158, 0.112), (0.05, 0.164, 0.114), (0.15, 0.152, 0.106)])
    + mirror([(0.075, 0.050, -0.03, 0.090, 0.085, 0.09)]))
pelvis.data.materials.append(jeans); pelvis.data.materials.append(belt)
split_materials(pelvis, [((0, 0, 0.085), (0, 0, 1)), ((0, 0, 0.125), (0, 0, 1))], lambda c: 1 if 0.085 < c.z < 0.125 else 0)
parts["Pelvis"] = pelvis

torso = organic("Torso", chain([(0.10, 0.150, 0.104), (0.20, 0.145, 0.100), (0.30, 0.154, 0.106), (0.42, 0.174, 0.116, 0.004),
        (0.50, 0.178, 0.110, 0.008), (0.56, 0.150, 0.086, 0.016), (0.60, 0.078, 0.062, 0.014), (0.72, 0.050, 0.052, 0.012)])
    + mirror([(0.078, -0.066, 0.455, 0.086, 0.050, 0.068), (0.186, 0.004, 0.535, 0.070, 0.066, 0.062),
              (0.085, 0.078, 0.43, 0.085, 0.050, 0.13), (0.11, 0.012, 0.585, 0.075, 0.050, 0.030)]), voxel=0.010)
torso.data.materials.append(shirt); torso.data.materials.append(skin)
split_materials(torso, [((0, 0, 0.585), (0, 0, 1)), ((0, 0, 0.47), (0, 0, 1)), ((0.132, 0, 0), (1, 0, 0)), ((-0.132, 0, 0), (1, 0, 0))],
    lambda c: 1 if (c.z > 0.585 or (abs(c.x) > 0.132 and c.z > 0.47)) else 0)
parts["Torso"] = torso

belly = organic("Belly", [(0, -0.060, 0.27, 0.135, 0.105, 0.13), (0, -0.03, 0.18, 0.13, 0.09, 0.07)])
belly.data.materials.append(shirt); parts["Belly"] = belly

head = organic("Head", chain([(-0.07, 0.050, 0.052, 0.012), (0.03, 0.048, 0.052, 0.012)]) + mirror([
    (0, 0.010, 0.150, 0.086, 0.102, 0.100), (0, -0.022, 0.085, 0.066, 0.078, 0.075), (0, -0.058, 0.038, 0.038, 0.036, 0.030),
    (0.034, -0.030, 0.052, 0.030, 0.046, 0.034), (0.046, -0.062, 0.104, 0.025, 0.022, 0.022),
    (0, -0.098, 0.118, 0.012, 0.018, 0.030), (0, -0.117, 0.096, 0.017, 0.017, 0.014), (0.012, -0.107, 0.090, 0.011, 0.011, 0.009),
    (0, -0.088, 0.147, 0.064, 0.018, 0.012), (0.089, 0.008, 0.116, 0.011, 0.022, 0.032), (0, -0.090, 0.066, 0.030, 0.016, 0.016)]),
    voxel=0.0055, smooth=6, ratio=0.22)
head.data.materials.append(skin); parts["Head"] = head

hair = organic("Hair", mirror([(0, 0.022, 0.172, 0.094, 0.106, 0.088), (0, 0.075, 0.12, 0.08, 0.05, 0.07), (0.07, 0.03, 0.15, 0.03, 0.07, 0.05)]),
    voxel=0.008, smooth=4, ratio=0.3)
hairmat = material("hair", (0.07, 0.06, 0.05))
hair.data.materials.append(hairmat); parts["Hair"] = hair
short = mirror([(0, 0.022, 0.172, 0.094, 0.106, 0.088), (0, 0.075, 0.12, 0.08, 0.05, 0.07), (0.07, 0.03, 0.15, 0.03, 0.07, 0.05)])
styles = {
    "HairAfro": mirror([(0, 0.035, 0.205, 0.122, 0.122, 0.108), (0, 0.085, 0.13, 0.095, 0.06, 0.08), (0.085, 0.04, 0.17, 0.04, 0.085, 0.07)]),
    "HairMohawk": [(0, y, z, 0.017, 0.034, 0.038) for (y, z) in ((-0.062, 0.238), (-0.035, 0.258), (-0.005, 0.268), (0.03, 0.268), (0.06, 0.256), (0.088, 0.232), (0.108, 0.198), (0.118, 0.158), (0.116, 0.118))],
    "HairFlat": short + mirror([(0, 0.02, 0.262, 0.086, 0.092, 0.03), (0.05, 0.02, 0.25, 0.045, 0.085, 0.035), (0, -0.045, 0.252, 0.075, 0.035, 0.034), (0, 0.08, 0.25, 0.075, 0.035, 0.034)]),
    "HairLong": short + mirror([(0, 0.07, 0.07, 0.085, 0.055, 0.10), (0.075, 0.045, 0.09, 0.032, 0.06, 0.10), (0, 0.075, -0.02, 0.07, 0.04, 0.07)]),
}
for sname, blobs in styles.items():
    h = organic(sname, blobs, voxel=0.008, smooth=4, ratio=0.3)
    h.data.materials.append(hairmat); parts[sname] = h
beard = organic("Beard", mirror([(0, -0.062, 0.036, 0.042, 0.038, 0.034), (0.04, -0.035, 0.05, 0.03, 0.045, 0.034), (0, -0.092, 0.05, 0.03, 0.014, 0.012)]), voxel=0.005, smooth=3, ratio=0.3)
beard.data.materials.append(hairmat); parts["Beard"] = beard
eyes = organic("EyeWhite", mirror([(0.031, -0.086, 0.124, 0.0125, 0.008, 0.0070)]), voxel=0.003, smooth=2, ratio=0.5)
eyes.data.materials.append(white); parts["EyeWhite"] = eyes
iris = organic("EyeDark", mirror([(0.031, -0.0925, 0.124, 0.0055, 0.003, 0.0055), (0.031, -0.090, 0.1395, 0.017, 0.005, 0.0032)]), voxel=0.002, smooth=1, ratio=0.5)
iris.data.materials.append(dark); parts["EyeDark"] = iris
lips = organic("Lips", [(0, -0.101, 0.0635, 0.024, 0.008, 0.0065)], voxel=0.003, smooth=2, ratio=0.5)
lips.data.materials.append(lip); parts["Lips"] = lips

parts["UpperArm"] = organic("UpperArm", chain([(0.0, 0.056, 0.056), (-0.06, 0.055, 0.058), (-0.15, 0.051, 0.056, -0.004), (-0.26, 0.041, 0.043), (-0.31, 0.039, 0.040)]))
parts["UpperArm"].data.materials.append(skin)
parts["Forearm"] = organic("Forearm", chain([(0.0, 0.039, 0.040), (-0.07, 0.045, 0.043), (-0.18, 0.034, 0.031), (-0.275, 0.027, 0.023)]))
parts["Forearm"].data.materials.append(skin)
parts["Hand"] = organic("Hand", [(0, 0, -0.01, 0.027, 0.021, 0.03), (0, 0, -0.058, 0.019, 0.042, 0.05), (0, 0.004, -0.118, 0.015, 0.036, 0.045),
    (0, -0.040, -0.062, 0.013, 0.016, 0.036)], voxel=0.005, smooth=4, ratio=0.25)
parts["Hand"].data.materials.append(skin)

parts["Thigh"] = organic("Thigh", chain([(0.03, 0.084, 0.090), (-0.08, 0.092, 0.100), (-0.25, 0.078, 0.084, -0.005), (-0.40, 0.061, 0.065), (-0.45, 0.058, 0.061)]))
parts["Thigh"].data.materials.append(jeans)
parts["Shin"] = organic("Shin", chain([(0.0, 0.058, 0.061), (-0.06, 0.055, 0.059, 0.004), (-0.14, 0.056, 0.064, 0.014), (-0.28, 0.047, 0.051, 0.006),
    (-0.37, 0.046, 0.052), (-0.405, 0.050, 0.058)]))
parts["Shin"].data.materials.append(jeans)
parts["Shoe"] = organic("Shoe", [(0, 0.030, -0.052, 0.047, 0.060, 0.040), (0, -0.050, -0.058, 0.050, 0.090, 0.036), (0, -0.130, -0.066, 0.046, 0.052, 0.027),
    (0, 0.01, -0.02, 0.042, 0.05, 0.04)], voxel=0.006, smooth=4, ratio=0.25)
parts["Shoe"].data.materials.append(shoe)
parts["Sole"] = organic("Sole", [(0, -0.045, -0.088, 0.052, 0.138, 0.011)], voxel=0.006, smooth=2, ratio=0.15)
parts["Sole"].data.materials.append(dark)

# ---- smooth muscle: a "Muscle" shape key on the torso and limbs (same mesh, pushed out along the normals) ----
# The bulges fade to nothing at every joint end, so the parts still meet cleanly at any muscle level, like
# San Andreas's built CJ: capped deltoids, peaked biceps, thick triceps, full pecs, wide lats, traps, quads.
def bump(v, centre, half):
    t = abs(v - centre) / half
    return 0.0 if t >= 1.0 else 0.5 + 0.5 * math.cos(math.pi * t)

def muscle_key(obj, push):
    if obj.data.shape_keys is None:
        obj.shape_key_add(name="Basis", from_mix=False)
    key = obj.shape_key_add(name="Muscle", from_mix=False)
    me = obj.data
    for i, v in enumerate(me.vertices):
        d = push(v.co, v.normal)
        if d != 0.0:
            key.data[i].co = v.co + v.normal * d

def upper_arm(co, n):
    front = max(0.0, -n.y); back = max(0.0, n.y)
    return (0.030 * bump(co.z, -0.075, 0.075)                    # deltoid cap all round
            + 0.034 * bump(co.z, -0.165, 0.10) * front           # biceps peak
            + 0.026 * bump(co.z, -0.150, 0.11) * back)           # triceps

def forearm(co, n):
    return 0.020 * bump(co.z, -0.085, 0.085) + 0.008 * bump(co.z, -0.16, 0.08)

def torso(co, n):
    ax = abs(co.x)
    front = max(0.0, -n.y); side = abs(n.x)
    pecs = 0.040 * bump(co.z, 0.445, 0.085) * front * bump(ax, 0.075, 0.095)
    lats = 0.034 * bump(co.z, 0.385, 0.12) * side * (1.0 if ax > 0.10 else 0.0)
    delts = 0.032 * bump(co.z, 0.515, 0.06) * bump(ax, 0.19, 0.06)
    traps = 0.030 * bump(co.z, 0.585, 0.045) * bump(ax, 0.085, 0.06) * max(0.0, n.z * 0.6 + max(0.0, n.y) * 0.8)
    back = 0.020 * bump(co.z, 0.40, 0.12) * max(0.0, n.y)
    return pecs + lats + delts + traps + back

def thigh(co, n):
    return 0.024 * bump(co.z, -0.20, 0.17) * (0.5 + 0.5 * max(0.0, -n.y)) 

def shin(co, n):
    return 0.012 * bump(co.z, -0.12, 0.09) * (0.4 + 0.6 * max(0.0, n.y))

for pname, fn in (("Torso", torso), ("UpperArm", upper_arm), ("Forearm", forearm), ("Thigh", thigh), ("Shin", shin)):
    muscle_key(parts[pname], fn)
    print("muscle key", pname, len(parts[pname].data.vertices))

os.makedirs(OUT, exist_ok=True)
path = os.path.join(OUT, "Character.fbx")
win = bpy.context.window_manager.windows[0]
with bpy.context.temp_override(window=win):
    bpy.ops.export_scene.fbx(filepath=path, use_selection=False, object_types={'MESH'}, axis_forward='-Z', axis_up='Y',
        bake_space_transform=True, apply_scale_options='FBX_SCALE_ALL', mesh_smooth_type='FACE', add_leaf_bones=False)
total = 0
for name, o in parts.items():
    t = sum(len(p.vertices) - 2 for p in o.data.polygons); total += t
    print(name, "tris", t, "size", [round(v, 3) for v in o.dimensions])
print("total tris", total, "exported", os.path.getsize(path))
