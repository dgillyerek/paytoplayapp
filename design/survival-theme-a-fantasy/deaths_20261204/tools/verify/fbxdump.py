"""blender -b --python fbxdump.py -- FBX OUT.npz : per-frame world matrices of every bone, mesh-vertex stats."""
import bpy, sys, numpy as np, json
a = sys.argv[sys.argv.index('--') + 1:]
src, out = a[0], a[1]
bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.import_scene.fbx(filepath=src)
arm = [o for o in bpy.data.objects if o.type == 'ARMATURE'][0]
meshes = [o for o in bpy.data.objects if o.type == 'MESH']
props = ('sword', 'shield', 'spear', 'bow', 'staff', 'weapon', 'arrow', 'quiver', 'orb', 'cape', 'wing')
body = [o for o in meshes if not any(p in o.name.lower() for p in props)] or meshes
act = arm.animation_data.action
f0, f1 = [int(round(x)) for x in act.frame_range]
sc = bpy.context.scene
names = [b.name for b in arm.pose.bones]
parents = [b.parent.name if b.parent else '' for b in arm.pose.bones]
M = np.zeros((f1 - f0 + 1, len(names), 4, 4), np.float32)
import re
PW = ('sword', 'shield', 'spear', 'bow', 'staff', 'weapon', 'arrow', 'quiver', 'orb', 'cape', 'ico', 'effect', 'trail')
def ubody(nm):
    return not any(w and any(w.lower().startswith(p) for p in PW) for w in re.split('[^A-Za-z]+', nm))
ubodies = [o for o in meshes if ubody(o.name)] or meshes
minz = []; vs = []; uminz = []
for i, f in enumerate(range(f0, f1 + 1)):
    sc.frame_set(f)
    W = np.array(arm.matrix_world)
    for j, b in enumerate(arm.pose.bones):
        M[i, j] = W @ np.array(b.matrix)
    dg = bpy.context.evaluated_depsgraph_get()
    allv = []; uz = []
    for o in meshes:
        ev = o.evaluated_get(dg); me = ev.to_mesh()
        co = np.empty(len(me.vertices) * 3, np.float32); me.vertices.foreach_get('co', co)
        Mn = np.array(ev.matrix_world); w = co.reshape(-1, 3) @ Mn[:3, :3].T + Mn[:3, 3]
        if o in body: allv.append(w)
        if o in ubodies: uz.append(float(w[:, 2].min()))
        ev.to_mesh_clear()
    uminz.append(min(uz))
    w = np.concatenate(allv)
    minz.append(float(w[:, 2].min()))
    vs.append(w[::max(1, len(w) // 4000)])
np.savez_compressed(out, M=M, names=np.array(names), parents=np.array(parents), minz=np.array(minz), uminz=np.array(uminz),
                    verts=np.array(vs), f0=f0, f1=f1, takes=np.array([x.name for x in bpy.data.actions]),
                    meshes=np.array([o.name for o in meshes]), body=np.array([o.name for o in body]))
print('DUMP', src, 'frames', f0, f1, 'bones', len(names), 'meshes', [o.name for o in meshes])
