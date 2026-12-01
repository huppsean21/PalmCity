import bpy, sys, os
C='/workspace/qt/crowd/'; OUT='/workspace/qt/out/crowd/'; os.makedirs(OUT, exist_ok=True)
# the crowd and police models (Quaternius Ultimate Modular Men/Women), cleaned the same way as the player:
# welded corners, smooth normals and subdivided hands, so they are not faceted and blocky up close
JOBS=[('umm_Beach','Man_Beach'),('umm_Casual2','Man_Casual2'),('umm_Punk','Man_Punk'),('umm_Suit','Man_Suit'),('umm_Worker','Man_Worker'),
      ('umw_Casual','Woman_Casual'),('umw_Formal','Woman_Formal'),('umw_Punk','Woman_Punk'),('umw_Suit','Woman_Suit'),('umw_Worker','Woman_Worker'),('umm_Swat','Officer')]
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

for src,name in JOBS:
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.ops.import_scene.fbx(filepath=C+src+'.fbx')
    meshes=[o for o in bpy.data.objects if o.type=='MESH']
    for o in meshes:
        bpy.ops.object.select_all(action='DESELECT'); bpy.context.view_layer.objects.active=o; o.select_set(True)
        bpy.ops.object.mode_set(mode='EDIT'); bpy.ops.mesh.select_all(action='SELECT')
        bpy.ops.mesh.remove_doubles(threshold=0.0001); bpy.ops.mesh.mark_sharp(clear=True)
        bpy.ops.object.mode_set(mode='OBJECT')
    for o in meshes:
        if o.name.endswith('_Body'): round_hands(o)
    for o in meshes:
        bpy.ops.object.select_all(action='DESELECT'); bpy.context.view_layer.objects.active=o; o.select_set(True)
        if o.data.has_custom_normals: bpy.ops.mesh.customdata_custom_splitnormals_clear()
        for p in o.data.polygons: p.use_smooth=True
    bpy.ops.object.select_all(action='SELECT')
    bpy.ops.export_scene.fbx(filepath=OUT+name+'.fbx', use_selection=True, add_leaf_bones=False, bake_anim=False, mesh_smooth_type='FACE', apply_scale_options='FBX_SCALE_UNITS')
    print('CROWD', name, [o.name for o in meshes])
