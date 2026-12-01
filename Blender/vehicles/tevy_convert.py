# Converts tevy.dev CC0 vehicles (unpacked by decode.mjs) to FBX in the game's layout:
# front towards -Y, the car's left on +X, Z up, wheels on the ground at Z=0, one body mesh, and
# separate wheel objects ("wheel front left" ...) with their origin at the hub. Real size: the game
# shrinks vehicle models by 0.87, so they are exported 1/0.87 larger to arrive at true scale.
# Run: VEH_WORK=<folder with plain/<slug>.glb> blender -b -P Blender/tevy_convert.py
import bpy, bmesh, os, json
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

def marker(key, at):
    # a 1 cm cube the game reads as a position and hides
    bpy.ops.mesh.primitive_cube_add(size=0.01, location=at)
    o = bpy.context.active_object; o.name = key; o.data.name = key
    mat = bpy.data.materials.get('anchor') or bpy.data.materials.new('anchor')
    o.data.materials.append(mat)
    return o

def verts_of(names):
    out = []
    for n in names:
        o = bpy.data.objects.get(n)
        if o and o.type == 'MESH': out += [o.matrix_world @ v.co for v in o.data.vertices]
    return out

def cut_doors(spec, groups, hubs, parts, part_origin):
    """Separates each front door (outer skin and side window) from the baked body into its own mesh."""
    claimed = {m.name for ms in list(groups.values()) + list(parts.values()) for m in ms}
    shell = [o for o in bpy.data.objects if o.type == 'MESH' and o.name not in claimed]
    mn, mx = bounds(shell)
    hw = max(abs(mn.x), abs(mx.x))
    fl = hubs.get('wheel front left'); wm = groups.get('wheel front left')
    if fl is None or not wm: return
    r = (bounds(wm)[1].z - bounds(wm)[0].z) * 0.5
    cut = spec.get('door_cut') or {}
    # the door starts just ahead of the side window (the A-pillar foot) and never inside the wheel arch
    sg = [o.matrix_world @ v.co for o in shell if o.name.lower().startswith('glass_side') for v in o.data.vertices]
    auto0 = fl.y + r * 1.08
    if sg: auto0 = max(auto0, min(v.y for v in sg) - 0.06)
    y0 = cut.get('y', [auto0, 0])[0]
    y1 = cut.get('y', [0, y0 + cut.get('len', 0.92)])[1]
    z0 = cut.get('z', [fl.z - r * 0.05, 0])[0]
    if 'z' in cut:
        z1 = cut['z'][1]
    else:
        # the top of the side windows over the door, else most of the way up the body
        gl = [o.matrix_world @ v.co for o in shell if 'glass' in o.name.lower() or any(m and 'glass' in m.name.lower() for m in o.data.materials)
              for v in o.data.vertices]
        gl = [v for v in gl if y0 <= v.y <= y1 and abs(v.x) > hw * 0.6]
        z1 = max((v.z for v in gl), default=mn.z + (mx.z - mn.z) * 0.85)
    xin = cut.get('x_in', 0.62)
    for side, key in ((1, 'door left'), (-1, 'door right')):
        pieces = []
        for o in shell:
            if any(k in o.name.lower() for k in ('interior', 'seat', 'steering', 'dash', 'caliper', 'headliner', 'belt')): continue
            me = o.data
            bm = bmesh.new(); bm.from_mesh(me); bm.faces.ensure_lookup_table()
            # clean door lines: slice the outer skin along the door's edges first
            for co, no in (((0, y0, 0), (0, 1, 0)), ((0, y1, 0), (0, 1, 0)), ((0, 0, z0), (0, 0, 1)), ((0, 0, z1), (0, 0, 1))):
                outer = [f for f in bm.faces if f.calc_center_median().x * side > hw * xin * 0.85]
                if not outer: break
                geom = list({v for f in outer for v in f.verts}) + list({e for f in outer for e in f.edges}) + outer
                bmesh.ops.bisect_plane(bm, geom=geom, plane_co=co, plane_no=no)
                bm.faces.ensure_lookup_table()
            bm.faces.ensure_lookup_table()
            sel = [f for f in bm.faces if y0 <= f.calc_center_median().y <= y1 and z0 <= f.calc_center_median().z <= z1
                   and f.calc_center_median().x * side > hw * xin and abs(f.normal.x) > 0.2]
            if not sel:
                bm.free(); continue
            keep = set(sel)
            # the sliced mesh first, so face numbers in the copy match
            bm.faces.index_update()
            bm.to_mesh(me); me.update()
            bm.faces.ensure_lookup_table()
            # the door: a copy of the object with everything else removed
            d = o.copy(); d.data = me.copy(); d.name = '%s %s' % (key, o.name)
            bpy.context.collection.objects.link(d)
            bd = bmesh.new(); bd.from_mesh(d.data); bd.faces.ensure_lookup_table()
            idx = {f.index for f in keep}
            bmesh.ops.delete(bd, geom=[f for f in bd.faces if f.index not in idx], context='FACES')
            # a dark inner skin, so the open door is not see-through from inside
            # (not behind the window: the glass stays see-through, so the driver shows)
            mats = d.data.materials
            opaque = [f for f in bd.faces if not (f.material_index < len(mats) and mats[f.material_index]
                      and ('glass' in mats[f.material_index].name.lower() or 'window' in mats[f.material_index].name.lower()))]
            inner = bmesh.ops.duplicate(bd, geom=opaque)['geom']
            inner_faces = [g for g in inner if isinstance(g, bmesh.types.BMFace)]
            bmesh.ops.reverse_faces(bd, faces=inner_faces)
            for v in {v for f in inner_faces for v in f.verts}: v.co.x -= side * 0.012
            trim = next((i for i, m in enumerate(d.data.materials) if m and 'trim_matte' in m.name.lower()), None)
            if trim is None:
                tm = bpy.data.materials.get('trim_matte_door') or bpy.data.materials.new('trim_matte_door')
                tm.diffuse_color = (0.05, 0.05, 0.05, 1); d.data.materials.append(tm); trim = len(d.data.materials) - 1
            for f in inner_faces: f.material_index = trim
            bd.to_mesh(d.data); bd.free()
            bmesh.ops.delete(bm, geom=sel, context='FACES')
            bm.to_mesh(me); bm.free(); me.update()
            pieces.append(d)
        if pieces:
            hinge = Vector((side * hw, y0, (z0 + z1) * 0.5))
            parts[key] = pieces; part_origin[key] = hinge
    print('DOORCUT', 'y', round(y0, 2), round(y1, 2), 'z', round(z0, 2), round(z1, 2), 'hw', round(hw, 2), {k: len(parts.get(k, [])) for k in ('door left', 'door right')})

def rider_anchors(spec, s, hubs, part_origin, parts, bars_names, skip):
    # export space: front is -Y, the vehicle's left is +X, Z up, s units per metre
    adj = spec.get('anchor_adjust', {})
    bars = verts_of(bars_names)
    body = verts_of([o.name for o in bpy.data.objects if o.type == 'MESH' and o.name not in skip and o.name not in bars_names])
    rear = [h for k, h in hubs.items() if 'rear' in k]
    yr = sum((h.y for h in rear), 0.0) / max(1, len(rear))
    out = {}
    if bars:
        cx = sum((v.x for v in bars), 0.0) / len(bars)
        for key, side in (('anchor grip left', 1), ('anchor grip right', -1)):
            vs = [v for v in bars if (v.x - cx) * side > 0]
            far = max((v.x - cx) * side for v in vs)
            pts = [v for v in vs if (v.x - cx) * side > far - spec.get('grip_band', 0.06) * s]
            out[key] = sum(pts, Vector()) / len(pts)
    yb = sum((out[k].y for k in out), 0.0) / max(1, len(out)) if out else min(v.y for v in body)
    # seat: the top of the body, between the bars and the rear axle, near the centre line
    front = [h for k, h in hubs.items() if 'front' in k]
    yf = sum((h.y for h in front), 0.0) / max(1, len(front))
    sx = spec.get('seat_x', 0.0) * s
    if 'seat' in spec:
        # a fraction of the way from the front axle to the rear one, on top of whatever is there below zmax
        frac, zmax = spec['seat']
        sy = yf + (yr - yf) * frac
        band, grow = [], 1.0
        while not band and grow < 9:
            band = [v for v in body if abs(v.x - sx) < 0.08 * s * grow and abs(v.y - sy) < 0.05 * s * grow and v.z < zmax * s]
            grow *= 1.5
        if 'seat_x' in spec or grow > 1.6:
            pass
    else:
        lo, hi = spec.get('seat_range', [0.3, 1.0])
        band = [v for v in body if abs(v.x) < 0.08 * s and yb + (yr - yb) * lo <= v.y <= yb + (yr - yb) * hi]
    if not band: print('NOBAND', spec['slug'], len(body), yf, yr, sx, sorted(set(round(v.z/s,1) for v in body))[:30])
    top = max(v.z for v in band)
    pts = [v for v in band if v.z > top - 0.015 * s]
    seat = sum(pts, Vector()) / len(pts)
    seat.z = top
    if 'seat' in spec:
        seat.x, seat.y = sx, sy
    out['anchor seat'] = seat
    # feet: pedals (the game uses the pedal markers) or the most outboard peg or floorboard below the seat
    if 'pedal left' not in parts and not spec.get('pedal_markers'):
        fy = seat.y + spec.get('foot_forward', -0.25) * s
        for key, side in (('anchor foot left', 1), ('anchor foot right', -1)):
            if 'feet' in spec:
                frac, lat, z = spec['feet']
                out[key] = Vector((sx + lat * s * side, yf + (yr - yf) * frac, z * s))
            elif 'foot_x' in spec:
                fx = spec['foot_x'] * s * side
                col = [v for v in body if abs(v.x - fx) < 0.05 * s and abs(v.y - fy) < 0.08 * s and v.z < seat.z - 0.25 * s]
                z = max((v.z for v in col), default=0.3 * s)
                out[key] = Vector((fx, fy, z))
            else:
                zone = [v for v in body if v.x * side > 0 and abs(v.y - fy) < 0.15 * s and 0.15 * s < v.z < seat.z - 0.3 * s]
                if not zone: continue
                far = max(v.x * side for v in zone)
                pts = [v for v in zone if v.x * side > far - 0.03 * s]
                out[key] = sum(pts, Vector()) / len(pts)
    print('ANCHORS', spec['slug'], {k: tuple(round(c / s, 3) for c in v) for k, v in out.items()}, 'hubs y', round(yf / s, 3), round(yr / s, 3))
    for k, d in adj.items():
        if k in out: out[k] = out[k] + Vector(d) * s
    return out

def head_top(x, yy, zs, t, bs, s):
    import math
    # the game's driver: spine reclined by t from the hips (head joint 0.635 up it), the head itself tipped forward
    # to 0.3 t so the eyes stay on the road; the top of the hair 0.262 above the head joint
    th = 0.3 * t
    return Vector((x, yy + (0.635 * math.sin(t) + 0.262 * math.sin(th)) * bs * s,
                   zs + (0.10 + 0.635 * math.cos(t) + 0.262 * math.cos(th)) * bs * s))


def clear_window_backing(s):
    # some models paint their side windows black from behind (a dark panel just inside the glass): drop those
    # panels, so the see-through glass shows the driver as in San Andreas. Only flat dark trim lying parallel to
    # and within 3.5 cm of a glass face goes; frames round the glass are at an angle to it and stay.
    import bmesh
    from mathutils.bvhtree import BVHTree
    removed = 0
    for o in bpy.data.objects:
        if o.type != 'MESH' or o.name.startswith('anchor'):
            continue
        mats = o.data.materials
        def mname(i):
            return (mats[i].name.lower() if i < len(mats) and mats[i] else '')
        bm = bmesh.new(); bm.from_mesh(o.data); bm.faces.ensure_lookup_table()
        glass = [f for f in bm.faces if ('glass' in mname(f.material_index) or 'window' in mname(f.material_index)) and 'mirror' not in mname(f.material_index)]
        if not glass:
            bm.free(); continue
        verts = [v.co.copy() for v in bm.verts]
        tree = BVHTree.FromPolygons(verts, [[v.index for v in f.verts] for f in glass])
        doomed = []
        for f in bm.faces:
            n = mname(f.material_index)
            if not ('panel_gap' in n or 'trim_matte' in n):
                continue
            hit = tree.find_nearest(f.calc_center_median())
            if hit[0] is None or hit[3] > 0.035 * s:
                continue
            if abs(f.normal.dot(hit[1])) > 0.8:
                doomed.append(f)
        if doomed:
            removed += len(doomed)
            bmesh.ops.delete(bm, geom=doomed, context='FACES')
            bm.to_mesh(o.data); o.data.update()
        bm.free()
    print('WINDOWBACKING removed', removed)


def cabin_anchors(spec, s, parts, body_parts, steer_names):
    # Where a driver sits in a car, worked out from the car's own shape (game space: left +X, front -Y, Z up):
    # hips on the seat cushion, the back reclined just enough that the head clears the roof lining, hands on
    # the wheel at a quarter to three, feet on the floor by the pedals. The rig's measurements (metres): hip
    # joint 0.10 above the seat, head top 0.895 and shoulders 0.545 up the spine, shoulders 0.225 out, arm
    # reach 0.58. Markers: seat, back (a point up the spine), roof (lining above the head), wheel, grips, feet.
    from mathutils.bvhtree import BVHTree
    import math
    bm = bmesh.new()
    for o in body_parts:
        if o.name in steer_names: continue
        bm.from_mesh(o.data)
    bm.normal_update()
    tree = BVHTree.FromBMesh(bm)
    vs = [v.co for v in bm.verts]
    hw = max(v.x for v in vs); top = max(v.z for v in vs); bottom = min(v.z for v in vs)
    def hits(x, y, z0, up):
        out = []
        o = Vector((x, y, z0))
        d = Vector((0, 0, 1 if up else -1))
        for _ in range(40):
            loc, nrm, idx, dist = tree.ray_cast(o, d)
            if loc is None: break
            out.append((loc.z, nrm.z))
            o = loc + d * 0.002 * s
        return out
    steer = verts_of(steer_names) if steer_names else []
    door = parts.get('door left')
    dvs = [v.co for m in door for v in m.data.vertices] if door else []
    ov = spec.get('cabin', {})
    wheel = None
    if steer:
        mn = Vector((min(v.x for v in steer), min(v.y for v in steer), min(v.z for v in steer)))
        mx = Vector((max(v.x for v in steer), max(v.y for v in steer), max(v.z for v in steer)))
        if mx.x > 0.05 * s:
            wheel = ((mn + mx) / 2, max(mx.x - mn.x, mx.z - mn.z) / 2)
    x = ov['x'] * s if 'x' in ov else (wheel[0].x if wheel else 0.40 * hw)
    y0 = ov['y'] * s if 'y' in ov else (wheel[0].y + 0.52 * s if wheel else (max(v.y for v in dvs) - 0.34 * s if dvs else 0.0))

    def cushion(y, near=None):
        col = hits(x, y, top + 0.1 * s, False)
        roof_top = col[0][0] if col else top
        cands = [z for z, nz in col if nz > 0.5 and roof_top - 0.55 * s > z > bottom + 0.3 * s]
        if near is not None:
            cands = [z for z in cands if abs(z - near) < 0.12 * s]
            return max(cands) if cands else near
        if 'seat_z' in ov: return ov['seat_z'] * s
        if wheel:
            c2 = [z for z in cands if wheel[0].z - 0.62 * s < z < wheel[0].z - 0.12 * s]
            return max(c2) if c2 else wheel[0].z - 0.36 * s
        return max(cands) if cands else bottom + 0.5 * s

    zc0 = cushion(y0)
    if os.environ.get('CABIN_COLS'):
        for dy in [k * 0.25 for k in range(-12, 13)]:
            print('COL', spec['slug'], 'x', round(x / s, 2), 'y', round((y0 + dy * s) / s, 2), [(round(z / s, 2), round(nz, 1)) for z, nz in hits(x, y0 + dy * s, top + 0.1 * s, False)][:12])
    if wheel is None:
        wheel = (Vector((x, y0 - 0.48 * s, zc0 + 0.36 * s)), 0.19 * s)
    c, r = wheel
    grips = [c + Vector((0.92 * r, 0, -0.1 * r)), c + Vector((-0.92 * r, 0, -0.1 * r))]

    def roof_over(px, py, pz):
        up = [z for z, nz in hits(px, py, pz - 0.35 * s, True)]
        return min(up) if up else top + 1.0 * s

    best = None
    D = (y0 - c.y)
    for bs in (1.0, 0.97, 0.94, 0.91, 0.88):          # body scale: a big driver in a tiny coupe sits a touch smaller
        for step in range(0, 18):
            yy = c.y + D - step * 0.02 * s
            if yy - c.y < (0.26 if bs > 0.9 else 0.2) * s: break
            zs = cushion(yy, zc0) - 0.03 * s           # the cushion gives a little under the driver
            for th in range(4, 40 if bs > 0.9 else 50, 2):
                t = math.radians(th)
                head = head_top(x, yy, zs, t, bs, s)
                clear = roof_over(head.x, head.y, head.z) - head.z
                sh = [Vector((x + sd * 0.225 * bs * s, yy + 0.545 * bs * s * math.sin(t), zs + (0.10 + 0.545 * math.cos(t)) * bs * s)) for sd in (1, -1)]
                reach = max((sh[0] - grips[0]).length, (sh[1] - grips[1]).length)
                if os.environ.get('CABIN_DBG') and bs < 0.9 and th % 8 == 0: print('DBG', step, th, round(clear / s, 3), round(reach / s, 3))
                if clear >= 0.045 * s and reach <= 0.58 * bs * s:
                    score = abs(th - 16) + step * 2.5
                    if best is None or score < best[0]:
                        best = (score, yy, zs, th, clear, reach, bs)
        if best is not None: break
    if best is None:
        # nothing fits both: the smallest driver, head clear, as close to the wheel as the cushion allows
        bs = 0.88; yy = c.y + 0.30 * s; zs = cushion(yy, zc0) - 0.03 * s
        for th in range(4, 50, 2):
            t = math.radians(th)
            head = head_top(x, yy, zs, t, bs, s)
            clear = roof_over(head.x, head.y, head.z) - head.z
            if clear >= 0.045 * s: break
        sh = Vector((x + 0.225 * bs * s, yy + 0.545 * bs * s * math.sin(t), zs + (0.10 + 0.545 * math.cos(t)) * bs * s))
        best = (0, yy, zs, th, clear, (sh - grips[0]).length, bs)
    _, yy, zs, th, clear, reach, bs = best
    t = math.radians(th)
    seat = Vector((x, yy, zs))
    head = head_top(x, yy, zs, t, bs, s)
    out = {}
    out['anchor cabin seat'] = seat
    out['anchor cabin back'] = seat + Vector((0, 0.5 * bs * s * math.sin(t), 0.5 * bs * s * math.cos(t)))   # its length is 0.5 m x body scale
    out['anchor cabin roof'] = Vector((head.x, head.y, roof_over(head.x, head.y, head.z)))
    out['anchor cabin wheel'] = c.copy()
    out['anchor cabin grip left'] = grips[0]
    out['anchor cabin grip right'] = grips[1]
    fy = yy - 0.80 * s
    fl = [z for z, nz in hits(x, fy, zs, False) if nz > 0.4]
    floor_z = ov['floor_z'] * s if 'floor_z' in ov else (fl[0] if fl else zs - 0.35 * s)
    out['anchor cabin foot left'] = Vector((x + 0.1 * s, fy, floor_z))
    out['anchor cabin foot right'] = Vector((x - 0.1 * s, fy, floor_z))
    if os.environ.get('CABIN_DUMP'):
        segs = []
        for f in bm.faces:
            cs = [v.co for v in f.verts]
            if all(abs(v.x - x) > 0.12 * s for v in cs): continue
            if not any(abs(v.x - x) < 0.12 * s for v in cs): continue
            for k in range(len(cs)):
                a1, b1 = cs[k], cs[(k + 1) % len(cs)]
                segs.append([round(a1.y / s, 3), round(a1.z / s, 3), round(b1.y / s, 3), round(b1.z / s, 3)])
        json.dump({'segs': segs[:60000], 'marks': {k: [v.y / s, v.z / s] for k, v in out.items()}, 'steer': [[v.y / s, v.z / s] for v in steer][:3000], 'th': th, 'bs': bs},
                  open('/tmp/cab_%s.json' % spec['slug'], 'w'))
    print('CABIN', spec['slug'], 'wheelx', round(c.x / s, 3), 'r', round(r / s, 3), 'seatx', round(x / s, 3), 'seat', [round(v / s, 3) for v in seat], 'recline', th, 'scale', bs, 'head clear', round(clear / s, 3),
          'reach', round(reach / s, 3), 'hip behind wheel', round((yy - c.y) / s, 3), 'steer' if steer else 'nosteer', 'floor drop', round((zs - floor_z) / s, 3))
    bm.free()
    return out

for name, spec in SPECS.items():
    if ONLY and name not in ONLY.split(','):
        continue
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.ops.import_scene.gltf(filepath=os.path.join(WORK, 'plain', spec['slug'] + '.glb'))
    for old, new in spec.get('rename_nodes', {}).items():
        o = bpy.data.objects.get(old)
        if o: o.name = new
    # drop a too-tall saddle and the top of its post (so an average rider's feet reach the pedals)
    for low in spec.get('lower', []):
        for nm in low['nodes']:
            o = bpy.data.objects.get(nm)
            if not o: continue
            mw = o.matrix_world.copy(); inv = mw.inverted()
            for v in o.data.vertices:
                w = mw @ v.co
                if w.z > low['above'] and low['y'][0] <= w.y <= low['y'][1]:
                    v.co = inv @ (w + Vector((0, 0, low['dz'])))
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

    # moving parts other than wheels: cranks with their pedals (each on its own pivot)
    parts, part_origin = {}, {}
    for node, key in (('pedal_L', 'pedal left'), ('pedal_R', 'pedal right'), ('cranks', 'cranks')):
        o = bpy.data.objects.get(node)
        if o is None: continue
        claimed = {m.name for ms in list(groups.values()) + list(parts.values()) for m in ms}
        part_origin[key] = o.matrix_world.translation.copy()
        parts[key] = [m for m in [o] + descendants(o) if m.type == 'MESH' and m.name not in claimed]
    # front doors on their own hinge: models that have door nodes keep them ("door left" is the car's left, +X)
    for nodes, key in ((('door_FL', 'door_L'), 'door left'), (('door_FR', 'door_R'), 'door right')):
        if spec.get('door_cut') is not None: break
        o = next((bpy.data.objects.get(n) for n in nodes if bpy.data.objects.get(n)), None)
        if o is None: continue
        claimed = {m.name for ms in list(groups.values()) + list(parts.values()) for m in ms}
        ms = [m for m in [o] + descendants(o) if m.type == 'MESH' and m.name not in claimed]
        if not ms: continue
        xs = [abs((m.matrix_world @ Vector(c)).x) for m in ms for c in m.bound_box]
        hinge = o.matrix_world.translation.copy()
        hinge.x = max(xs) * (1 if hinge.x >= 0 else -1)
        parts[key] = ms; part_origin[key] = hinge
    # the bars the rider holds (their meshes stay in the body; only their shape is used, for the grips)
    bars_node = bpy.data.objects.get(spec.get('bars', 'handlebar')) or bpy.data.objects.get('fork') or bpy.data.objects.get('steering_wheel')
    claimed = {m.name for ms in groups.values() for m in ms}
    bars_names = {m.name for m in ([bars_node] + descendants(bars_node) if bars_node else []) if m.type == 'MESH' and m.name not in claimed}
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

    # models without door parts: cut the front doors out of the body shell along the door lines
    if spec.get('door_cut') is not None or (spec.get('doors', True) and not spec.get('rider') and 'door left' not in parts and len(groups) >= 4):
        cut_doors(spec, groups, hubs, parts, part_origin)

    in_wheel = {m.name for ms in list(groups.values()) + list(parts.values()) for m in ms}
    body_parts = [o for o in bpy.data.objects if o.type == 'MESH' and o.name not in in_wheel]

    # ground it, centre it, and size it for the game
    mn, mx = bounds(list(bpy.data.objects))
    centre = Vector(((mn.x + mx.x) / 2, (mn.y + mx.y) / 2, mn.z))
    s = 1.0 / GAME_SCALE
    xf = Matrix.Scale(s, 4) @ Matrix.Translation(-centre)
    for o in bpy.data.objects:
        o.data.transform(xf); o.data.update()
    for k in hubs: hubs[k] = xf @ hubs[k]
    for k in part_origin: part_origin[k] = xf @ part_origin[k]
    bpy.context.view_layer.update()

    # where the rider touches the vehicle: seat, feet (pegs or floor) and hands (grips), as named markers
    if spec.get('rider'):
        anchors = rider_anchors(spec, s, hubs, part_origin, parts, bars_names, in_wheel)
    else:
        anchors = cabin_anchors(spec, s, parts, body_parts, bars_names)

    body = join(body_parts, name)
    part_objs = {}
    for key, ms in parts.items():
        if not ms: continue
        p = join(ms, key)
        p.data.transform(Matrix.Translation(-part_origin[key])); p.location = part_origin[key]
        part_objs[key] = p
    bpy.context.view_layer.update()
    if 'cranks' in part_objs:
        cr = part_objs['cranks']
        if spec.get('pedal_markers'):
            # pedals are part of the crank mesh: mark the middle of each pedal
            for key, side in (('pedal left', 1), ('pedal right', -1)):
                # platform pedals stick out furthest sideways
                vs = [cr.matrix_world @ v.co for v in cr.data.vertices if v.co.x * side > 0.03 * s]
                far = max((v.co.x * side for v in cr.data.vertices), default=0)
                pts = [cr.matrix_world @ v.co for v in cr.data.vertices if v.co.x * side > far - 0.045 * s]
                if pts:
                    c = sum(pts, Vector()) / len(pts)
                    if side < 0 and 'pedal left' in part_objs:
                        # cranks are half a turn apart: mirror the left pedal through the bottom bracket
                        l = part_objs['pedal left'].location
                        c = Vector((-(l.x - cr.location.x) + cr.location.x, 2 * cr.location.y - l.y, 2 * cr.location.z - l.z))
                    part_objs[key] = marker(key, c)
        for key in ('pedal left', 'pedal right'):
            if key in part_objs:
                bpy.context.view_layer.update()
                p = part_objs[key]; mw = p.matrix_world.copy(); p.parent = cr; p.matrix_world = mw
    for key, at in anchors.items():
        marker(key, at)
    wheels = []
    for key, ms in groups.items():
        w = join(ms, key)
        # origin at the hub, so the wheel spins in place
        w.data.transform(Matrix.Translation(-hubs[key])); w.location = hubs[key]
        wheels.append(w)

    # material names the game reads: body paint, glass, tyre, lights, chrome ...
    for m in {mm for o in bpy.data.objects if o.type == 'MESH' for mm in o.data.materials if mm is not None}:
        n = m.name.lower()
        for pre, rgb in spec.get('recolor', {}).items():
            if n.startswith(pre) and m.node_tree:
                for nd in m.node_tree.nodes:
                    if nd.type == 'BSDF_PRINCIPLED':
                        nd.inputs['Base Color'].default_value = (rgb[0], rgb[1], rgb[2], 1.0)
        for pre, tag in spec.get('rename', {}).items():
            if n.startswith(pre):
                m.name = tag + ' ' + m.name
        if spec.get('paint', True) and (n == 'paint' or n.startswith('paint_') or n.startswith('paint.')):
            m.name = 'body paint ' + m.name
    bpy.context.view_layer.update()

    # pictures (liveries, decals, printed tyres) are saved as PNGs for Resources/Vehicles/Textures, and
    # the material is renamed "tex <file>" so the game can find its picture (Unity does not reliably
    # read textures embedded in a Blender FBX). Paint keeps its name: the game paints it.
    for m in {mm for o in bpy.data.objects if o.type == 'MESH' for mm in o.data.materials if mm is not None}:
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

    if not spec.get('rider'):
        clear_window_backing(s)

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
