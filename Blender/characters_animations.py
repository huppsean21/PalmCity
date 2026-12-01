import bpy
bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.import_scene.fbx(filepath='/workspace/qt/ual/Universal Animation Library[Standard]/Unity/UAL1_Standard.fbx')
first=set(bpy.data.objects)
# Universal Animation Library 2 (free part, CC0): the melee hook, a knockback and getting up off the ground
bpy.ops.import_scene.fbx(filepath='/workspace/qt/ual2/Universal Animation Library 2[Standard]/Unity/UAL2_Standard.fbx')
for o in list(bpy.data.objects):
    if o not in first: bpy.data.objects.remove(o,do_unlink=True)
keep={'Idle_Loop':'Idle','Walk_Loop':'Walk','Jog_Fwd_Loop':'Run','Sprint_Loop':'Sprint','Jump_Start':'JumpStart','Jump_Loop':'JumpLoop','Jump_Land':'JumpLand',
 'Driving_Loop':'Driving','Pistol_Idle_Loop':'PistolIdle','Pistol_Aim_Neutral':'Aim','Pistol_Shoot':'Shoot','Death01':'Death','Punch_Jab':'Punch','Punch_Cross':'PunchCross',
 'Hit_Chest':'Hit','Interact':'Interact','Idle_Talking_Loop':'Talk','Walk_Formal_Loop':'WalkFormal',
 'Melee_Hook':'Hook','Melee_Hook_Rec':'HookRec','Hit_Knockback':'Knockdown','LayToIdle':'GetUp','Hit_Head':'HitHead',
 'Swim_Fwd_Loop':'Swim','Swim_Idle_Loop':'SwimIdle','ClimbUp_1m':'ClimbOut','Crouch_Idle_Loop':'CrouchIdle','Crouch_Fwd_Loop':'CrouchWalk'}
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
# the front crawl (San Andreas's sprint swim): the breaststroke with the right arm and leg half a stroke behind the left,
# so the arms alternate and the legs kick in turn, played faster by the game
src=bpy.data.actions['Swim']
crawl=src.copy(); crawl.name='SwimCrawl'; crawl.use_fake_user=True
f0,f1=[int(round(v)) for v in src.frame_range]
n=f1-f0
for fc in crawl.fcurves:
    if not any(('"%s"'%b) in fc.data_path for b in ('clavicle_r','upperarm_r','lowerarm_r','hand_r','thigh_r','calf_r','foot_r','ball_r')): continue
    vals=[fc.evaluate(f0+((i+n//2)%n)) for i in range(n+1)]
    fc.keyframe_points.clear()
    for i,v in enumerate(vals): fc.keyframe_points.insert(f0+i,v,options={'FAST'})
    fc.update()
print('BONES',len(arm.data.bones),[b.name for b in arm.data.bones])
print('ACTIONS',sorted(a.name for a in bpy.data.actions))
bpy.ops.object.select_all(action='SELECT')
bpy.ops.export_scene.fbx(filepath='/workspace/qt/out/HumanAnims.fbx', use_selection=True, add_leaf_bones=False, bake_anim=True, bake_anim_use_all_actions=True,
  bake_anim_use_nla_strips=False, bake_anim_force_startend_keying=True, bake_anim_simplify_factor=0.0, object_types={'ARMATURE'}, apply_scale_options='FBX_SCALE_UNITS')
