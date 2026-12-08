"""blender -b --python render_clip.py -- FBX OUTDIR TAG [size] [views]
Renders every frame of the FBX's take from several views (Workbench, Blender - not Unity) to OUTDIR/TAG_<view>_####.png.
Camera framing is fixed per clip (computed over all frames) so motion, drift and floor contact read honestly."""
import bpy, sys, os, math, numpy as np
from mathutils import Vector
a = sys.argv[sys.argv.index('--') + 1:]
src, outdir, tag = a[0], a[1], a[2]
size = int(a[3]) if len(a) > 3 else 360
views = a[4].split(',') if len(a) > 4 else ['side', 'front', 'q']
only = [int(x) for x in a[5].split(',')] if len(a) > 5 else None
bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.import_scene.fbx(filepath=src)
arm = [o for o in bpy.data.objects if o.type == 'ARMATURE'][0]
meshes = [o for o in bpy.data.objects if o.type == 'MESH']
act = arm.animation_data.action
f0, f1 = [int(round(x)) for x in act.frame_range]
sc = bpy.context.scene
sc.render.fps = 30
sc.render.engine = 'BLENDER_WORKBENCH'
sc.display.shading.light = 'STUDIO'
sc.display.shading.color_type = 'MATERIAL'
sc.display.shading.show_shadows = True
sc.display.shading.show_cavity = True
sc.render.resolution_x = size; sc.render.resolution_y = size
# bounds over the clip
lo = np.array([1e9] * 3); hi = -lo.copy()
for f in range(f0, f1 + 1, 3):
    sc.frame_set(f)
    dg = bpy.context.evaluated_depsgraph_get()
    for o in meshes:
        ev = o.evaluated_get(dg); me = ev.to_mesh()
        co = np.empty(len(me.vertices) * 3, np.float32); me.vertices.foreach_get('co', co)
        Mn = np.array(ev.matrix_world); w = co.reshape(-1, 3) @ Mn[:3, :3].T + Mn[:3, 3]
        lo = np.minimum(lo, w.min(0)); hi = np.maximum(hi, w.max(0)); ev.to_mesh_clear()
ext = float(max(hi - lo)); c = Vector(((lo + hi) / 2).tolist()); c.z = max(c.z, ext * 0.3)
# floor with a grid texture so sliding reads
bpy.ops.mesh.primitive_plane_add(size=ext * 6, location=(c.x, c.y, 0))
floor = bpy.context.active_object
mat = bpy.data.materials.new('floor'); mat.diffuse_color = (0.42, 0.46, 0.42, 1); floor.data.materials.append(mat)
step = ext / 8
for i in range(-24, 25):
    for axis in (0, 1):
        bpy.ops.mesh.primitive_cube_add(size=1)
        ln = bpy.context.active_object
        ln.scale = (ext * 6, step * 0.03, 0.0005) if axis == 0 else (step * 0.03, ext * 6, 0.0005)
        ln.location = (c.x, c.y + i * step, 0.0003) if axis == 0 else (c.x + i * step, c.y, 0.0003)
        m2 = bpy.data.materials.get('grid') or bpy.data.materials.new('grid'); m2.diffuse_color = (0.3, 0.33, 0.3, 1)
        ln.data.materials.append(m2)
cam_data = bpy.data.cameras.new('cam'); cam_data.type = 'ORTHO'; cam_data.ortho_scale = ext * 1.25
cam = bpy.data.objects.new('cam', cam_data); sc.collection.objects.link(cam); sc.camera = cam
F = Vector((0, -1, 0)); L = Vector((1, 0, 0))
dirs = {'side': -L, 'front': F, 'q': (F - L).normalized(), 'back': -F, 'lside': L}
for v in views:
    d = dirs[v]
    cam.location = c + d * ext * 4 + Vector((0, 0, ext * 0.9))
    cam.rotation_euler = (c - cam.location).normalized().to_track_quat('-Z', 'Y').to_euler()
    for f in range(f0, f1 + 1):
        if only is not None and (f - f0) not in only:
            continue
        sc.frame_set(f)
        sc.render.filepath = os.path.join(outdir, f'{tag}_{v}_{f - f0:04d}.png')
        bpy.ops.render.render(write_still=True)
print('RENDERED', tag, f0, f1, views)
