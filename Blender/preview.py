# Assembles the exported parts into a standing figure and renders front + side pictures.
import bpy, math, os
from mathutils import Vector
sc = bpy.context.scene
for o in list(bpy.data.objects):
    if o.name.startswith("PV_"):
        bpy.data.objects.remove(o, do_unlink=True)
def put(src, pos, flip=False):
    o = bpy.data.objects.new("PV_" + src, bpy.data.objects[src].data)
    o.location = pos
    if flip: o.scale = (-1, 1, 1)
    sc.collection.objects.link(o)
H = 0.95
put("Pelvis", (0, 0, H)); put("Torso", (0, 0, H))
put("Belly", (0, 0, H))
for n in ("Head", "Hair", "EyeWhite", "EyeDark", "Lips"): put(n, (0, -0.01, H + 0.68))
for s in (-1, 1):
    put("UpperArm", (s * 0.225, 0, H + 0.545), s < 0); put("Forearm", (s * 0.225, 0, H + 0.245), s < 0); put("Hand", (s * 0.225, 0, H - 0.025), s < 0)
    put("Thigh", (s * 0.092, 0, H - 0.02), s < 0); put("Shin", (s * 0.092, 0, H - 0.46), s < 0)
    put("Shoe", (s * 0.092, 0, H - 0.86), s < 0); put("Sole", (s * 0.092, 0, H - 0.86), s < 0)
for n in ("Belly","Pelvis","Torso","Head","Hair","EyeWhite","EyeDark","Lips","UpperArm","Forearm","Hand","Thigh","Shin","Shoe","Sole"):
    bpy.data.objects[n].hide_render = True
for m in bpy.data.materials:
    m.use_nodes = True
    b = m.node_tree.nodes.get("Principled BSDF")
    if b: b.inputs["Base Color"].default_value = m.diffuse_color; b.inputs["Roughness"].default_value = 0.6
sun = bpy.data.objects.new("PV_Sun", bpy.data.lights.new("PV_Sun", 'SUN')); sun.data.energy = 3.0
sun.rotation_euler = (math.radians(55), 0, math.radians(-35)); sc.collection.objects.link(sun)
if sc.world is None: sc.world = bpy.data.worlds.new("W")
sc.world.use_nodes = True
bg = sc.world.node_tree.nodes.get("Background")
if bg: bg.inputs[0].default_value = (0.55, 0.62, 0.72, 1); bg.inputs[1].default_value = 1.0
cam = bpy.data.objects.new("PV_Cam", bpy.data.cameras.new("PV_Cam")); sc.collection.objects.link(cam); sc.camera = cam
cam.data.lens = 70
sc.view_settings.view_transform = 'Standard'
sc.render.resolution_x = 700; sc.render.resolution_y = 900
try: sc.render.engine = 'BLENDER_EEVEE'
except Exception: sc.render.engine = 'BLENDER_EEVEE_NEXT'
def shot(name, pos, target):
    cam.location = pos
    d = Vector(target) - Vector(pos)
    cam.rotation_euler = d.to_track_quat('-Z', 'Y').to_euler()
    sc.render.filepath = os.path.join(ROOT, name)
    bpy.ops.render.render(write_still=True)
shot("pv_front.png", (1.6, -4.2, 1.2), (0, 0, 0.92))
shot("pv_face.png", (0.35, -1.1, 1.72), (0, 0, 1.73))
print("rendered")
