"""Hand-keyed battle deaths for the Design Blender rigs (2026-12-04).

A death is a list of key poses in the character's own body frame. Every frame is solved here (not left to Blender's
curve interpolation): the key parameters are eased between keys, the root, spine and limb rotations are applied about
each bone's head in world space, legs and arms can be held on world targets by two-bone IK (so a planted foot never
slides), and parts can lag behind the body (overlap: a head or an arm that follows a beat late). After the pose pass a
ground pass keeps the mesh out of the floor and, where a key says the body is down, its lowest point on the floor.

Body frame axes: F forward, L the character's left, U up (measured on the rig). Lengths are in units of the hips height
at rest (H), so one spec reads the same on a 1.0 m and a 2.2 m rig.
"""
import math
import os
import sys

import bpy
import numpy as np
from mathutils import Matrix, Quaternion, Vector

P = 'mixamorig:'


def log(*a):
    print('DEATH', *a)
    sys.stdout.flush()


# ----------------------------------------------------------------------------------------------------------------- load
class Rig:
    def __init__(self, rig_fbx, stance_fbx=None, stance_frame=None, prefix=P, bones=None, roots=None, href=None):
        bpy.ops.wm.read_factory_settings(use_empty=True)
        sc = bpy.context.scene
        sc.render.fps = 30
        self.prefix = prefix
        self.names = bones or {}
        before = set(bpy.data.objects)
        bpy.ops.import_scene.fbx(filepath=stance_fbx or rig_fbx)
        new = [o for o in bpy.data.objects if o not in before]
        self.arm = [o for o in new if o.type == 'ARMATURE'][0]
        self.meshes = [o for o in new if o.type == 'MESH']
        # Ground on the body only, as the battle does (LockedBattleGrounding): swords, staffs, capes never plant it.
        props = ('sword', 'shield', 'spear', 'bow', 'staff', 'weapon', 'arrow', 'quiver', 'orb', 'cape', 'wing')
        self.body = [o for o in self.meshes if not any(p in o.name.lower() for p in props)] or self.meshes
        act = self.arm.animation_data.action if self.arm.animation_data else None
        if act is not None:
            f = stance_frame if stance_frame is not None else int(act.frame_range[0])
            sc.frame_set(f)
        self.upd()
        self.stance_action = act
        # Freeze the stance into the pose basis, then drop the action so we can key our own.
        base = {b.name: b.matrix_basis.copy() for b in self.arm.pose.bones}
        if self.arm.animation_data:
            self.arm.animation_data.action = None
        for b in self.arm.pose.bones:
            b.rotation_mode = 'QUATERNION'
            b.matrix_basis = base[b.name]
        self.upd()
        self.base = base
        self.order = [b.name for b in self.arm.pose.bones]
        W = self.arm.matrix_world
        self.W = W.copy()
        self.Winv = W.inverted()
        # Every root bone moves with the body (Vespera's legs are roots of their own beside her spine).
        self.roots = roots or ['Hips']
        self.hips0 = self.world_head(self.roots[0])
        # Size unit: the hips height, or (creatures, whose root sits on the ground) a named body bone's height.
        self.H = (self.world_head(href) if href else self.hips0).z - self.ground_z_stance()
        # Every Design rig is exported facing -Y (FBX forward -Z), its left on +X.
        self.U = Vector((0, 0, 1))
        self.F = Vector((0, -1, 0))
        self.L = Vector((1, 0, 0))
        log('rig', os.path.basename(rig_fbx), 'H', round(self.H, 3), 'F', tuple(round(v, 2) for v in self.F), 'L', tuple(round(v, 2) for v in self.L))
        self.rest_dirs = {n: self.bone_dir(n) for n in self.order}
        self.feet0 = {}
        for s, n in (('L', 'Left'), ('R', 'Right')):
            if self.has(n + 'Foot') and self.has(n + 'Leg') and self.has(n + 'UpLeg'):
                self.feet0[s] = self.world_head(n + 'Foot')

    def bn(self, short):
        return self.prefix + self.names.get(short, short)

    def has(self, short):
        return self.bn(short) in self.arm.pose.bones

    def pb(self, short):
        return self.arm.pose.bones[self.bn(short)]

    def upd(self):
        bpy.context.view_layer.update()

    def world_head(self, short):
        return self.arm.matrix_world @ self.pb(short).head

    def bone_dir(self, name):
        b = self.arm.pose.bones[name]
        return (self.arm.matrix_world.to_3x3() @ (b.tail - b.head)).normalized()

    def ground_z_stance(self):
        zs = self.mesh_z()
        return min(zs) if zs else 0.0

    def mesh_z(self):
        dg = bpy.context.evaluated_depsgraph_get()
        zs = []
        for o in self.body:
            ev = o.evaluated_get(dg)
            me = ev.to_mesh()
            M = ev.matrix_world
            co = np.empty(len(me.vertices) * 3, dtype=np.float32)
            me.vertices.foreach_get('co', co)
            co = co.reshape(-1, 3)
            if len(co):
                Mn = np.array(M)
                w = co @ Mn[:3, :3].T + Mn[:3, 3]
                zs.append(float(w[:, 2].min()))
            ev.to_mesh_clear()
        return zs

    def mesh_min_z(self):
        zs = self.mesh_z()
        return min(zs) if zs else 0.0

    # ---------------------------------------------------------------------------------------------------- pose ops
    def reset(self):
        for b in self.arm.pose.bones:
            b.matrix_basis = self.base[b.name]
        self.upd()

    def _set_world(self, name, Mw):
        b = self.arm.pose.bones[name]
        b.matrix = self.Winv @ Mw
        self.upd()

    def _get_world(self, name):
        return self.W @ self.arm.pose.bones[name].matrix

    def rotw(self, short, axis, deg, pivot=None):
        if not self.has(short) or abs(deg) < 1e-6:
            return
        name = self.bn(short)
        M = self._get_world(name)
        h = pivot if pivot is not None else M.translation.copy()
        R = Matrix.Translation(h) @ Matrix.Rotation(math.radians(deg), 4, Vector(axis).normalized()) @ Matrix.Translation(-h)
        self._set_world(name, R @ M)

    def root_rot(self, axis, deg, pivot):
        for r in self.roots:
            self.rotw(r, axis, deg, pivot=pivot)

    def root_move(self, d):
        for r in self.roots:
            self.movew(r, d)

    def movew(self, short, d):
        name = self.bn(short)
        M = self._get_world(name)
        M.translation = M.translation + Vector(d)
        self._set_world(name, M)

    def aimw(self, short, d):
        if not self.has(short):
            return
        name = self.bn(short)
        M = self._get_world(name)
        b = self.arm.pose.bones[name]
        cur = (self.W.to_3x3() @ (b.tail - b.head)).normalized()
        q = cur.rotation_difference(Vector(d).normalized())
        h = M.translation.copy()
        self._set_world(name, Matrix.Translation(h) @ q.to_matrix().to_4x4() @ Matrix.Translation(-h) @ M)

    def ik2(self, upper, lower, end, target, pole):
        """Two-bone IK: upper/lower/end short names, world target for the end bone's head, world pole direction."""
        A = self.world_head(upper)
        Bh = self.world_head(lower)
        Eh = self.world_head(end)
        a = (Bh - A).length
        b = (Eh - Bh).length
        d = Vector(target) - A
        dl = min(d.length, (a + b) * 0.9995)
        dl = max(dl, abs(a - b) * 1.001 + 1e-4)
        u = d.normalized()
        v = Vector(pole) - Vector(pole).dot(u) * u
        if v.length < 1e-6:
            v = u.orthogonal()
        v.normalize()
        ca = (a * a + dl * dl - b * b) / (2 * a * dl)
        ca = max(-1.0, min(1.0, ca))
        sa = math.sqrt(1 - ca * ca)
        E = A + a * (ca * u + sa * v)
        self.aimw(upper, E - A)
        self.aimw(lower, (A + u * dl) - E)


# ------------------------------------------------------------------------------------------------------- keys / ease
def ease(kind, u):
    u = max(0.0, min(1.0, u))
    if kind == 'lin':
        return u
    if kind == 'in':  # gravity: starts slow, lands fast
        return u * u
    if kind == 'in3':
        return u * u * u
    if kind == 'out':
        return 1 - (1 - u) * (1 - u)
    if kind == 'out3':
        return 1 - (1 - u) ** 3
    if kind == 'hold':
        return 0.0
    return u * u * (3 - 2 * u)  # 'io'


def K(f, ease='io', **kw):
    d = dict(f=f, ease=ease)
    d.update(kw)
    return d


def _lerp(a, b, w):
    return a + (b - a) * w


def _vlerp(a, b, w):
    return tuple(_lerp(x, y, w) for x, y in zip(a, b))


class Death:
    """keys: K(frame, ease, root=(dF,dL,dU) in H, tilt=[(axis,deg)...] body axes about hips, rot={(bone,axis):deg},
    aim={bone:(f,l,u) body-frame dir}, legs={'L':(f,l,u) in H relative to that foot at rest, or None for FK},
    arms={'L':(target (f,l,u) H rel. hips, pole)}, down=True (lowest point on the floor)).
    lag: {bone_short: frames}: that bone's rot/aim follow the body this many frames late."""

    def __init__(self, rig, name, keys, lag=None, knee_pole=None, physics=True, alive=(20.0, 0.5), dead=(7.0, 0.42),
                 gravity=1.0, limp_frames=8, skip=(), max_lag=(35.0, 40.0)):
        self.r = rig
        self.name = name
        self.keys = sorted(keys, key=lambda k: k['f'])
        self.lag = lag or {}
        self.knee_pole = knee_pole or (1.0, 0.0, 0.0)  # body frame: knees bend forward
        # Limp-body pass (see _simulate): (natural frequency rad/s, damping ratio) while standing and once down.
        self.physics = physics
        self.alive = alive
        self.dead = dead
        self.gravity = gravity
        self.limp_frames = limp_frames
        self.skip = set(skip)
        self.max_lag = max_lag
        self._ik = set()

    def axis(self, a, Rroot):
        r = self.r
        if isinstance(a, str):
            v = {'F': r.F, 'L': r.L, 'U': r.U, 'B': -r.F, 'R': -r.L, 'D': -r.U}[a]
        else:
            v = r.F * a[0] + r.L * a[1] + r.U * a[2]
        return (Rroot @ v).normalized()

    def bvec(self, t):
        r = self.r
        return r.F * t[0] + r.L * t[1] + r.U * t[2]

    def params_at(self, f):
        ks = self.keys
        if f <= ks[0]['f']:
            return ks[0], ks[0], 0.0
        for a, b in zip(ks, ks[1:]):
            if a['f'] <= f <= b['f']:
                u = (f - a['f']) / max(1e-6, (b['f'] - a['f']))
                return a, b, ease(b.get('ease', 'io'), u)
        return ks[-1], ks[-1], 0.0

    def mix(self, a, b, w, field, default):
        va = a.get(field, default)
        vb = b.get(field, default)
        return va, vb

    def pose(self, f):
        r = self.r
        r.reset()
        self._ik = set()
        a, b, w = self.params_at(f)
        # root: tilt about the hips head, then translate (body axes of the start pose)
        tilt_a = a.get('tilt', [])
        tilt_b = b.get('tilt', [])
        Rroot = Matrix.Identity(3)
        h0 = r.world_head(r.roots[0])
        tilts = {}
        for ax, deg in tilt_a:
            tilts[ax] = tilts.get(ax, [0, 0])
            tilts[ax][0] += deg
        for ax, deg in tilt_b:
            tilts[ax] = tilts.get(ax, [0, 0])
            tilts[ax][1] += deg
        # tilt order: keys list order of the later key, then any others
        order = [t[0] for t in tilt_b] + [t[0] for t in tilt_a if t[0] not in [x[0] for x in tilt_b]]
        for ax in order:
            da, db = tilts[ax]
            deg = _lerp(da, db, w)
            axv = self.axis(ax, Matrix.Identity(3))
            r.root_rot(axv, deg, h0)
            Rroot = Matrix.Rotation(math.radians(deg), 3, axv) @ Rroot
        ra = a.get('root', (0, 0, 0))
        rb = b.get('root', (0, 0, 0))
        root = _vlerp(ra, rb, w)
        r.root_move(self.bvec(root) * r.H)
        self._Rroot = Rroot
        # spine / limb world-axis rotations (body axes turned with the root), each part on its own lagged clock
        rot_keys = set(a.get('rot', {}).keys()) | set(b.get('rot', {}).keys())
        for bone in self._chain_order(rot_keys):
            for (bn, ax) in [k for k in rot_keys if k[0] == bone]:
                fa, fb, fw = self._lagged(bn, f)
                deg = _lerp(fa.get('rot', {}).get((bn, ax), 0.0), fb.get('rot', {}).get((bn, ax), 0.0), fw)
                r.rotw(bn, self.axis(ax, self._root_at(f, bn)), deg)
        # aims (body-frame directions turned with the root)
        aim_keys = set(a.get('aim', {}).keys()) | set(b.get('aim', {}).keys())
        for bone in self._chain_order(aim_keys):
            fa, fb, fw = self._lagged(bone, f)
            Rb = self._root_at(f, bone)
            da = fa.get('aim', {}).get(bone)
            db = fb.get('aim', {}).get(bone)
            cur = self._body_dir_now(bone, Rb)
            va = Vector(da) if da else cur
            vb = Vector(db) if db else cur
            v = va.lerp(vb, fw)
            if v.length < 1e-6:
                continue
            r.aimw(bone, Rb @ (r.F * v.x + r.L * v.y + r.U * v.z))
        # legs on world targets (IK)
        la = a.get('legs', {})
        lb = b.get('legs', {})
        for s, n in (('L', 'Left'), ('R', 'Right')):
            if s not in r.feet0:
                continue
            ta = la.get(s)
            tb = lb.get(s)
            if ta is None and tb is None:
                continue
            # A side with no target is free (FK: wherever the aimed leg puts the foot); blending IK into FK eases the
            # planted foot over to that free place instead of dragging a straight leg behind a falling body.
            free = r.world_head(n + 'Foot')
            Ta = r.feet0[s] + self.bvec(ta) * r.H if ta is not None else free
            Tb = r.feet0[s] + self.bvec(tb) * r.H if tb is not None else free
            T = Ta.lerp(Tb, w)
            pole = Rroot @ self.bvec(self.knee_pole)
            r.ik2(n + 'UpLeg', n + 'Leg', n + 'Foot', T, pole)
            if tb is not None:  # a foot being planted stays on its target; one let go is free for the limp pass
                self._ik |= {r.bn(n + 'UpLeg'), r.bn(n + 'Leg'), r.bn(n + 'Foot')}
            fd = a.get('footdir', {}).get(s) or b.get('footdir', {}).get(s)
            if fd:
                r.aimw(n + 'Foot', self.bvec(fd))
            else:
                # keep the foot's rest direction (flat on the floor)
                r.aimw(n + 'Foot', r.rest_dirs[r.bn(n + 'Foot')])
        # arms on targets relative to the hips (IK)
        aa = a.get('arms', {})
        ab = b.get('arms', {})
        for s, n in (('L', 'Left'), ('R', 'Right')):
            ta = aa.get(s)
            tb = ab.get(s)
            if ta is None and tb is None:
                continue
            fa, fb, fw = self._lagged(n + 'Arm', f)
            ta = fa.get('arms', {}).get(s) or tb or ta
            tb = fb.get('arms', {}).get(s) or ta
            pos = _vlerp(ta[0], tb[0], fw)
            pole = _vlerp(ta[1], tb[1], fw)
            Rb = self._root_at(f, n + 'Arm')
            T = r.world_head(r.roots[0]) + Rb @ (self.bvec(pos) * r.H)
            r.ik2(n + 'Arm', n + 'ForeArm', n + 'Hand', T, Rb @ self.bvec(pole))
            self._ik |= {r.bn(n + 'Arm'), r.bn(n + 'ForeArm'), r.bn(n + 'Hand')}
        down = a.get('down', False) if w < 0.5 else b.get('down', False)
        return down

    # ------------------------------------------------------------------------------------------------ limp-body pass
    def _radius(self, name):
        """Rough half-thickness of the body around a bone, for the floor test (fractions of the hip height H)."""
        n = name.lower()
        H = self.r.H
        if any(k in n for k in ('spine', 'chest', 'hips', 'pelvis', 'torso')):
            return 0.11 * H
        if 'neck' in n:
            return 0.07 * H
        if 'head' in n or 'skull' in n:
            return 0.09 * H
        if 'upleg' in n or 'thigh' in n:
            return 0.07 * H
        if 'wing' in n or 'feather' in n or 'finger' in n or 'thumb' in n or 'index' in n:
            return 0.015 * H
        if 'tail' in n:
            return 0.035 * H
        return 0.045 * H

    TRUNK = ('spine', 'chest', 'hips', 'pelvis', 'torso', 'neck', 'head', 'skull', 'upleg', 'thigh', 'body', 'belly')

    def _support_z(self):
        """Lowest point of the trunk and of IK-held limbs (bone ends less their thickness), or None if the rig has
        no bone that reads as trunk."""
        r = self.r
        W = r.W
        zs = []
        trunk = False
        for pb in r.arm.pose.bones:
            n = pb.name.lower()
            is_trunk = any(k in n for k in self.TRUNK)
            if not is_trunk and pb.name not in self._ik:
                continue
            trunk = trunk or is_trunk
            rad = self._radius(pb.name)
            zs.append((W @ pb.head).z - rad)
            zs.append((W @ pb.tail).z - rad)
        if not trunk or not zs:
            return None
        return min(zs)

    def _vertex_bones(self):
        """Per body mesh, the bone each vertex mostly follows (None where that is not a free, simulated bone)."""
        free = {n for n, _ in self._sim_list}
        out = []
        for o in self.r.body:
            names = {g.index: g.name for g in o.vertex_groups}
            vb = []
            for v in o.data.vertices:
                best = None
                bw = 0.0
                for g in v.groups:
                    if g.weight > bw:
                        bw = g.weight
                        best = names.get(g.group)
                if best is not None and (best not in free or any(k in best.lower() for k in self.TRUNK)):
                    best = None
                vb.append(best)
            out.append(vb)
        return out

    def _settle(self, iters=16):
        """A free part whose mesh reaches below the trunk (a long feather vane, a claw, a hanging hand) would prop the
        whole body up in the ground pass. Turn the bone it hangs from about its head until that vertex is back on the
        floor, lowest offender first, a few times over."""
        r = self.r
        if getattr(self, '_vb', None) is None:
            self._vb = self._vertex_bones()
        sup = self._support_z()
        if sup is None:
            return
        tol = 0.01 * r.H
        Z = Vector((0, 0, 1))
        W = r.W
        for _ in range(iters):
            dg = bpy.context.evaluated_depsgraph_get()
            low = None
            for oi, o in enumerate(r.body):
                ev = o.evaluated_get(dg)
                me = ev.to_mesh()
                co = np.empty(len(me.vertices) * 3, dtype=np.float32)
                me.vertices.foreach_get('co', co)
                Mn = np.array(ev.matrix_world)
                w = co.reshape(-1, 3) @ Mn[:3, :3].T + Mn[:3, 3]
                ev.to_mesh_clear()
                if not len(w):
                    continue
                order = np.argsort(w[:, 2])
                for vi in order[:200]:
                    z = float(w[vi, 2])
                    if z >= sup - tol:
                        break
                    b = self._vb[oi][vi] if vi < len(self._vb[oi]) else None
                    if b is None or b in self._ik:
                        continue
                    if low is None or z < low[0]:
                        low = (z, b, Vector(w[vi].tolist()))
                    break
            if low is None:
                return
            z, b, v = low
            # turn the limb where it joins the body (the longest lever, the smallest turn), not the leaf bone
            free = getattr(self, '_free', None)
            if free is None:
                free = self._free = {n for n, _ in self._sim_list if not any(k in n.lower() for k in self.TRUNK)}
            pb = r.arm.pose.bones[b]
            while pb.parent is not None and pb.parent.name in free and pb.parent.name not in self._ik:
                pb = pb.parent
            head = W @ pb.head
            pvec = v - head
            ln = pvec.length
            if ln < 1e-5:
                return
            ax = pvec.cross(Z)
            if ax.length < 1e-6:
                return
            ax.normalize()
            phi = math.asin(max(-1.0, min(1.0, pvec.z / ln)))
            want = math.asin(max(-1.0, min(1.0, (sup - head.z) / ln)))
            th = want - phi
            if th <= 1e-4:
                return
            M = W @ pb.matrix
            hh = M.translation.copy()
            q = Matrix.Rotation(th, 4, ax)
            pb.matrix = r.Winv @ (Matrix.Translation(hh) @ q @ Matrix.Translation(-hh) @ M)
            r.upd()

    def _sim_bones(self):
        r = self.r
        arm = r.arm
        W3 = r.W.to_3x3()
        roots = {r.bn(x) for x in r.roots}
        out = []
        for pb in arm.pose.bones:
            if pb.name in roots or pb.name in self.skip:
                continue
            # bones above a root (a non-deform 'root' over the hips) and any ancestor of a root stay keyed
            if any(a.name in roots for a in pb.children_recursive):
                continue
            ln = (W3 @ (pb.tail - pb.head)).length
            if ln < 0.035 * r.H:
                continue
            depth = len(pb.parent_recursive)
            out.append((depth, pb.name, ln))
        out.sort()
        return [(n, ln) for _, n, ln in out]

    def _simulate(self, f, down):
        """Secondary motion on top of the keyed pose: each bone (spine, neck, head, limbs, tail, wings) is a damped
        spring that follows its keyed direction instead of snapping to it, so the upper body trails the hips into the
        fall and arms, heads and tails overshoot and settle on impact. Once the body is down the springs go slack over
        limp_frames and gravity pulls unsupported parts onto the ground; every bone's end also meets the floor itself,
        so a limb folds where it lands instead of propping the whole body up. Feet and hands held by IK stay keyed."""
        r = self.r
        arm = r.arm
        W = r.W
        W3 = W.to_3x3()
        if self._sim is None:
            self._sim_list = self._sim_bones()
            self._sim = {}
        if down and self._down_since is None:
            self._down_since = f
        limp = 0.0
        if self._down_since is not None:
            limp = min(1.0, (f - self._down_since + 1) / float(max(1, self.limp_frames)))
        w0 = _lerp(self.alive[0], self.dead[0], limp)
        zeta = _lerp(self.alive[1], self.dead[1], limp)
        k = w0 * w0
        c = 2.0 * zeta * w0
        dt = 1.0 / 30.0
        n_sub = 6
        h = dt / n_sub
        floor = 0.0
        Z = Vector((0, 0, 1))
        # keyed world direction and tail height of every bone, read before any bone is moved: a child's target must
        # not inherit its parent's lag, or the deviations add up along a chain (spine -> neck -> head) and fold it
        keyed = {}
        for name, ln in self._sim_list:
            pb = arm.pose.bones[name]
            keyed[name] = ((W3 @ (pb.tail - pb.head)).normalized(), (W @ pb.tail).z)
        for name, ln in self._sim_list:
            pb = arm.pose.bones[name]
            head = W @ pb.head
            target, keyed_tz = keyed[name]
            st = self._sim.get(name)
            if st is None or name in self._ik:
                self._sim[name] = [target.copy(), Vector((0, 0, 0))]
                continue
            d, w = st
            G = self.gravity * limp * 9.81 / max(0.05, 0.6 * ln)
            rad = self._radius(name)
            maxdev = math.radians(_lerp(self.max_lag[0], self.max_lag[1], limp))
            for _ in range(n_sub):
                # restoring torque proportional to the angle (not its sine, which dies away near 180 degrees)
                ax = d.cross(target)
                cosv = max(-1.0, min(1.0, d.dot(target)))
                angle = math.acos(cosv)
                if ax.length > 1e-8:
                    err = ax.normalized() * angle
                elif angle > 1.0:
                    err = d.orthogonal().normalized() * angle
                else:
                    err = Vector((0, 0, 0))
                grav = d.cross(-Z) * G
                acc = err * k + grav - w * c
                w = w + acc * h
                w = w - d * w.dot(d)  # no twist
                ang = w.length * h
                if ang > 1e-9:
                    d = (Matrix.Rotation(ang, 3, w.normalized()) @ d).normalized()
                # never further than maxdev from the keyed direction: looseness, not a broken pose
                cosv = max(-1.0, min(1.0, d.dot(target)))
                angle = math.acos(cosv)
                if angle > maxdev:
                    ax = target.cross(d)
                    if ax.length < 1e-8:
                        ax = target.orthogonal()
                    d = (Matrix.Rotation(maxdev, 3, ax.normalized()) @ target).normalized()
                    w = w * 0.5
                tz = head.z + d.z * ln
                # the floor keeps a bone from sinking below where the keyed pose had it, never lifts it above that
                lim = floor + min(rad, max(0.0, keyed_tz - floor))
                if tz < lim:
                    want = max(-1.0, min(1.0, (lim - head.z) / ln))
                    hz = Vector((d.x, d.y, 0.0))
                    if hz.length < 1e-6:
                        hz = Vector((target.x, target.y, 0.0))
                    if hz.length < 1e-6:
                        hz = Vector((1.0, 0.0, 0.0))
                    hz.normalize()
                    d = (hz * math.sqrt(max(0.0, 1 - want * want)) + Z * want).normalized()
                    w = w * 0.6  # ground friction
            self._sim[name] = [d, w]
            if os.environ.get('DEATH_DEBUG') and f in (40, 50, 60, 74):
                print('DBG', f, name, 'dev', round(math.degrees(math.acos(max(-1, min(1, d.dot(target))))), 1), 'tgt', tuple(round(x, 2) for x in target), 'headz', round(head.z, 3), 'ktz', round(keyed_tz, 3))
            cur = (W3 @ (pb.tail - pb.head)).normalized()
            q = cur.rotation_difference(d)
            M = W @ pb.matrix
            hh = M.translation.copy()
            pb.matrix = r.Winv @ (Matrix.Translation(hh) @ q.to_matrix().to_4x4() @ Matrix.Translation(-hh) @ M)
            r.upd()

    def _body_dir_now(self, bone, Rb):
        r = self.r
        d = r.bone_dir(r.bn(bone))
        d = Rb.inverted() @ d
        return Vector((d.dot(r.F), d.dot(r.L), d.dot(r.U)))

    def _lagged(self, bone, f):
        lag = self.lag.get(bone, 0)
        return self.params_at(max(self.keys[0]['f'], f - lag))

    def _root_at(self, f, bone):
        return self._Rroot

    def _chain_order(self, keys):
        bones = []
        for k in keys:
            n = k[0] if isinstance(k, tuple) else k
            if n not in bones:
                bones.append(n)
        idx = {n: i for i, n in enumerate(self.r.order)}
        return sorted(bones, key=lambda n: idx.get(self.r.bn(n), 999))

    # ------------------------------------------------------------------------------------------------- bake/export
    def bake(self):
        r = self.r
        arm = r.arm
        arm.animation_data_create()
        act = bpy.data.actions.new(self.name)
        act.use_fake_user = True
        arm.animation_data.action = act
        f0 = self.keys[0]['f']
        f1 = self.keys[-1]['f']
        prev = None
        lifts = []
        self.frames = list(range(f0, f1 + 1))
        self._sim = None
        self._down_since = None
        for f in self.frames:
            down = self.pose(f)
            if self.physics:
                # Put the keyed body on the floor first, so the limp pass collides with the real ground height.
                # Once down, rest it on its trunk and on any IK-planted limb, not on a free limb poking through
                # the floor: the limp pass folds that limb onto the ground instead of propping the body up on it.
                z0 = self._support_z() if down else r.mesh_min_z()
                if z0 is None:
                    z0 = r.mesh_min_z()
                if z0 < 0 or down:
                    r.root_move((0, 0, -z0))
                self._simulate(f, down)
                if down:
                    self._settle()
            # ground: never through the floor; on the floor while down
            z = r.mesh_min_z()
            lift = 0.0
            if z < 0 or down:
                lift = -z
            if abs(lift) > 1e-6:
                r.root_move((0, 0, lift))
            lifts.append(round(lift, 3))
            for b in arm.pose.bones:
                q = b.rotation_quaternion.copy()
                if prev is not None and prev[b.name].dot(q) < 0:
                    q.negate()
                    b.rotation_quaternion = q
                b.keyframe_insert('rotation_quaternion', frame=f, group=b.name)
                b.keyframe_insert('location', frame=f, group=b.name)
            prev = {b.name: b.rotation_quaternion.copy() for b in arm.pose.bones}
        for fc in _fcurves(act):
            for kp in fc.keyframe_points:
                kp.interpolation = 'LINEAR'
        bpy.context.scene.frame_start = f0
        bpy.context.scene.frame_end = f1
        log('baked', self.name, 'frames', f0, f1, 'max lift', max(lifts), 'min lift', min(lifts))
        return act

    def export(self, path):
        r = self.r
        sc = bpy.context.scene
        for o in bpy.context.view_layer.objects:
            o.select_set(False)
        for o in [r.arm] + r.meshes:
            o.select_set(True)
        bpy.context.view_layer.objects.active = r.arm
        sc.frame_set(sc.frame_start)
        bpy.ops.export_scene.fbx(
            filepath=path, use_selection=True, object_types={'ARMATURE', 'MESH'}, axis_forward='-Z', axis_up='Y',
            apply_scale_options='FBX_SCALE_ALL', apply_unit_scale=True, global_scale=1.0, add_leaf_bones=False,
            path_mode='AUTO', embed_textures=False, mesh_smooth_type='FACE', use_armature_deform_only=False,
            use_mesh_modifiers=True, bake_anim=True, bake_anim_use_all_bones=True, bake_anim_use_nla_strips=False,
            bake_anim_use_all_actions=False, bake_anim_force_startend_keying=True, bake_anim_step=1.0,
            bake_anim_simplify_factor=0.0)
        log('exported', path)


def _fcurves(act):
    if hasattr(act, 'fcurves') and act.fcurves is not None and len(act.fcurves) > 0:
        return list(act.fcurves)
    out = []
    # Blender 4.4+ layered actions
    for layer in getattr(act, 'layers', []):
        for strip in layer.strips:
            for bag in getattr(strip, 'channelbags', []):
                out.extend(bag.fcurves)
    return out


# --------------------------------------------------------------------------------------------------------- render
def render_sheet(rig, death, out_png, step=4, size=260, views=('side', 'front'), frames=None, scale=4.2):
    """Workbench renders of every `step`th frame from the side and the front, one row per view, into one PNG."""
    sc = bpy.context.scene
    sc.render.engine = 'BLENDER_WORKBENCH'
    sc.display.shading.light = 'STUDIO'
    sc.display.shading.color_type = 'MATERIAL'
    sc.render.resolution_x = size
    sc.render.resolution_y = size
    sc.render.film_transparent = False
    sc.world = sc.world or bpy.data.worlds.new('W')
    # floor
    bpy.ops.mesh.primitive_plane_add(size=rig.H * 12, location=(0, 0, 0))
    floor = bpy.context.active_object
    mat = bpy.data.materials.new('floor')
    mat.diffuse_color = (0.35, 0.4, 0.35, 1)
    floor.data.materials.append(mat)
    cam_data = bpy.data.cameras.new('cam')
    cam_data.type = 'ORTHO'
    cam_data.ortho_scale = rig.H * scale
    cam = bpy.data.objects.new('cam', cam_data)
    sc.collection.objects.link(cam)
    sc.camera = cam
    if frames is None:
        frames = list(range(death.frames[0], death.frames[-1] + 1, step))
        if frames[-1] != death.frames[-1]:
            frames.append(death.frames[-1])
    tmp = os.path.join(os.path.dirname(out_png), '_frames')
    os.makedirs(tmp, exist_ok=True)
    rows = []
    c = rig.hips0.copy()
    c.z = rig.H * 0.9
    for view in views:
        if view == 'side':
            d = -rig.L  # look from the character's right side
        elif view == 'front':
            d = rig.F
        else:
            d = (rig.F - rig.L).normalized()
        cam.location = c + d * rig.H * 8 + Vector((0, 0, rig.H * 0.6))
        look = (c - cam.location).normalized()
        cam.rotation_euler = look.to_track_quat('-Z', 'Y').to_euler()
        tiles = []
        for f in frames:
            sc.frame_set(f)
            p = os.path.join(tmp, f'{view}_{f:03d}.png')
            sc.render.filepath = p
            bpy.ops.render.render(write_still=True)
            img = bpy.data.images.load(p)
            px = np.array(img.pixels[:], dtype=np.float32).reshape(size, size, 4)
            bpy.data.images.remove(img)
            # frame number bar: darken the top rows proportionally
            tiles.append(px)
        rows.append(np.concatenate(tiles, axis=1))
    sheet = np.concatenate(rows[::-1], axis=0)
    h, w = sheet.shape[:2]
    img = bpy.data.images.new('sheet', w, h, alpha=True)
    img.pixels = sheet.ravel()
    img.filepath_raw = out_png
    img.file_format = 'PNG'
    img.save()
    log('sheet', out_png, 'frames', frames)
