"""limits.py - range-of-motion (ROM) limits for the death generator and the checker (v3, 2026-12-07).

One table per archetype, keyed by bone. Each limited joint is one of:
  cone  - ball joint (shoulder, hip, spine, neck, wrist, ankle, wing, tail): the bone's direction may swing away from
          a neutral direction by a per-direction limit (an elliptical cone, like Unity CharacterJoint swing1/swing2
          or a Euphoria/PhysX ragdoll joint), plus a twist range about the bone.
  hinge - elbow / knee / hock / carpus / wing elbow: the bone bends about one axis fixed in the parent bone, only between
          `lo` and `hi` degrees of flexion (0 = straight, negative = hyperextension); a little play off the hinge plane
          and a twist range.
Directions are body directions at rest: F forward, B back, U up, D down, O out (away from the body's midline, per
side), I in, L/R the body's left/right (for midline bones).

Measuring: a bone's rotation relative to its parent, as its pose-basis rotation q (rest-relative, in the bone's rest
frame; Blender: pose = parent_pose @ parent_rest^-1 @ rest @ basis). Swing-twist about the bone's Y axis.
Clamping is soft: inside (limit - margin) nothing changes; past it the value is eased onto the limit (tanh), so
a motion that runs into a limit slows down and stops there instead of snapping.
"""
import math
from mathutils import Vector, Quaternion, Matrix

SOFT_MARGIN = 10.0   # degrees of easing before a limit
TOL = 0.5            # checker: degrees past a limit that count as a violation

# ----------------------------------------------------------------------------------------------- tables
def C(lim, tw, n=None):
    """cone: lim = number (round cone) or {dir: deg}; tw = twist +-deg; n = neutral body direction (default: rest)"""
    return dict(kind='cone', lim=lim, tw=tw, n=n)

def H(lo, hi, off, tw, flex='rest:F'):
    """hinge: flexion range lo..hi (deg, 0 = straight); off = +-deg play off the hinge plane (about rest); tw = twist.
    flex: 'F'/'B' = anatomical flexion direction (body), 'rest:X' = the rest bend if the rest is bent >10 deg, else X."""
    return dict(kind='hinge', lo=lo, hi=hi, off=off, tw=tw, flex=flex)

# Humanoid: human anatomy (AAOS normal ROM) widened ~10-15 deg for stylised bodies, as ragdoll setups do.
HUMANOID = {
    'Spine':  C({'F': 40, 'B': 30, 'L': 30, 'R': 30}, 30),
    'Spine1': C({'F': 40, 'B': 30, 'L': 30, 'R': 30}, 30),
    'Spine2': C({'F': 40, 'B': 30, 'L': 30, 'R': 30}, 30),
    'Neck':   C({'F': 50, 'B': 50, 'L': 40, 'R': 40}, 60),
    'Head':   C({'F': 35, 'B': 45, 'L': 35, 'R': 35}, 45),
    'LeftShoulder': C(25, 25), 'RightShoulder': C(25, 25),
    # shoulder: from the T direction (arm out to the side): 90 up to overhead, 100 down (to the side, a little past),
    # 135 forward (across the chest), 45 back
    'LeftArm':  C({'U': 95, 'D': 100, 'F': 135, 'B': 45}, 95, n='O'),
    'RightArm': C({'U': 95, 'D': 100, 'F': 135, 'B': 45}, 95, n='O'),
    'LeftForeArm':  H(-5, 150, 12, 90, 'rest:F'), 'RightForeArm': H(-5, 150, 12, 90, 'rest:F'),
    'LeftHand': C(70, 25), 'RightHand': C(70, 25),
    # hip: from straight down: 120 flexion (forward), 30 extension, 50 abduction, 30 adduction
    'LeftUpLeg':  C({'F': 120, 'B': 30, 'O': 50, 'I': 30}, 45, n='D'),
    'RightUpLeg': C({'F': 120, 'B': 30, 'O': 50, 'I': 30}, 45, n='D'),
    'LeftLeg':  H(-3, 150, 10, 30, 'rest:B'), 'RightLeg': H(-3, 150, 10, 30, 'rest:B'),
    'LeftFoot':  C({'U': 30, 'D': 60, 'O': 30, 'I': 30}, 25), 'RightFoot': C({'U': 30, 'D': 60, 'O': 30, 'I': 30}, 25),   # D60: passive plantar flexion of a limp ankle (active ~50)
    'LeftToeBase': C({'U': 60, 'D': 35, 'O': 12, 'I': 12}, 12), 'RightToeBase': C({'U': 60, 'D': 35, 'O': 12, 'I': 12}, 12),
}

def _sided(d):
    out = {}
    for k, v in d.items():
        if k.endswith('.X'):
            out[k[:-2] + '.L'] = v
            out[k[:-2] + '.R'] = v
        else:
            out[k] = v
    return out

# Quadruped (dog / wolf / dragon on four legs): canine ROM (elbow ~35-165 deg joint angle, carpus flexes the paw back
# and hyperextends ~ 30-50 in stance, stifle and hock bend opposite ways), limbs never bend backwards.
QUAD_LEGS = {
    'upperarm.X': C({'F': 60, 'B': 60, 'O': 30, 'I': 30}, 25),   # adduction ~30: a top leg can rest on the lower one
    'forearm.X':  H(-5, 150, 15, 20, 'rest:F'),          # elbow: forearm swings forward
    'hand.X':     H(-55, 130, 15, 15, 'B'),              # carpus: the paw tucks back; stance is hyperextended
    'thigh.X':    C({'F': 70, 'B': 55, 'O': 35, 'I': 30}, 25),
    'shin.X':     H(-5, 155, 15, 20, 'rest:B'),          # stifle (knee): shin swings back
    'foot.X':     H(-10, 155, 15, 20, 'rest:F'),         # hock: the metatarsus swings forward
}
# Tails: a curve at rest (a wolf's hangs, then lifts at the tip), so each segment is limited about straight-on from
# its parent (like the serpent body below), 45 deg a segment (~ a dog's tail: tucks fully, wags, lies flat). A 30 deg
# cone about the rest curve kept a hanging tail hanging when the body went down, and it propped the wolf in the air.
TAIL = {'tail_0%d' % i: C(45, 15, 'P') for i in range(1, 9)}
NIGHTFANG = _sided(dict(QUAD_LEGS, **{
    'shoulder.X': C(20, 15), 'toe.X': C({'U': 45, 'D': 45, 'O': 15, 'I': 15}, 10), 'toe_h.X': C({'U': 45, 'D': 45, 'O': 15, 'I': 15}, 10),
    'hips': C(30, 20), 'neck': C({'F': 45, 'B': 45, 'L': 40, 'R': 40}, 25), 'head': C(45, 30),
    'jaw': C({'D': 45, 'U': 5, 'L': 5, 'R': 5}, 5), 'snout': C(10, 5)}, **TAIL))
EMBERFANG = _sided(dict(QUAD_LEGS, **{
    'toe.X': C({'U': 45, 'D': 45, 'O': 15, 'I': 15}, 10),
    'hips': C(25, 15), 'spine_01': C(25, 15), 'spine_02': C(25, 15), 'spine_03': C(25, 15), 'chest': C(25, 15),
    'neck_01': C(35, 20), 'neck_02': C(35, 20), 'neck_03': C(35, 20), 'head': C(45, 30),
    'jaw': C({'D': 50, 'U': 5, 'L': 5, 'R': 5}, 5),
    'wing_root.X': C(30, 20), 'wing_arm.X': C({'U': 100, 'D': 70, 'F': 70, 'B': 70}, 45),
    'wing_forearm.X': H(-15, 165, 20, 25, 'rest:B'),
    **{'wing_f%d_a.X' % i: C(40, 20) for i in range(1, 5)}, **{'wing_f%d_b.X' % i: C(30, 15) for i in range(1, 5)}}, **TAIL))
# The wyrm's lower body is a serpent coiled at rest (up to 70 deg between segments), so its segments are limited
# about the straight-on direction, not about the coil: a snake body can lie straight, and bends at most ~80 deg per
# segment of this 6-bone chain. A 30 deg cone about the coiled rest kept it coiled and propped the body up.
WYRM_TAIL = {'tail_0%d' % i: C(80, 25, 'P') for i in range(1, 7)}
ASHWYRM = _sided(dict({
    'spine': C(30, 20), 'wing_root.X': C(30, 20), 'wing_arm.X': C({'U': 100, 'D': 70, 'F': 70, 'B': 70}, 45),
    **{'wing_f%d.X' % i: C(45, 20) for i in range(1, 5)}, 'wing_inner.X': C(45, 20),
    'thigh.X': C({'F': 90, 'B': 45, 'O': 40, 'I': 25}, 30), 'shin.X': H(-5, 155, 15, 25, 'rest:B'),
    'upperarm.X': C(70, 40), 'forearm.X': H(-5, 150, 15, 30, 'rest:F')}, **WYRM_TAIL))
STORMCREST = _sided(dict({
    'spine': C(30, 20), 'hips': C(30, 20), 'keel': C(15, 10),
    'thigh.X': C(25, 20),                                 # front 'thigh' is a clavicle-like stub on this rig
    'shin.X': C({'F': 70, 'B': 85, 'O': 35, 'I': 20}, 25),   # front upper leg: lying, it lies back along the chest (lion)
    # eagle intertarsal joint: flexion swings the tarsometatarsus FORWARD (a sitting bird rests on it flat, toes
    # forward). The rest pose is ~10 deg the other way, so name the direction instead of taking the rest bend.
    'foot.X': H(-15, 160, 15, 20, 'F'),
    'toe.X': C({'U': 50, 'D': 50, 'O': 20, 'I': 20}, 10),
    'hind_thigh.X': C({'F': 95, 'B': 55, 'O': 35, 'I': 20}, 25),   # feline hip: lying, the femur comes forward along the belly
    'hind_shin.X': H(-5, 155, 15, 20, 'rest:B'), 'hind_foot.X': H(-10, 155, 15, 20, 'rest:F'),
    'hind_toe.X': C({'U': 50, 'D': 50, 'O': 20, 'I': 20}, 10),
    'neck': C(80, 40), 'neck_02': C(80, 40), 'head': C(50, 35),   # eagle neck: 2 bones stand for ~14 vertebrae; a bird lays its head on the ground with ease
    'wing_arm.X': C({'U': 100, 'D': 70, 'F': 70, 'B': 70}, 45), 'wing_forearm.X': H(-15, 165, 20, 25, 'rest:B'),
    'wing_hand.X': C(50, 25), 'wing_elbow.X': C(40, 25), 'wing_pin.X': C(40, 25), 'wing_pin_b.X': C(40, 25),
    **{'wing_feather_%s.X' % c: C(40, 25) for c in 'abcde'}}, **TAIL))

TABLES = {'humanoid': HUMANOID, 'nightfang': NIGHTFANG, 'emberfang': EMBERFANG, 'ashwyrm': ASHWYRM, 'stormcrest': STORMCREST}
# humanoid canonical name -> rig bone name, per rig (same as chars.py SB / KB)
NAME_MAPS = {
    'seraphine': {'LeftLeg': 'LeftUpLeg.001', 'LeftFoot': 'LeftUpLeg.002', 'RightLeg': 'RightUpLeg.001', 'RightFoot': 'RightUpLeg.002',
                  'LeftToeBase': 'LeftUpLeg.003', 'RightToeBase': 'RightUpLeg.003'},
    'kaelen': {'LeftForeArm': 'LeftArm.001', 'LeftHand': 'LeftArm.002', 'RightForeArm': 'RightArm.001', 'RightHand': 'RightArm.002'},
}
# bones whose anatomical parent is not their rig parent (Vespera's legs are roots beside her spine)
ANAT_PARENT = {'vespera': {'LeftUpLeg': 'Spine1', 'RightUpLeg': 'Spine1'}}


def kind_for(path):
    p = path.lower()
    for k in ('nightfang', 'emberfang', 'ashwyrm', 'stormcrest'):
        if k in p:
            return k, k
    for k in ('seraphine', 'kaelen', 'vespera', 'lyra', 'oakenshield', 'rowan', 'bonequill', 'ironhowl', 'ih_'):
        if k in p:
            return 'humanoid', k
    return None, None


# ----------------------------------------------------------------------------------------------- math
def soft_hi(x, hi, m=SOFT_MARGIN):
    e = hi - m
    if x <= e:
        return x
    return e + m * math.tanh((x - e) / m)


def soft(x, lo, hi, m=SOFT_MARGIN):
    m = min(m, 0.4 * (hi - lo)) if hi > lo else 1e-6
    if x > hi - m:
        return soft_hi(x, hi, m)
    if x < lo + m:
        return -soft_hi(-x, -lo, m)
    return x


def swing_twist(q):
    """q = swing @ twist, twist about Y. Returns (twist_deg, swung Y)."""
    t = Quaternion((q.w, 0.0, q.y, 0.0))
    if t.magnitude < 1e-9:
        t = Quaternion()
    else:
        t.normalize()
    tw = math.degrees(2.0 * math.atan2(t.y, t.w))
    tw = (tw + 180.0) % 360.0 - 180.0
    return tw, q @ Vector((0, 1, 0))


class Joint:
    def __init__(self, name, spec, Rc, pdir_w, cdir_w, body, side):
        self.name = name
        self.s = spec
        self.Rc = Rc                       # bone rest rotation (world), columns = bone axes
        RcT = Rc.transposed()
        self.loc = lambda v: (RcT @ v)     # world-at-rest -> bone rest frame
        F, U, L = body
        O = L * side if side else L
        self.dirs = {'F': F, 'B': -F, 'U': U, 'D': -U, 'L': L, 'R': -L, 'O': O, 'I': -O}
        if pdir_w is not None and pdir_w.length > 1e-9:
            self.dirs['P'] = pdir_w.normalized()      # straight on from the parent bone (serpent body segments)
        Y = Vector((0, 1, 0))
        if spec['kind'] == 'cone':
            n = spec['n']
            self.n = (self.loc(self.dirs[n]) if n else Y.copy()).normalized()
            lim = spec['lim']
            if not isinstance(lim, dict):
                self.round = float(lim)
                self.lims = None
                if n == 'P':
                    # a body segment measured from straight-on may never squeeze its own rest curve: keep the rest
                    # bend clear of the soft margin
                    rb = math.degrees(self.n.angle(Y))
                    self.round = max(self.round, rb + SOFT_MARGIN + 5.0)
            else:
                self.round = None
                self.lims = []
                for k, v in lim.items():
                    d = self.loc(self.dirs[k])
                    d = d - self.n * d.dot(self.n)
                    if d.length > 0.2:
                        self.lims.append((d.normalized(), float(v)))
        else:
            p = self.loc(pdir_w).normalized()
            self.p = p
            c = Y
            fl = spec['flex']
            bend = math.degrees(p.angle(c)) if p.length else 0.0
            if fl.startswith('rest') and bend > 10.0:
                k = p.cross(c)
            else:
                fd = self.loc(self.dirs[fl.split(':')[-1]])
                fd = fd - p * fd.dot(p)
                k = p.cross(fd)
            self.k = k.normalized()
            self.flex0, self.off0 = self._hinge(Y)

    # --- cone
    def _limit(self, t):
        if self.round is not None:
            return self.round
        num = den = 0.0
        for d, L in self.lims:
            c = max(0.0, t.dot(d))
            num += c * c
            den += (c / L) ** 2
        if den <= 0:
            return min(L for _, L in self.lims)
        return math.sqrt(num / den)

    def _cone(self, d):
        a = math.degrees(self.n.angle(d)) if d.length else 0.0
        t = d - self.n * d.dot(self.n)
        t = t.normalized() if t.length > 1e-6 else None
        return a, t

    # --- hinge
    def _hinge(self, d):
        k = self.k
        off = math.degrees(math.asin(max(-1.0, min(1.0, d.dot(k)))))
        dp = d - k * d.dot(k)
        fl = math.degrees(math.atan2(self.p.cross(dp).dot(k), self.p.dot(dp)))
        return fl, off

    def measure(self, q):
        """-> list of (component, value, lo, hi)"""
        s = self.s
        tw, d = swing_twist(q)
        out = [('twist', tw, -s['tw'], s['tw'])]
        if s['kind'] == 'cone':
            a, t = self._cone(d)
            L = self._limit(t) if t is not None else 180.0
            out.append(('swing', a, 0.0, L))
        else:
            fl, off = self._hinge(d)
            out.append(('flex', fl, s['lo'], s['hi']))
            out.append(('off', off, self.off0 - s['off'], self.off0 + s['off']))
        return out

    def clamp(self, q):
        s = self.s
        tw, d = swing_twist(q)
        # a limb aimed round past a half turn of twist wraps from +180 to -180; follow it continuously instead, so
        # the clamp holds it at the near limit rather than jumping to the far one
        pw = getattr(self, 'prev_tw', None)
        if pw is not None:
            tw += 360.0 * round((pw - tw) / 360.0)
        self.prev_tw = tw
        tw2 = soft(tw, -s['tw'], s['tw'])
        Y = Vector((0, 1, 0))
        if s['kind'] == 'cone':
            a, t = self._cone(d)
            # near the far pole of the cone (a limb pointing straight through the body) the swing direction is
            # ill-defined and flips from frame to frame; lean on the previous frame's direction there
            pt = getattr(self, 'prev_t', None)
            if t is not None and pt is not None and a > 120.0:
                w = min(1.0, (a - 120.0) / 40.0)
                tb = t * (1.0 - w) + pt * w
                t = tb.normalized() if tb.length > 1e-6 else pt
            if t is not None:
                self.prev_t = t.copy()
            if t is None:
                d2 = d
            else:
                L = self._limit(t)
                a2 = soft_hi(a, L, min(SOFT_MARGIN, 0.4 * L))
                d2 = self.n * math.cos(math.radians(a2)) + t * math.sin(math.radians(a2))
        else:
            fl, off = self._hinge(d)
            # a hinge folded right up (~180) reads as +179 or -179 from one frame to the next; follow the previous
            # frame, and out of range take the limit nearer round the circle (a fully folded leg stays fully folded
            # at its flexion limit instead of being thrown straight to the hyperextension limit)
            pf = getattr(self, 'prev_fl', None)
            if pf is not None:
                fl += 360.0 * round((pf - fl) / 360.0)
            if fl < s['lo'] and (fl + 360.0) - s['hi'] < s['lo'] - fl:
                fl += 360.0
            elif fl > s['hi'] and s['lo'] - (fl - 360.0) < fl - s['hi']:
                fl -= 360.0
            self.prev_fl = fl
            fl2 = soft(fl, s['lo'], s['hi'])
            off2 = soft(off, self.off0 - s['off'], self.off0 + s['off'])
            u = Quaternion(self.k, math.radians(fl2)) @ self.p
            d2 = u * math.cos(math.radians(off2)) + self.k * math.sin(math.radians(off2))
        sw = Y.rotation_difference(d2.normalized())
        q2 = sw @ Quaternion(Y, math.radians(tw2))
        if q2.dot(q) < 0:
            q2.negate()
        return q2


def build(arm_obj, kind, who, resolve=None):
    """Joints for an armature object (bones looked up via resolve(canonical) -> rig name or None)."""
    table = TABLES[kind]
    nm = NAME_MAPS.get(who, {})
    bones = arm_obj.data.bones
    if resolve is None:
        pre = 'mixamorig:' if kind == 'humanoid' and any(b.name.startswith('mixamorig:') for b in bones) else ''
        def resolve(c):
            n = pre + nm.get(c, c)
            return n if n in bones else None
    W3 = arm_obj.matrix_world.to_3x3().normalized()
    F, U, L = Vector((0, -1, 0)), Vector((0, 0, 1)), Vector((1, 0, 0))
    joints = []
    ap = ANAT_PARENT.get(who, {})
    for canon, spec in table.items():
        n = resolve(canon)
        if not n:
            continue
        b = bones[n]
        par = bones.get(resolve(ap[canon])) if canon in ap else b.parent
        if par is None:
            continue
        Rc = (W3 @ b.matrix_local.to_3x3()).normalized()
        pdir = (W3 @ (par.tail_local - par.head_local)).normalized()
        cdir = (W3 @ (b.tail_local - b.head_local)).normalized()
        hx = (arm_obj.matrix_world @ b.head_local).x
        side = 0
        if canon.endswith('.L') or canon.startswith('Left'):
            side = 1 if hx >= 0 else -1
        elif canon.endswith('.R') or canon.startswith('Right'):
            side = 1 if hx >= 0 else -1
        j = Joint(n, spec, Rc, pdir, cdir, (W3 @ F if False else F, U, L), side)
        j.parent = par.name
        j.detached = (b.parent is None or b.parent.name != par.name)
        j.depth = len(b.parent_recursive)
        joints.append(j)
    joints.sort(key=lambda j: j.depth)
    return joints


def rel_q(arm_obj, j):
    """Rotation of joint j relative to its anatomical parent, in its rest frame (= basis rotation for normal bones)."""
    pb = arm_obj.pose.bones[j.name]
    if not j.detached:
        return pb.matrix_basis.to_quaternion()
    pp = arm_obj.pose.bones[j.parent]
    Rp, Rc = pp.bone.matrix_local, pb.bone.matrix_local
    M = (Rp.inverted() @ Rc).inverted() @ (pp.matrix.inverted() @ pb.matrix)
    return M.to_quaternion()


def set_rel_q(arm_obj, j, q):
    pb = arm_obj.pose.bones[j.name]
    if pb.rotation_mode != 'QUATERNION':
        pb.rotation_mode = 'QUATERNION'
    if not j.detached:
        pb.rotation_quaternion = q
        return
    pp = arm_obj.pose.bones[j.parent]
    Rp, Rc = pp.bone.matrix_local, pb.bone.matrix_local
    M = Rc.inverted() @ pp.matrix @ Rp.inverted() @ Rc @ q.to_matrix().to_4x4()
    pb.rotation_quaternion = M.to_quaternion()


def _swivel(arm_obj, jp, j):
    """Bring a hinge child back into its hinge plane by twisting the (ball-joint) parent about its own axis and
    counter-rotating the child: both bones keep their world directions, so the pose reads the same, but the elbow /
    knee now bends the way it can (an arm aimed off its elbow plane otherwise bends sideways at the elbow).
    A child bent the wrong way (hyperextended) is turned onto the hyperextended side of the plane instead, where the
    hinge clamp straightens it, rather than corkscrewing the parent 180 degrees."""
    pbc = arm_obj.pose.bones[j.name]
    pbp = arm_obj.pose.bones[jp.name]
    qc = pbc.matrix_basis.to_quaternion()
    qp = pbp.matrix_basis.to_quaternion()
    d = qc @ Vector((0, 1, 0))
    p, k = j.p, j.k
    dperp = d - p * d.dot(p)
    # (nearly) straight: the plane is ill-defined, so the swivel fades out smoothly below ~15 degrees of bend
    u = max(0.0, min(1.0, (dperp.length - 0.04) / 0.22))
    fade = u * u * (3 - 2 * u)
    if fade <= 0.0:
        return
    dperp.normalize()
    e = k.cross(p).normalized()
    t = (e + k * math.tan(math.radians(j.off0))).normalized()
    psi = math.degrees(math.atan2(p.dot(dperp.cross(t)), dperp.dot(t)))
    # stay within the parent's twist budget (below); what the swivel cannot remove, the hinge clamp does
    # a child bent the wrong way (|psi| near 180) has no preferred side to turn to: taper the swivel to zero there,
    # so the choice cannot flip between frames, and let the hinge clamp straighten it
    v = max(0.0, min(1.0, (180.0 - abs(psi)) / 60.0))
    psi *= fade * v * v * (3 - 2 * v)
    tw_p, _ = swing_twist(qp)
    T = jp.s['tw'] - 2.0
    beta = max(-T, min(T, tw_p - psi)) - tw_p   # parent twist change, kept inside the parent's twist range
    psi = -beta
    if abs(psi) < 0.05:
        return
    Yp = Vector((0, 1, 0))
    for pb in (pbp, pbc):
        if pb.rotation_mode != 'QUATERNION':
            pb.rotation_mode = 'QUATERNION'
    pbp.rotation_quaternion = qp @ Quaternion(Yp, math.radians(beta))
    pbc.rotation_quaternion = Quaternion(p, math.radians(psi)) @ qc


def reset(joints):
    for j in joints:
        j.prev_t = None
        j.prev_tw = None
        j.prev_fl = None


def clamp_pose(arm_obj, joints, update, swivel=True):
    """Soft-clamp every joint of the current pose, parents first. update() refreshes pose matrices (needed only before
    a detached joint, whose anatomical parent's pose is read)."""
    n = 0
    byname = {j.name: j for j in joints}
    for j in joints:
        jp = byname.get(j.parent)
        if swivel and j.s['kind'] == 'hinge' and jp is not None and jp.s['kind'] == 'cone' and not j.detached and not jp.detached:
            _swivel(arm_obj, jp, j)
    for j in joints:
        if j.detached:
            update()
        q = rel_q(arm_obj, j)
        q2 = j.clamp(q)
        if abs(abs(q2.dot(q)) - 1.0) > 1e-9:
            set_rel_q(arm_obj, j, q2)
            n += 1
    return n
