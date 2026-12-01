# Converts tevy.dev CC0 vehicles (unpacked by decode.mjs) to FBX in the game's layout:
# front towards -Y, the car's left on +X, Z up, wheels on the ground at Z=0, one body mesh, and
# separate wheel objects ("wheel front left" ...) with their origin at the hub. Real size: the game
# shrinks vehicle models by 0.87, so they are exported 1/0.87 larger to arrive at true scale.
# Run: VEH_WORK=<folder with plain/<slug>.glb> blender -b -P Blender/vehicles/tevy_convert.py
import bpy, os, json
from mathutils import Vector, Matrix

HERE = os.path.dirname(os.path.abspath(__file__))
WORK = os.environ.get('VEH_WORK', '/workspace/vehdl/tevy')
SPECS = json.load(open(os.path.join(HERE, 'tevy_vehicles.json')))
ONLY = os.environ.get('VEH_ONLY')
WHEELS = {'wheel_FL': 'wheel front left', 'wheel_FR': 'wheel front right', 'wheel_RL': 'wheel rear left',
          'wheel_RR': 'wheel rear right', 'wheel_F': 'wheel front', 'wheel_R': 'wheel rear'}
GAME_SCALE = 0.87

def bounds(objs):
    mn = Vector((1e9,) * 3); mx = Vector((-1e9,) * 3)
    for o in objs:
        for c in o.bound_box:
            w = o.matrix_world @ Vector(c)
            for i in range(3):
                mn[i] = min(mn[i], w[i]); mx[i] = max(mx[i], w[i])
    return mn, mx

def descendants(o):
    out = []
    for c in o.children:
        out.append(c); out += descendants(c)
    return out

def join(objs, name):
    bpy.ops.object.select_all(action='DESELECT')
    for o in objs: o.select_set(True)
    bpy.context.view_layer.objects.active = objs[0]
    if len(objs) > 1: bpy.ops.object.join()
    j = bpy.context.view_layer.objects.active
    j.name = name; j.data.name = name
    return j

for name, spec in SPECS.items():
    if ONLY and name not in ONLY.split(','):
        continue
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.ops.import_scene.gltf(filepath=os.path.join(WORK, 'plain', spec['slug'] + '.glb'))
    for d in spec.get('delete', []):
        o = bpy.data.objects.get(d)
        if o:
            for c in descendants(o): bpy.data.objects.remove(c, do_unlink=True)
            bpy.data.objects.remove(o, do_unlink=True)

    # which meshes belong to which wheel, and where each hub is
    groups, hubs = {}, {}
    for node, key in WHEELS.items():
        o = bpy.data.objects.get(node)
        if o is None: continue
        hubs[key] = o.matrix_world.translation.copy()
        groups[key] = [m for m in [o] + descendants(o) if m.type == 'MESH']

    # bake every transform into the meshes, then drop the empties
    meshes = [o for o in bpy.data.objects if o.type == 'MESH']
    for o in meshes:
        mw = o.matrix_world.copy()
        o.parent = None
        o.matrix_world = mw
    for o in meshes:
        if o.data.users > 1: o.data = o.data.copy()   # shared wheel meshes get their own copy
    bpy.ops.object.select_all(action='DESELECT')
    for o in meshes: o.select_set(True)
    bpy.context.view_layer.objects.active = meshes[0]
    bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)
    for o in [o for o in bpy.data.objects if o.type != 'MESH']:
        bpy.data.objects.remove(o, do_unlink=True)

    in_wheel = {m.name for ms in groups.values() for m in ms}
    body_parts = [o for o in bpy.data.objects if o.type == 'MESH' and o.name not in in_wheel]

    # ground it, centre it, and size it for the game
    mn, mx = bounds(list(bpy.data.objects))
    centre = Vector(((mn.x + mx.x) / 2, (mn.y + mx.y) / 2, mn.z))
    s = 1.0 / GAME_SCALE
    xf = Matrix.Scale(s, 4) @ Matrix.Translation(-centre)
    for o in bpy.data.objects:
        o.data.transform(xf); o.data.update()
    for k in hubs: hubs[k] = xf @ hubs[k]
    bpy.context.view_layer.update()

    body = join(body_parts, name)
    wheels = []
    for key, ms in groups.items():
        w = join(ms, key)
        # origin at the hub, so the wheel spins in place
        w.data.transform(Matrix.Translation(-hubs[key])); w.location = hubs[key]
        wheels.append(w)

    # material names the game reads: body paint, glass, tyre, lights, chrome ...
    for m in body.data.materials:
        if m is None: continue
        n = m.name.lower()
        for pre, rgb in spec.get('recolor', {}).items():
            if n.startswith(pre) and m.node_tree:
                for nd in m.node_tree.nodes:
                    if nd.type == 'BSDF_PRINCIPLED':
                        nd.inputs['Base Color'].default_value = (rgb[0], rgb[1], rgb[2], 1.0)
        if spec.get('paint', True) and (n == 'paint' or n.startswith('paint_') or n.startswith('paint.')):
            m.name = 'body paint ' + m.name
    bpy.context.view_layer.update()

    # pictures (liveries, decals, printed tyres) are saved as PNGs for Resources/Vehicles/Textures, and
    # the material is renamed "tex <file>" so the game can find its picture (Unity does not reliably
    # read textures embedded in a Blender FBX). Paint keeps its name: the game paints it.
    for m in list(body.data.materials) + [mm for w in wheels for mm in w.data.materials]:
        if m is None or not m.node_tree or m.name.startswith(('body paint', 'tex ')):
            continue
        for nd in m.node_tree.nodes:
            if nd.type == 'TEX_IMAGE' and nd.image is not None and nd.image.size[0] > 0:
                key = '%s_%s' % (name, nd.image.name.replace('.', '_'))
                path = os.path.join(WORK, 'tex', key + '.png')
                os.makedirs(os.path.dirname(path), exist_ok=True)
                nd.image.filepath_raw = path
                nd.image.file_format = 'PNG'
                nd.image.save()
                m.name = 'tex ' + key
                break

    out = os.path.join(WORK, 'out', name + '.fbx')
    os.makedirs(os.path.dirname(out), exist_ok=True)
    bpy.ops.object.select_all(action='SELECT')
    bpy.ops.export_scene.fbx(filepath=out, use_selection=True, object_types={'MESH'}, mesh_smooth_type='FACE',
                             add_leaf_bones=False, bake_anim=False, path_mode='STRIP')
    mn, mx = bounds([body] + wheels)
    tris = sum(len(p.vertices) - 2 for o in [body] + wheels for p in o.data.polygons)
    print('DONE', name, 'size(m, in game)', [round(v * GAME_SCALE, 2) for v in (mx - mn)], 'wheels', sorted(k for k in groups),
          'radius', round(min((h.z for h in hubs.values()), default=0) * GAME_SCALE, 2), 'tris', tris,
          'mats', [m.name for m in body.data.materials if m][:40])
