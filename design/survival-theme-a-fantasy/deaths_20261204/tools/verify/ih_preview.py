"""ih_preview.py RIG ANIM OUT: put an armature-only (Mixamo layout) clip onto the Ironhowl mesh rig, for preview only.
Copies each bone's WORLD matrix per frame (not the fcurves), so differing rest orientations between the two FBX
imports cannot distort the preview."""
import bpy, sys
rig, anim, out = sys.argv[-3:]
bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.import_scene.fbx(filepath=rig)
arm = [o for o in bpy.data.objects if o.type == 'ARMATURE'][0]
for a in list(bpy.data.actions): bpy.data.actions.remove(a)
before = set(bpy.data.objects)
bpy.ops.import_scene.fbx(filepath=anim)
new = [o for o in bpy.data.objects if o not in before]
src = [o for o in new if o.type == 'ARMATURE'][0]
act = src.animation_data.action
f0, f1 = [int(round(x)) for x in act.frame_range]
sc = bpy.context.scene
order = [b.name for b in arm.pose.bones]  # parents first
names = [n for n in order if n in src.pose.bones]
frames = {}
for f in range(f0, f1 + 1):
    sc.frame_set(f)
    frames[f] = {n: src.matrix_world @ src.pose.bones[n].matrix for n in names}
for o in new: bpy.data.objects.remove(o, do_unlink=True)
arm.animation_data_create()
arm.animation_data.action = bpy.data.actions.new('dying')
Winv = arm.matrix_world.inverted()
for f in range(f0, f1 + 1):
    sc.frame_set(f)
    for n in names:
        pb = arm.pose.bones[n]
        pb.matrix = Winv @ frames[f][n]
        bpy.context.view_layer.update()
    for n in names:
        pb = arm.pose.bones[n]
        pb.rotation_mode = 'QUATERNION'
        pb.keyframe_insert('location', frame=f - f0); pb.keyframe_insert('rotation_quaternion', frame=f - f0)
sc.frame_start, sc.frame_end = 0, f1 - f0
bpy.ops.export_scene.fbx(filepath=out, bake_anim=True, add_leaf_bones=False, bake_anim_use_all_actions=False, bake_anim_use_nla_strips=False)
print('PREVIEW', out, f0, f1)
