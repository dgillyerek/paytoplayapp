"""limitcheck.py FBX OUT.json [KINDHINT]: every frame, every limited joint vs gen/limits.py; plus rotation spikes.
Violation: a joint component more than limits.TOL deg past its limit.
Spike: a bone's local rotation step in one frame > SPIKE_ABS deg, or > SPIKE_REL deg and more than 3x the larger of its
neighbouring steps (an isolated jolt, not a fast but continuous swing)."""
import bpy, sys, json, math, os
sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', 'gen'))
import limits
SPIKE_ABS, SPIKE_REL = 40.0, 20.0
args = sys.argv[sys.argv.index('--') + 1:]
src, out = args[0], args[1]
hint = args[2] if len(args) > 2 else src
bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.import_scene.fbx(filepath=src)
arm = [o for o in bpy.data.objects if o.type == 'ARMATURE'][0]
kind, who = limits.kind_for(hint)
joints = limits.build(arm, kind, who)
act = arm.animation_data.action
f0, f1 = [int(round(x)) for x in act.frame_range]
sc = bpy.context.scene
viol = []
Q = {}
for f in range(f0, f1 + 1):
    sc.frame_set(f)
    for j in joints:
        q = limits.rel_q(arm, j)
        for comp, v, lo, hi in j.measure(q):
            over = max(lo - v, v - hi)
            if over > limits.TOL:
                viol.append(dict(bone=j.name, frame=f - f0, comp=comp, value=round(v, 1), lo=round(lo, 1), hi=round(hi, 1), over=round(over, 1)))
    for pb in arm.pose.bones:
        if pb.name.endswith('_End') or pb.name.endswith('4') and 'Hand' in pb.name:
            continue
        Q.setdefault(pb.name, []).append(pb.matrix_basis.to_quaternion())
roots = {pb.name for pb in arm.pose.bones if pb.parent is None}
spikes = []
for n, qs in Q.items():
    if n in roots:
        continue
    st = [math.degrees(qs[i].rotation_difference(qs[i + 1]).angle) for i in range(len(qs) - 1)]
    st = [min(s, 360 - s) for s in st]
    for i, s in enumerate(st):
        nb = max(st[i - 1] if i > 0 else 0.0, st[i + 1] if i + 1 < len(st) else 0.0)
        if s > SPIKE_ABS or (s > SPIKE_REL and s > 3 * nb):
            spikes.append(dict(bone=n, frame=i + 1, step=round(s, 1), neighbours=round(nb, 1)))
worst = {}
for v in viol:
    k = (v['bone'], v['comp'])
    if k not in worst or v['over'] > worst[k]['over']:
        worst[k] = v
res = dict(clip=os.path.basename(src), kind=kind, joints=len(joints), frames=f1 - f0 + 1, violations=len(viol),
           violating_joints=len(worst), worst=sorted(worst.values(), key=lambda v: -v['over']), spikes=spikes,
           max_step=round(max((max([0] + [min(a, 360 - a) for a in (math.degrees(qs[i].rotation_difference(qs[i+1]).angle) for i in range(len(qs)-1))])
                                for n, qs in Q.items() if n not in roots), default=0), 1))
json.dump(res, open(out, 'w'), indent=1)
print('LIMITCHECK', res['clip'], kind, 'joints', len(joints), 'violations', len(viol), 'in', len(worst), 'joint-comps', 'spikes', len(spikes))
