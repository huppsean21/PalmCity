# Run: VEH_WORK=<folder> blender -b -P Blender/convert_vehicles.py, then copy <folder>/out/*.fbx to Assets/Resources/Vehicles/
# Converts the downloaded glTF vehicles to FBX in the same layout as the rgsdev pack:
# front towards -Y, car's left on +X, Z up, wheels on the ground at Z=0, one "Body" mesh and
# separate wheel objects named "wheel front left" etc. with their origin at the hub.
# Textured palettes are baked to flat colour materials so the game can use its own materials.
import bpy, bmesh, sys, math, os, json
from mathutils import Vector, Matrix

HERE = os.path.dirname(os.path.abspath(__file__))
# WORK holds glb/<file>.glb downloaded from the Poly Pizza listings in vehicles.json
WORK = os.environ.get('VEH_WORK', '/workspace/vehdl')
SPECS = json.load(open(os.path.join(HERE, 'vehicles.json')))

def bounds(objs):
    mn = Vector((1e9,)*3); mx = Vector((-1e9,)*3)
    for o in objs:
        for c in o.bound_box:
            w = o.matrix_world @ Vector(c)
            for i in range(3):
                mn[i] = min(mn[i], w[i]); mx[i] = max(mx[i], w[i])
    return mn, mx

def bake_flat(obj):
    """Replace textured materials with one flat material per colour sampled under each face."""
    me = obj.data
    if not me.uv_layers:
        return
    uv = me.uv_layers.active.data
    cache = {}
    newmats = {}
    old = list(me.materials)
    assign = []
    for poly in me.polygons:
        mat = old[poly.material_index] if poly.material_index < len(old) else None
        img = None
        if mat and mat.node_tree:
            for n in mat.node_tree.nodes:
                if n.type == 'TEX_IMAGE' and n.image:
                    img = n.image; break
        if img is None:
            assign.append(('keep', mat)); continue
        if img.name not in cache:
            cache[img.name] = (img.size[0], img.size[1], list(img.pixels[:]))
        w, h, px = cache[img.name]
        u = sum(uv[li].uv[0] for li in poly.loop_indices) / poly.loop_total
        v = sum(uv[li].uv[1] for li in poly.loop_indices) / poly.loop_total
        x = min(w-1, max(0, int((u % 1.0) * w))); y = min(h-1, max(0, int((v % 1.0) * h)))
        i = (y * w + x) * 4
        col = tuple(round(px[i+k] * 24) / 24 for k in range(3))
        assign.append(('col', col))
    me.materials.clear()
    index = {}
    for kind, val in assign:
        key = (kind, val.name if kind == 'keep' and val else val)
        if key not in index:
            if kind == 'keep':
                m = val
            else:
                m = bpy.data.materials.new("flat %d" % len(index))
                m.use_nodes = True
                m.node_tree.nodes['Principled BSDF'].inputs['Base Color'].default_value = (*val, 1)
            me.materials.append(m)
            index[key] = len(me.materials) - 1
    for poly, (kind, val) in zip(me.polygons, assign):
        poly.material_index = index[(kind, val.name if kind == 'keep' and val else val)]

def base_color(m):
    if m and m.node_tree and 'Principled BSDF' in m.node_tree.nodes:
        return Vector(m.node_tree.nodes['Principled BSDF'].inputs['Base Color'].default_value[:3])
    return Vector((0.8, 0.8, 0.8))

def area_by_material(obj):
    a = {}
    for p in obj.data.polygons:
        a[p.material_index] = a.get(p.material_index, 0) + p.area
    return a

for name, spec in SPECS.items():
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.ops.import_scene.gltf(filepath=os.path.join(WORK, 'glb', '%s.glb' % spec['file']))
    # flatten the hierarchy, keep world transforms
    for o in list(bpy.context.scene.objects):
        if o.parent:
            mw = o.matrix_world.copy(); o.parent = None; o.matrix_world = mw
    for o in list(bpy.context.scene.objects):
        if o.type != 'MESH':
            bpy.data.objects.remove(o)
    meshes = [o for o in bpy.context.scene.objects]
    for o in meshes:
        o.select_set(True)
    bpy.context.view_layer.objects.active = meshes[0]
    bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)
    # turn to face -Y
    rz = spec.get('rotateZ', 0)
    if rz:
        for o in meshes:
            o.data.transform(Matrix.Rotation(math.radians(rz), 4, 'Z'))
            o.data.update()
        bpy.context.view_layer.update()
    mn, mx = bounds(meshes)
    length = mx.y - mn.y
    s = spec['length'] / length if 'length' in spec else spec['width'] / (mx.x - mn.x)
    centre = Vector(((mn.x + mx.x) / 2, (mn.y + mx.y) / 2, mn.z))
    for o in meshes:
        o.data.transform(Matrix.Translation(-centre))
        o.data.transform(Matrix.Scale(s, 4))
        o.data.update()
    bpy.context.view_layer.update()

    for o in meshes:
        bake_flat(o)

    # wheels: by name, or by clustering small round parts at the four corners
    wheels = {}
    rest = []
    for o in meshes:
        n = o.name.lower()
        if 'wheel' in n:
            front = 'front' in n
            mnw, mxw = bounds([o]); c = (mnw + mxw) / 2
            if not front and 'back' in n and (mxw.x - mnw.x) > 0.8:
                key = 'wheel rear'
            else:
                side = 'left' if c.x > 0 else 'right'
                key = 'wheel %s %s' % ('front' if front else 'rear', side)
            wheels.setdefault(key, []).append(o)
        else:
            rest.append(o)
    if spec.get('clusterWheels'):
        bmn, bmx = bounds(meshes)
        keep = []
        for o in rest:
            mnw, mxw = bounds([o]); c = (mnw + mxw) / 2; size = mxw - mnw
            round_part = size.y > 0.15 and abs(size.y - size.z) < 0.25 * size.y
            if round_part and mxw.z < spec['clusterWheels'] and size.y < spec['clusterWheels'] * 1.1 and abs(c.x) > (bmx.x - bmn.x) * 0.25:
                key = 'wheel %s %s' % ('front' if c.y < 0 else 'rear', 'left' if c.x > 0 else 'right')
                wheels.setdefault(key, []).append(o)
            else:
                keep.append(o)
        rest = keep

    def join(objs, newname):
        bpy.ops.object.select_all(action='DESELECT')
        for o in objs: o.select_set(True)
        bpy.context.view_layer.objects.active = objs[0]
        if len(objs) > 1: bpy.ops.object.join()
        j = bpy.context.view_layer.objects.active
        j.name = newname; j.data.name = newname
        return j

    body = join(rest, spec['name'])
    wheel_objs = []
    for key, objs in wheels.items():
        w = join(objs, key)
        bpy.ops.object.select_all(action='DESELECT'); w.select_set(True); bpy.context.view_layer.objects.active = w
        bpy.ops.object.origin_set(type='ORIGIN_GEOMETRY', center='BOUNDS')
        wheel_objs.append(w)

    # a combined axle becomes a left and a right wheel, so every car has four wheels to spin
    for w in list(wheel_objs):
        if w.name not in ('wheel rear', 'wheel front'):
            continue
        base = w.name
        bpy.ops.object.select_all(action='DESELECT'); w.select_set(True); bpy.context.view_layer.objects.active = w
        bpy.ops.object.mode_set(mode='EDIT')
        bm = bmesh.from_edit_mesh(w.data)
        for f in bm.faces:
            f.select_set((w.matrix_world @ f.calc_center_median()).x < 0)
        bmesh.update_edit_mesh(w.data)
        bpy.ops.mesh.separate(type='SELECTED')
        bpy.ops.object.mode_set(mode='OBJECT')
        parts = [o for o in bpy.context.selected_objects]
        wheel_objs.remove(w)
        for o in parts:
            mnw, mxw = bounds([o])
            side = 'left' if (mnw.x + mxw.x) / 2 > 0 else 'right'
            o.name = '%s %s' % (base, side); o.data.name = o.name
            bpy.ops.object.select_all(action='DESELECT'); o.select_set(True); bpy.context.view_layer.objects.active = o
            bpy.ops.object.origin_set(type='ORIGIN_GEOMETRY', center='BOUNDS')
            wheel_objs.append(o)
        wheels[base + ' left'] = wheels[base + ' right'] = wheels.pop(base)

    # a model with no wheel parts (the motorbike) still needs a second object, or Unity folds the
    # single mesh into the root and its axis turn is lost when the game resets the root
    if not wheel_objs:
        seat = bpy.data.objects.new('seat', None)
        bpy.context.scene.collection.objects.link(seat)
        mnb, mxb = bounds([body])
        seat.location = (0.0, 0.2, mxb.z * 0.55)

    # material names the game understands: windows, tires, lights, one "body paint"
    def rename(m, n):
        if m: m.name = n
    for w in wheel_objs:
        for m in w.data.materials:
            if m and not m.name.startswith(('tires', 'rim')):
                rename(m, 'tires' if base_color(m).length < 0.12 else 'rim ' + m.name)
    areas = area_by_material(body)
    best, best_area = None, 0
    for idx, m in enumerate(body.data.materials):
        if m is None: continue
        n = m.name.lower(); c = base_color(m)
        if 'window' in n or (c.length < 0.08):
            rename(m, 'windows' if 'window' in n else 'dark ' + m.name); continue
        if 'headlight' in n or 'whitelight' in n: rename(m, 'headlights'); continue
        if 'tail' in n or 'brake' in n: rename(m, 'rear lights'); continue
        if 'bluelight' in n or 'redlight' in n: rename(m, 'siren lights'); continue
        if c.length < 0.3 and c.z > c.x:
            rename(m, 'windows ' + m.name); continue
        # the body colour: the biggest coloured area, or the biggest area when nothing is coloured
        score = areas.get(idx, 0) * (4.0 if max(c) - min(c) > 0.15 else 1.0)
        if score > best_area:
            best, best_area = m, score
    if best is not None and spec.get('paint', True):
        rename(best, 'body paint')
    for m in body.data.materials:
        if m and m.name.startswith('flat'):
            c = base_color(m)
            # glass in the baked palettes is a dark blue-grey
            if c.length < 0.3 and c.z >= c.x: rename(m, 'windows ' + m.name)

    out = os.path.join(WORK, 'out', '%s.fbx' % spec['name'])
    bpy.ops.object.select_all(action='SELECT')
    bpy.ops.export_scene.fbx(filepath=out, use_selection=True, object_types={'MESH', 'EMPTY'}, mesh_smooth_type='FACE', add_leaf_bones=False, bake_anim=False, path_mode='STRIP')
    bmn, bmx = bounds([body] + wheel_objs)
    print('DONE', spec['name'], 'size', [round(x, 2) for x in (bmx - bmn)], 'wheels', sorted(k for k in wheels), 'mats', [m.name for m in body.data.materials if m])
