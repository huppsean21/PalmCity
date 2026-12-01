import bpy
bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.import_scene.fbx(filepath='/workspace/qt/ual/Universal Animation Library[Standard]/Unity/UAL1_Standard.fbx')
keep={'Idle_Loop':'Idle','Walk_Loop':'Walk','Jog_Fwd_Loop':'Run','Sprint_Loop':'Sprint','Jump_Start':'JumpStart','Jump_Loop':'JumpLoop','Jump_Land':'JumpLand',
 'Driving_Loop':'Driving','Pistol_Idle_Loop':'PistolIdle','Pistol_Aim_Neutral':'Aim','Pistol_Shoot':'Shoot','Death01':'Death','Punch_Jab':'Punch','Punch_Cross':'PunchCross',
 'Hit_Chest':'Hit','Interact':'Interact','Idle_Talking_Loop':'Talk','Walk_Formal_Loop':'WalkFormal'}
arm=[o for o in bpy.data.objects if o.type=='ARMATURE'][0]
for o in list(bpy.data.objects):
    if o.type!='ARMATURE': bpy.data.objects.remove(o,do_unlink=True)
for a in list(bpy.data.actions):
    short=a.name.split('|')[-1]
    if short in keep:
        a.name=keep[short]; a.use_fake_user=True
    else:
        bpy.data.actions.remove(a)
arm.animation_data_create(); arm.animation_data.action=bpy.data.actions['Idle']
for t in list(arm.animation_data.nla_tracks): arm.animation_data.nla_tracks.remove(t)
arm.name='Armature'
bpy.context.view_layer.objects.active=arm
bpy.ops.object.mode_set(mode='EDIT')
for b in list(arm.data.edit_bones):
    if b.name.split('_')[0] in ('index','middle','ring','pinky','thumb'): arm.data.edit_bones.remove(b)
bpy.ops.object.mode_set(mode='OBJECT')
for a in bpy.data.actions:
    for fc in list(a.fcurves):
        if any(('"%s'%p) in fc.data_path for p in ('index','middle','ring','pinky','thumb')): a.fcurves.remove(fc)
print('BONES',len(arm.data.bones),[b.name for b in arm.data.bones])
print('ACTIONS',sorted(a.name for a in bpy.data.actions))
bpy.ops.object.select_all(action='SELECT')
bpy.ops.export_scene.fbx(filepath='/workspace/qt/out/HumanAnims.fbx', use_selection=True, add_leaf_bones=False, bake_anim=True, bake_anim_use_all_actions=True,
  bake_anim_use_nla_strips=False, bake_anim_force_startend_keying=True, bake_anim_simplify_factor=3.0, object_types={'ARMATURE'}, apply_scale_options='FBX_SCALE_UNITS')
