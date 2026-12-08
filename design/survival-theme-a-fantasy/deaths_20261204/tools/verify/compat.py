"""compat.py BEFORE AFTER: same bones (names+parents), meshes, takes and frame range?"""
import bpy, sys, json
def info(p):
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.ops.import_scene.fbx(filepath=p)
    arms=[o for o in bpy.data.objects if o.type=='ARMATURE']
    bones=sorted((b.name, b.parent.name if b.parent else '') for a in arms for b in a.data.bones)
    meshes=sorted(o.name for o in bpy.data.objects if o.type=='MESH')
    takes=sorted((a.name, tuple(int(round(x)) for x in a.frame_range)) for a in bpy.data.actions)
    nv=sorted(len(o.data.vertices) for o in bpy.data.objects if o.type=='MESH')
    return dict(bones=bones, meshes=meshes, takes=takes, nverts=nv)
b, a = sys.argv[-2:]
I, J = info(b), info(a)
res = {k: I[k] == J[k] for k in I}
print('COMPAT', a.split('/')[-1], json.dumps(res), '' if all(res.values()) else json.dumps({k: (I[k], J[k]) for k in I if I[k] != J[k]})[:600])
