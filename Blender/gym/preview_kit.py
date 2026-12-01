# Headless Blender preview + validation for the gym kit (our CC0 OBJ files only).
# Workflow idea from gta-scout (MIT, Dryxio): 4-azimuth renders, a manifest with SHA-256 digests,
# missing-material flagged magenta, low-signal (blank/flat) renders flagged. Own code, no game files.
import bpy, sys, os, json, hashlib, math, glob
from mathutils import Vector
argv = sys.argv[sys.argv.index('--') + 1:]
src, out = argv[0], argv[1]
os.makedirs(out, exist_ok=True)
scene = bpy.context.scene
scene.render.engine = 'BLENDER_EEVEE_NEXT'
scene.render.resolution_x = scene.render.resolution_y = 320
scene.render.film_transparent = False
scene.world = bpy.data.worlds.new('w'); scene.world.use_nodes = True
scene.world.node_tree.nodes['Background'].inputs[0].default_value = (0.55, 0.57, 0.6, 1)
scene.world.node_tree.nodes['Background'].inputs[1].default_value = 0.8
manifest = []
for path in sorted(glob.glob(os.path.join(src, '*.obj'))):
    name = os.path.basename(path)[:-4]
    for o in list(bpy.data.objects): bpy.data.objects.remove(o, do_unlink=True)
    bpy.ops.wm.obj_import(filepath=path, forward_axis='NEGATIVE_Z', up_axis='Y')
    objs = [o for o in bpy.context.scene.objects if o.type == 'MESH']
    missing = 0; tris = 0
    for o in objs:
        tris += sum(len(p.vertices) - 2 for p in o.data.polygons)
        for slot in o.material_slots:
            m = slot.material
            if m is None:
                missing += 1; continue
            parts = m.name.split('.')[0].split('_'); col = next((p for p in reversed(parts) if len(p) == 7 and p[0] == 'c' and all(ch in '0123456789abcdef' for ch in p[1:])), None)
            if col is None: rgb = (1, 0, 1); missing += 1
            else: rgb = tuple(int(col[1 + 2 * i:3 + 2 * i], 16) / 255 for i in range(3))
            m.use_nodes = True; b = m.node_tree.nodes.get('Principled BSDF')
            b.inputs['Base Color'].default_value = (rgb[0] ** 2.2, rgb[1] ** 2.2, rgb[2] ** 2.2, 1)
    lo = Vector((1e9,) * 3); hi = Vector((-1e9,) * 3)
    for o in objs:
        for v in o.bound_box:
            w = o.matrix_world @ Vector(v); lo = Vector(map(min, lo, w)); hi = Vector(map(max, hi, w))
    size = hi - lo; c = (lo + hi) / 2; r = max(size) * 1.35 + 0.3
    sun = bpy.data.objects.new('sun', bpy.data.lights.new('sun', 'SUN')); sun.data.energy = 3.5
    sun.rotation_euler = (math.radians(50), 0, math.radians(30)); scene.collection.objects.link(sun)
    cam = bpy.data.objects.new('cam', bpy.data.cameras.new('cam')); scene.collection.objects.link(cam); scene.camera = cam
    views = []
    for k, az in enumerate((30, 120, 210, 300)):
        a = math.radians(az)
        cam.location = c + Vector((math.cos(a) * r, math.sin(a) * r, r * 0.45))
        cam.rotation_euler = (c - cam.location).to_track_quat('-Z', 'Y').to_euler()
        f = os.path.join(out, f'{name}_{az:03d}.png'); scene.render.filepath = f
        bpy.ops.render.render(write_still=True)
        img = bpy.data.images.load(f); px = list(img.pixels)[::4 * 7]; img.user_clear(); bpy.data.images.remove(img)
        mean = sum(px) / len(px); var = sum((p - mean) ** 2 for p in px) / len(px)
        views.append({'path': f, 'sha256': hashlib.sha256(open(f, 'rb').read()).hexdigest(), 'signal': round(var ** 0.5, 4)})
    manifest.append({'model': name, 'size_m': [round(size.x, 2), round(size.z, 2), round(size.y, 2)], 'tris': tris,
                     'missing_materials': missing, 'low_signal': any(v['signal'] < 0.02 for v in views), 'views': views})
    print('PREVIEW', name, manifest[-1]['size_m'], tris, missing)
json.dump(manifest, open(os.path.join(out, 'manifest.json'), 'w'), indent=1)
