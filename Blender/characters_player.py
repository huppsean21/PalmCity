import bpy
C='/workspace/qt/crowd/'
bpy.ops.wm.read_factory_settings(use_empty=True)

def imp(path):
    before=set(bpy.data.objects)
    bpy.ops.import_scene.fbx(filepath=path)
    return [o for o in bpy.data.objects if o not in before]

def mat(name, color):
    m=bpy.data.materials.get(name) or bpy.data.materials.new(name)
    m.diffuse_color=color
    m.use_nodes=False
    return m

def retarget_slots(obj, mapping):
    for i,slot in enumerate(obj.material_slots):
        if slot.material and slot.material.name.split('.')[0] in mapping:
            obj.material_slots[i].material = mapping[slot.material.name.split('.')[0]]

def separate(obj, matnames, newname):
    """split the faces using any of matnames out of obj into a new object"""
    bpy.ops.object.select_all(action='DESELECT')
    bpy.context.view_layer.objects.active=obj
    obj.select_set(True)
    bpy.ops.object.mode_set(mode='EDIT')
    bpy.ops.mesh.select_all(action='DESELECT')
    found=False
    for i,slot in enumerate(obj.material_slots):
        if slot.material and slot.material.name.split('.')[0] in matnames:
            obj.active_material_index=i
            bpy.ops.object.material_slot_select()
            found=True
    if not found:
        bpy.ops.object.mode_set(mode='OBJECT'); return None
    before=set(bpy.data.objects)
    bpy.ops.mesh.separate(type='SELECTED')
    bpy.ops.object.mode_set(mode='OBJECT')
    new=[o for o in bpy.data.objects if o not in before][0]
    new.name=newname; new.data.name=newname
    return new

skin=mat('Skin',(0.62,0.42,0.24,1)); hair=mat('Hair',(0.07,0.06,0.05,1))
shirt=mat('Shirt',(0.93,0.93,0.91,1)); jeans=mat('Jeans',(0.19,0.27,0.45,1)); shoe=mat('Shoe',(0.92,0.92,0.9,1)); sole=mat('Sole',(0.07,0.06,0.05,1))

base=imp(C+'umm_Casual.fbx')
arm=[o for o in base if o.type=='ARMATURE'][0]
arm.name='PlayerArmature'
objs={o.name:o for o in base if o.type=='MESH'}
body,feet,head,legs=objs['Casual_Body'],objs['Casual_Feet'],objs['Casual_Head'],objs['Casual_Legs']
body.name='Player_Body'; feet.name='Player_Feet'; head.name='Player_Head'; legs.name='Player_Legs'
retarget_slots(body,{'Purple':shirt,'Skin':skin})
retarget_slots(feet,{'Purple':shoe,'White':sole})
retarget_slots(legs,{'LightBlue':jeans,'Skin':skin})
retarget_slots(head,{'Skin':skin})
h=separate(head,['Hair'],'Hair'); retarget_slots(h,{'Hair':hair})

styles=[('umm_Beach.fbx',['Hair'],'HairAfro'),('umm_Punk.fbx',['Red','Red_Dark'],'HairMohawk'),('umm_Suit.fbx',['Hair'],'HairFlat'),('umm_Casual2.fbx',['Hair'],'HairLong'),('umm_Worker.fbx',['Moustache'],'Beard')]
for f,mats,name in styles:
    new=imp(C+f)
    hd=[o for o in new if o.type=='MESH' and o.name.endswith('_Head')][0]
    part=separate(hd,mats,name)
    for i in range(len(part.material_slots)): part.material_slots[i].material=hair
    # drop now-unused empty slots
    part.parent=arm
    for md in part.modifiers:
        if md.type=='ARMATURE': md.object=arm
    for o in new:
        if o!=part: bpy.data.objects.remove(o,do_unlink=True)

# rounder hands: the source hands are a few hundred faces and read as blocky up close, and worse once the fingers
# curl into a grip. Subdivide the faces weighted to the hand and finger bones once, smoothly (the new vertices take
# interpolated skin weights), and shade them smooth.
import bmesh
def round_hands(obj):
    names={g.index:g.name.lower() for g in obj.vertex_groups}
    keys=('hand','thumb','index','middle','ring','pinky')
    def handy(v):
        w=sum(g.weight for g in v.groups if any(k in names[g.group] for k in keys))
        return w>0.5
    bpy.ops.object.select_all(action='DESELECT')
    bpy.context.view_layer.objects.active=obj; obj.select_set(True)
    bpy.ops.object.mode_set(mode='EDIT')
    bpy.ops.mesh.select_mode(type='FACE')
    bpy.ops.mesh.select_all(action='DESELECT')
    bpy.ops.object.mode_set(mode='OBJECT')
    n=0
    for p in obj.data.polygons:
        if all(handy(obj.data.vertices[i]) for i in p.vertices): p.select=True; n+=1
    bpy.ops.object.mode_set(mode='EDIT')
    bpy.ops.mesh.subdivide(number_cuts=1, smoothness=1.0)
    bpy.ops.mesh.faces_shade_smooth()
    bpy.ops.object.mode_set(mode='OBJECT')
    print('HANDS subdivided', n, 'faces; body now', len(obj.data.vertices), 'verts')
for o in [x for x in bpy.data.objects if x.type=='MESH']:
    # the parts are exported with every face's corners split apart; weld them so smoothing can cross the edges
    bpy.ops.object.select_all(action='DESELECT'); bpy.context.view_layer.objects.active=o; o.select_set(True)
    bpy.ops.object.mode_set(mode='EDIT'); bpy.ops.mesh.select_all(action='SELECT')
    bpy.ops.mesh.remove_doubles(threshold=0.0001); bpy.ops.mesh.mark_sharp(clear=True)
    bpy.ops.object.mode_set(mode='OBJECT')
    print('WELD', o.name, len(o.data.vertices))
round_hands(body)
# the source meshes carry flat custom normals (every face its own), which is what makes them look faceted: drop them
# and shade smooth, so normals are worked out from the shape (Unity recalculates with a 70 degree crease too)
for o in [x for x in bpy.data.objects if x.type=='MESH']:
    bpy.ops.object.select_all(action='DESELECT'); bpy.context.view_layer.objects.active=o; o.select_set(True)
    if o.data.has_custom_normals: bpy.ops.mesh.customdata_custom_splitnormals_clear()
    for p in o.data.polygons: p.use_smooth=True
# clean unused slots
for o in bpy.data.objects:
    if o.type=='MESH':
        bpy.context.view_layer.objects.active=o
        bpy.ops.object.select_all(action='DESELECT'); o.select_set(True)
        bpy.ops.object.material_slot_remove_unused()
for o in bpy.data.objects:
    print('PART',o.type,o.name,[s.material.name for s in o.material_slots] if o.type=='MESH' else '', o.parent.name if o.parent else '')
bpy.ops.object.select_all(action='SELECT')
bpy.ops.export_scene.fbx(filepath='/workspace/qt/out/Player.fbx', use_selection=True, add_leaf_bones=False, bake_anim=False, mesh_smooth_type='FACE', apply_scale_options='FBX_SCALE_UNITS')
