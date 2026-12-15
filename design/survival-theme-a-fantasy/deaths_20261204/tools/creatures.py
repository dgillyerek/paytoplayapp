"""Battle deaths for the creature rigs. usage: blender -b --python creatures.py -- OUT NAME [render] [install]"""
import os
import shutil
import sys

sys.path.insert(0, os.path.dirname(__file__))
import importlib
import deathlib
importlib.reload(deathlib)
from deathlib import K, Death, Rig, render_sheet

A = os.environ.get('DEATH_ART', r'C:\Development\paytoplayapp\.claude\worktrees\death-animation\Assets\ThemePack\fantasy_kingdom_a\art')
args = sys.argv[sys.argv.index('--') + 1:]
out = args[0]
name = args[1]
render = 'render' in args
install = 'install' in args


def merge(*ds):
    o = {}
    for d in ds:
        o.update(d)
    return o


def both(bone, ax, deg, mirror=True):
    """The same turn on a .L / .R pair; mirrored axes turn the other way on the other side."""
    return {(bone + '.L', ax): deg, (bone + '.R', ax): -deg if mirror else deg}


def chain(prefix, n, ax, deg, start=1):
    return {('%s%02d' % (prefix, i), ax): deg for i in range(start, start + n)}


SPECS = {}

# ------------------------------------------------------------------------------------------------------ Nightfang
# The wolf yelps and rears, its front legs fold, then the hind legs, it lies a moment on its belly and rolls onto its
# side, legs out, head down, tail limp.
NF_SPHINX = {'upperarm.L': (0.2, 0, -1), 'forearm.L': (1, 0, -0.15), 'hand.L': (1, 0, -0.1),
             'upperarm.R': (0.2, 0, -1), 'forearm.R': (1, 0, -0.15), 'hand.R': (1, 0, -0.1),
             'thigh.L': (0.55, 0.1, -0.83), 'shin.L': (-1, 0.05, -0.2), 'foot.L': (0.6, 0, -0.5),
             'thigh.R': (0.55, -0.1, -0.83), 'shin.R': (-1, -0.05, -0.2), 'foot.R': (0.6, 0, -0.5)}
# v3: the top foreleg was dead straight (stiff, cartoon rigor); a relaxed elbow is a little flexed, the paw curls back
# On its side (L side up) the top legs droop onto the lower ones: body -L is world down there.
NF_SIDE = {'upperarm.L': (0.1, -0.35, -0.93), 'forearm.L': (0.55, -0.3, -0.78), 'hand.L': (0.42, -0.3, -0.86),
           'upperarm.R': (0.15, 0, -0.99), 'forearm.R': (0.45, 0, -0.9), 'hand.R': (0.6, 0, -0.8),
           'thigh.L': (-0.1, -0.35, -0.93), 'shin.L': (-0.5, -0.3, -0.81), 'foot.L': (0.2, -0.3, -0.93),
           'thigh.R': (0.15, 0, -0.99), 'shin.R': (-0.35, 0, -0.94), 'foot.R': (0.35, 0, -0.94)}
NF_TAIL_LIMP = {'tail_01': (-0.85, 0, -0.5), 'tail_02': (-0.95, 0, -0.3), 'tail_03': (-1, 0, -0.1), 'tail_04': (-1, 0.1, 0), 'tail_05': (-1, 0.2, 0)}
SPECS['nightfang'] = dict(
    rig=A + r'\enemies\3d\nightfang\NIGHTFANG_blenderig.fbx', stance=A + r'\enemies\3d\nightfang\NIGHTFANG_blenderig_attack.fbx', frame=0,
    dest=A + r'\enemies\3d\nightfang\NIGHTFANG_blenderig_dying.fbx', prefix='', roots=['root'], href='chest',
    lag={'neck': 2, 'head': 3, 'jaw': 4, 'tail_01': 3, 'tail_02': 4, 'tail_03': 5, 'tail_04': 6, 'tail_05': 7},
    keys=[
        K(0),
        K(4, 'out', tilt=[('L', -12)], root=(0, 0, 0.03), rot={('neck', 'L'): -25, ('head', 'L'): -12, ('jaw', 'L'): 25, ('tail_01', 'L'): -20}),
        K(10, tilt=[('L', -5)], root=(0, 0, -0.06), rot={('neck', 'L'): -10, ('head', 'L'): -4, ('jaw', 'L'): 15}),
        K(18, 'in', tilt=[('L', 14)], root=(0.05, 0, -0.32), rot={('neck', 'L'): 30, ('head', 'L'): 10, ('jaw', 'L'): 10},
          aim={k: v for k, v in NF_SPHINX.items() if 'arm' in k or 'hand' in k}),
        K(26, 'in', tilt=[('L', 4)], root=(0.05, 0, -0.55), rot={('neck', 'L'): 26, ('head', 'L'): 14, ('jaw', 'L'): 8},
          aim=merge(NF_SPHINX, NF_TAIL_LIMP), down=True),
        K(30, 'out', tilt=[('L', 6)], root=(0.05, 0, -0.52), rot={('neck', 'L'): 30, ('head', 'L'): 18, ('jaw', 'L'): 6},
          aim=merge(NF_SPHINX, NF_TAIL_LIMP), down=True),
        K(42, 'in', tilt=[('F', 88)], root=(0.05, -0.1, -0.55), rot={('neck', 'L'): 20, ('neck', 'F'): 25, ('head', 'L'): 10, ('jaw', 'L'): 18},
          aim=merge(NF_SIDE, NF_TAIL_LIMP), down=True),
        K(46, 'out', tilt=[('F', 82)], root=(0.05, -0.1, -0.54), rot={('neck', 'L'): 18, ('neck', 'F'): 30, ('head', 'L'): 8, ('jaw', 'L'): 20},
          aim=merge(NF_SIDE, NF_TAIL_LIMP), down=True),
        K(64, tilt=[('F', 90)], root=(0.05, -0.1, -0.55), rot={('neck', 'L'): 18, ('neck', 'F'): 34, ('head', 'L'): 8, ('jaw', 'L'): 22},
          aim=merge(NF_SIDE, NF_TAIL_LIMP), down=True),
    ])

# -------------------------------------------------------------------------------------------------------- Ashwyrm
# Rears back with a roar, wings flaring wide, staggers, and topples over backward, wings sprawled, rolling a little
# onto its left side.
AW_FLARE = merge(both('wing_arm', 'F', 35), both('wing_root', 'F', 10))
AW_SPRAWL = merge(both('wing_arm', 'F', 10), both('wing_root', 'F', -5))
AW_LIMP = {'thigh.L': (0.7, 0.1, -0.7), 'shin.L': (-0.6, 0, -0.8), 'thigh.R': (0.6, -0.1, -0.8), 'shin.R': (-0.7, 0, -0.7),
           'upperarm.L': (0.6, 0.4, -0.7), 'forearm.L': (0.9, 0.2, -0.3), 'upperarm.R': (0.6, -0.4, -0.7), 'forearm.R': (0.9, -0.2, -0.3),
           # On its back the tail lies along the ground toward its feet (body down), curling at the end; body forward
           # points up then, so a backward-pointing tail would stab the floor and prop the body up on it.
           'tail_01': (0.05, 0, -1), 'tail_02': (0.06, 0.1, -1), 'tail_03': (0.06, 0.3, -0.95), 'tail_04': (0.06, 0.6, -0.8),
           'tail_05': (0.06, 0.9, -0.4), 'tail_06': (0.06, 1, 0.1)}
# v2 (2026-12-06): the hit snaps it back on frame 3 (head up, wings jerk open), it rears and roars with the wings
# flared for a short beat (f6-13, v1 hung there for 20 frames), staggers back, starts to go over (f20-25 the topple
# accelerates through a mid key instead of one long blend), slams onto its back and left side on f30, bounces, and
# the wings slap down a beat after the body (lag), then settle.
# Derek 2026-12-14: face down on its chest. aim is body frame turned with the root: pitched ~80 forward, body -U points
# backward along the ground, so the tail (along -U) trails behind; limbs fold under/beside the body.
AW_FRONT = {'thigh.L': (-0.6, 0.15, -0.8), 'shin.L': (-0.9, 0.1, -0.4), 'thigh.R': (-0.6, -0.15, -0.8), 'shin.R': (-0.9, -0.1, -0.4),
            'upperarm.L': (-0.3, 0.5, -0.8), 'forearm.L': (0.3, 0.6, -0.75), 'upperarm.R': (-0.3, -0.5, -0.8), 'forearm.R': (0.3, -0.6, -0.75),
            'tail_01': (0.0, 0, -1), 'tail_02': (0.0, 0.05, -1), 'tail_03': (0.0, 0.12, -0.99), 'tail_04': (0.0, 0.25, -0.97),
            'tail_05': (0.0, 0.45, -0.89), 'tail_06': (0.0, 0.7, -0.7)}
SPECS['ashwyrm'] = dict(
    rig=A + r'\enemies\3d\ashwyrm\ASHWYRM_blenderig.fbx', stance=A + r'\enemies\3d\ashwyrm\ASHWYRM_blenderig_attack.fbx', frame=0,
    dest=A + r'\enemies\3d\ashwyrm\ASHWYRM_blenderig_dying.fbx', prefix='', roots=['root'], href='spine',
    lag={'wing_arm.L': 3, 'wing_arm.R': 3, 'wing_f1.L': 5, 'wing_f1.R': 5, 'tail_03': 3, 'tail_04': 4, 'tail_05': 5, 'tail_06': 6},
    keys=[
        K(0),
        K(3, 'out3', tilt=[('L', -12)], root=(-0.05, 0, 0.02), rot=merge(both('wing_arm', 'F', 28), both('wing_root', 'F', 8))),
        K(8, tilt=[('L', -20)], root=(-0.1, 0, 0.05), rot=merge(AW_FLARE, both('wing_arm', 'F', 45))),
        K(13, tilt=[('L', -24)], root=(-0.16, 0, 0.03), rot=merge(AW_FLARE, both('wing_arm', 'F', 42))),
        K(19, 'in', tilt=[('L', -32)], root=(-0.26, 0, -0.06), rot=merge(both('wing_arm', 'F', 25), both('wing_root', 'F', 5))),
        # Derek 2026-12-14: "he should probably fall forwards. backwards it looks like the tail would be in the way". The rear
        # and roar stay; from the stagger he comes forward off the rear, the legs give and he pitches FORWARD, chest and head
        # down (impact f30), bounces once, the wings slap down a beat later and settle. No side roll. Tail trails behind.
        K(24, 'lin', tilt=[('L', 12)], root=(-0.05, 0, -0.2), rot=merge(both('wing_arm', 'F', 30), both('wing_root', 'F', 6), {('neck', 'L'): 10})),
        K(30, 'in', tilt=[('L', 78)], root=(0.3, 0, -0.7), rot=merge(AW_SPRAWL, {('neck', 'L'): 16}), aim=AW_FRONT, down=True),
        K(33, 'out', tilt=[('L', 71)], root=(0.32, 0, -0.66), rot=merge(AW_SPRAWL, both('wing_arm', 'F', 20), {('neck', 'L'): 10}), aim=AW_FRONT, down=True),
        K(38, 'io', tilt=[('L', 80)], root=(0.33, 0, -0.7), rot=merge(AW_SPRAWL, both('wing_arm', 'F', 2), {('neck', 'L'): 14}), aim=AW_FRONT, down=True),
        K(44, tilt=[('L', 78)], root=(0.33, 0, -0.7), rot=merge(AW_SPRAWL, both('wing_arm', 'F', 5), {('neck', 'L'): 14}), aim=AW_FRONT, down=True),
        K(56, tilt=[('L', 79)], root=(0.33, 0, -0.7), rot=merge(AW_SPRAWL, both('wing_arm', 'F', 4), {('neck', 'L'): 14}), aim=AW_FRONT, down=True),
    ])

# ------------------------------------------------------------------------------------------------------ Emberfang
# The hero dragon does not crash: a last roar to the sky with the wings half raised, then the legs give slowly, the
# body sinks onto its belly, the wings fold down over its sides, it settles a little onto its right side and the long
# neck comes down to the ground last.
EF_NECK_UP = merge({('neck_01', 'L'): -18, ('neck_02', 'L'): -16, ('neck_03', 'L'): -12, ('head', 'L'): -10, ('jaw', 'L'): 30})
EF_NECK_DOWN = merge({('neck_01', 'L'): 18, ('neck_02', 'L'): 16, ('neck_03', 'L'): 10, ('head', 'L'): 8, ('jaw', 'L'): 8,
                      ('neck_01', 'F'): 10, ('neck_02', 'F'): 12, ('neck_03', 'F'): 10})
def ef_pair(d):
    """{'bone': (f,l,u)} for the .L side -> the same direction for both sides (l mirrored on .R)."""
    o = {}
    for b, (f, l, u) in d.items():
        o[b + '.L'] = (f, l, u)
        o[b + '.R'] = (f, -l, u)
    return o
# v3 (2026-12-07): every leg direction below is a pose a real quadruped can hold (gen/limits.py: elbow and stifle
# hinge one way only, the carpus tucks back, the hock folds forward), so the joint limits never have to fight the
# keys. v2 asked for poses the limbs could not reach while the body sank 0.55 H; the floor pass then threw the front
# legs up through the shoulders (upper arm pointing at the sky, the "broken" look).
# 1. buckle: the front legs give first: elbows drive back, the carpus knuckles over and the chest drops onto it.
EF_KNUCKLE = ef_pair({'upperarm': (-0.55, 0.18, -0.82), 'forearm': (0.72, 0.08, -0.69), 'hand': (-0.88, 0.08, -0.47)})
# 2. down on the belly: front legs folded under the chest (upper arm back, forearm forward along the ground, paw
#    flat), hind legs folded like a lying cat (thigh forward along the flank, shin back on the ground, hock folded,
#    metatarsus and toes flat forward).
EF_FRONT_DOWN = ef_pair({'upperarm': (-0.78, 0.2, -0.6), 'forearm': (0.93, 0.1, -0.36), 'hand': (0.95, 0.14, -0.28)})
EF_HIND_DOWN = ef_pair({'thigh': (0.74, 0.3, -0.6), 'shin': (-0.94, 0.12, -0.32), 'foot': (0.9, 0.18, -0.4),
                        'toe': (0.96, 0.22, -0.16)})
EF_LEGS_DOWN = merge(EF_FRONT_DOWN, EF_HIND_DOWN)
# 3. settled a little onto its right side: the underside legs flatten out along the ground (rolling turns any
#    outward splay into the floor and props the body up), the top legs stay folded and relaxed.
EF_LEGS_LIE = merge(EF_LEGS_DOWN, {
    'upperarm.R': (-0.86, -0.18, -0.47), 'forearm.R': (0.97, -0.08, -0.22), 'hand.R': (0.98, -0.1, -0.12),
    'thigh.R': (0.85, -0.24, -0.46), 'shin.R': (-0.97, -0.08, -0.22), 'foot.R': (0.92, -0.14, -0.36), 'toe.R': (0.99, -0.1, 0.0),
    'hand.L': (0.9, 0.1, -0.42), 'toe.L': (0.98, 0.16, -0.1)})
EF_TAIL = {('tail_0%d' % i, 'U'): 8 for i in range(2, 9)}
# v2 (2026-12-06): the hero dragon still does not crash, but it no longer stands frozen for 30 frames. The hit jolts
# it on frame 4, it throws a last roar to the sky (peak f12-18), the front legs buckle first (f26, chest dips), then
# the hind legs (belly hits on f36 with a small rebound), the wings fold down over its sides a beat after the body,
# it rolls a little onto its right side and the long neck comes down to the ground last (f60), then holds.
SPECS['emberfang'] = dict(
    rig=A + r'\heroes\3d\emberfang\EMBERFANG_dragonrig.fbx', stance=A + r'\heroes\3d\emberfang\EMBERFANG_blenderig_attack.fbx', frame=0,
    dest=A + r'\heroes\3d\emberfang\EMBERFANG_dragonrig_dying.fbx', prefix='', roots=['root'], href='hips',
    # v3: the folded legs carry the body, so they stay on their keys (no limp spring, no floor 'settle' turning them
    # up out of the fold: that is what threw the thighs forward and the paws toes-up in the first v3 pass)
    death=dict(skip=tuple('%s.%s' % (b, s) for b in ('upperarm', 'forearm', 'hand', 'thigh', 'shin', 'foot', 'toe') for s in 'LR')),
    lag={'neck_01': 3, 'neck_02': 5, 'neck_03': 7, 'head': 8, 'jaw': 8, 'wing_arm.L': 3, 'wing_arm.R': 3, 'wing_forearm.L': 5, 'wing_forearm.R': 5, 'tail_04': 3, 'tail_05': 4, 'tail_06': 5, 'tail_07': 6, 'tail_08': 7},
    keys=[
        K(0),
        K(4, 'out3', tilt=[('L', -6)], root=(-0.03, 0, 0.02), rot=merge({('neck_01', 'L'): -8, ('head', 'L'): -14, ('jaw', 'L'): 18}, both('wing_arm', 'F', 18))),
        K(12, tilt=[('L', -10)], root=(0, 0, 0.06), rot=merge(EF_NECK_UP, both('wing_arm', 'F', 36), {('jaw', 'L'): 40})),
        K(18, tilt=[('L', -9)], root=(0, 0, 0.05), rot=merge(EF_NECK_UP, both('wing_arm', 'F', 34), {('jaw', 'L'): 36})),
        # front legs buckle first: the chest dips
        K(26, 'in', tilt=[('L', 12)], root=(0.03, 0, -0.22), rot=merge({('neck_01', 'L'): 6, ('head', 'L'): 6, ('jaw', 'L'): 14}, both('wing_arm', 'F', 0)),
          aim=EF_KNUCKLE),
        # then the hind legs: belly impact
        K(36, 'in', tilt=[('L', 4)], root=(0, 0, -0.55), rot=merge({('neck_01', 'L'): 8, ('neck_02', 'L'): 4, ('jaw', 'L'): 8},
                                                                    both('wing_arm', 'F', -10), both('wing_forearm', 'F', -8), EF_TAIL),
          aim=EF_LEGS_DOWN, down=True),
        K(39, 'out', tilt=[('L', 6)], root=(0, 0, -0.51), rot=merge({('neck_01', 'L'): 8, ('neck_02', 'L'): 4, ('jaw', 'L'): 8},
                                                                     both('wing_arm', 'F', -16), both('wing_forearm', 'F', -12), EF_TAIL),
          aim=EF_LEGS_DOWN, down=True),
        K(44, tilt=[('L', 4)], root=(0, 0, -0.55), rot=merge({('neck_01', 'L'): 10, ('neck_02', 'L'): 6, ('jaw', 'L'): 8},
                                                             both('wing_arm', 'F', -30), both('wing_forearm', 'F', 10), EF_TAIL),
          aim=EF_LEGS_DOWN, down=True),
        # rolls onto its right side, the neck comes down last
        K(60, tilt=[('L', 4), ('F', 12)], root=(0, -0.1, -0.58), rot=merge(EF_NECK_DOWN, both('wing_arm', 'F', -40), both('wing_forearm', 'F', 16), EF_TAIL),
          aim=EF_LEGS_LIE, down=True),
        K(80, tilt=[('L', 4), ('F', 14)], root=(0, -0.1, -0.58), rot=merge(EF_NECK_DOWN, both('wing_arm', 'F', -44), both('wing_forearm', 'F', 18), EF_TAIL,
                                                                            {('jaw', 'L'): 4}),
          aim=EF_LEGS_LIE, down=True),
    ])

# ----------------------------------------------------------------------------------------------------- Stormcrest
# One faltering wingbeat: the wings heave up and slam down, the legs fold, it pitches forward onto its chest and
# skids down flat, both wings falling open low over the ground, the neck limp and turned aside.
# (This rig's .L side sits on -X: the same F-axis turn raises one wing and lowers the other.)
SC_UP = {('wing_arm.L', 'F'): -45, ('wing_arm.R', 'F'): 45}
SC_DOWN = {('wing_arm.L', 'F'): 30, ('wing_arm.R', 'F'): -30}
# Front legs: on this rig thigh is a short sideways (clavicle-like) bone, shin the upper leg and foot the long lower
# leg, so the fold is on shin / foot / toe: tucked flat under the chest.
# v3: eagle front legs as a sitting bird's: upper leg back-down from the shoulder, the tarsus folded forward flat on
# the ground, talons forward (v2 swung the upper leg 150 deg back and bent the intertarsal joint ~176 deg)
SC_LEGS = {'shin.L': (-0.72, -0.15, -0.68), 'foot.L': (0.97, -0.1, -0.2), 'toe.L': (1, -0.05, 0.02),
           'shin.R': (-0.72, 0.15, -0.68), 'foot.R': (0.97, 0.1, -0.2), 'toe.R': (1, 0.05, 0.02),
           'hind_thigh.L': (0.85, -0.42, -0.3), 'hind_shin.L': (-0.95, -0.2, -0.15), 'hind_foot.L': (0.6, -0.12, -0.1),
           'hind_thigh.R': (0.85, 0.42, -0.3), 'hind_shin.R': (-0.95, 0.2, -0.15), 'hind_foot.R': (0.6, 0.12, -0.1),
           # v3: hind legs folded out beside the rump like a lying lion (this rig's .L is on -X, so outward
           # is -L there), not stacked under it; hind paws flat (an unkeyed paw hung toes-down off the folded leg and propped the body up)
           'hind_toe.L': (1, -0.1, 0.02), 'hind_toe.R': (1, 0.1, 0.02)}
SC_NECK_LIMP = {('neck', 'L'): 30, ('neck_02', 'L'): 25, ('head', 'L'): 15, ('neck', 'F'): -20}
# v3: head down to the ground and aside, spread over both neck joints (each within a bird's ~80 deg)
SC_NECK_DOWN = {('neck', 'L'): 72, ('neck_02', 'L'): 95, ('head', 'L'): 50, ('neck', 'F'): -25, ('neck_02', 'F'): -20}
SPECS['stormcrest'] = dict(
    rig=A + r'\heroes\3d\stormcrest\STORMCREST_blenderig.fbx', stance=A + r'\heroes\3d\stormcrest\STORMCREST_blenderig_attack.fbx', frame=0,
    dest=A + r'\heroes\3d\stormcrest\STORMCREST_blenderig_dying.fbx', prefix='', roots=['root'], href='spine',
    # v3: folded legs stay on their keys (no limp spring / floor settle): with the hip held to its range the settle
    # turned the right hind leg's paw toes-down and the body ended propped on it
    death=dict(skip=tuple('%s.%s' % (b, s) for b in ('shin', 'foot', 'toe', 'hind_thigh', 'hind_shin', 'hind_foot', 'hind_toe') for s in 'LR')),
    lag={'neck': 2, 'neck_02': 3, 'head': 4, 'wing_forearm.L': 3, 'wing_forearm.R': 3, 'wing_hand.L': 4, 'wing_hand.R': 4, 'tail_02': 3, 'tail_03': 4, 'tail_04': 5},
    keys=[
        K(0),
        K(5, 'out', tilt=[('L', -10)], root=(0, 0, 0.03), rot={('neck', 'L'): -20, ('head', 'L'): -10}),
        K(12, tilt=[('L', -14)], root=(0, 0, 0.08), rot=merge(SC_UP, {('neck', 'L'): -15})),
        K(17, 'in', tilt=[('L', -4)], root=(0, 0, 0.02), rot=merge(SC_DOWN, {('neck', 'L'): 10})),
        K(24, tilt=[('L', 10)], root=(0.05, 0, -0.2), rot=merge({('wing_arm.L', 'F'): 10, ('wing_arm.R', 'F'): -10}, {('neck', 'L'): 20}), aim=SC_LEGS),
        K(32, 'in', tilt=[('L', 40)], root=(0.3, 0, -0.55), rot=merge({('wing_arm.L', 'F'): -10, ('wing_arm.R', 'F'): 10}, SC_NECK_LIMP), aim=SC_LEGS, down=True),
        K(36, 'out', tilt=[('L', 34)], root=(0.3, 0, -0.52), rot=merge({('wing_arm.L', 'F'): -14, ('wing_arm.R', 'F'): 14}, SC_NECK_LIMP), aim=SC_LEGS, down=True),
        # chest skids down, the rump settles, both wings fall open low over the ground, neck turned aside
        K(46, 'in', tilt=[('L', 2)], root=(0.42, 0, -0.75), rot=merge({('wing_arm.L', 'F'): -4, ('wing_arm.R', 'F'): 4}, SC_NECK_DOWN), aim=SC_LEGS, down=True),
        K(50, 'out', tilt=[('L', 0)], root=(0.43, 0, -0.73), rot=merge({('wing_arm.L', 'F'): -2, ('wing_arm.R', 'F'): 2}, SC_NECK_DOWN), aim=SC_LEGS, down=True),
        K(66, tilt=[('L', 0), ('F', 8)], root=(0.43, 0, -0.75), rot=merge({('wing_arm.L', 'F'): -5, ('wing_arm.R', 'F'): 4}, SC_NECK_DOWN, {('neck', 'F'): -35}), aim=SC_LEGS, down=True),
    ])

# ------------------------------------------------------------------------------------------------------ Vorgath
# Derek 2026-12-09 "vogarth does nothing": VORGATH_dying.fbx was a copy of Malzareth's death (a Mixamo humanoid with a Hips
# bone), which binds to none of Vorgath's bones (Bone chain, arm and leg chains rooted at the shoulders and thighs), so the
# clip played onto nothing. This is his own death on his own rig. He is hit and rocks back, head and jaw snapping up, the
# legs give, the hunched body pitches forward onto its chest, the arms and head drop and he lies still.
VG_ROOTS = ['Bone', 'mixamorig:LeftShoulder', 'mixamorig:RightShoulder', 'mixamorig:LeftUpLeg', 'mixamorig:RightUpLeg']
SPECS['vorgath'] = dict(
    rig=A + r'\preview_new_chars\vorgath\VORGATH_rig_rest.fbx', stance=A + r'\preview_new_chars\vorgath\VORGATH_idle.fbx', frame=1,
    dest=A + r'\preview_new_chars\vorgath\VORGATH_dying.fbx', prefix='', roots=VG_ROOTS, href='Bone.002',
    lag={'Bone.004': 3, 'Bone.005': 4},
    keys=[
        K(0),
        K(4, 'out', tilt=[('L', -10)], root=(-0.05, 0, 0.02), rot={('Bone.003', 'L'): -14, ('Bone.004', 'L'): -22, ('Bone.005', 'L'): 28}),
        K(10, tilt=[('L', -4)], root=(-0.08, 0, -0.1), rot={('Bone.003', 'L'): -6, ('Bone.004', 'L'): -8, ('Bone.005', 'L'): 18}),
        K(20, 'in', tilt=[('L', 18)], root=(0.0, 0, -0.35), rot={('Bone.003', 'L'): 8, ('Bone.004', 'L'): 14, ('Bone.005', 'L'): 8}, down=True),
        K(30, 'in', tilt=[('L', 46)], root=(0.12, 0, -0.62), rot={('Bone.003', 'L'): 10, ('Bone.004', 'L'): 18, ('Bone.005', 'L'): 10}, down=True),
        K(38, 'out', tilt=[('L', 62)], root=(0.2, 0, -0.72), rot={('Bone.003', 'L'): 10, ('Bone.004', 'L'): 20, ('Bone.005', 'L'): 12}, down=True),
        K(64, tilt=[('L', 64)], root=(0.21, 0, -0.73), rot={('Bone.003', 'L'): 10, ('Bone.004', 'L'): 20, ('Bone.005', 'L'): 12}, down=True),
    ])
SPECS['vorgath']['fbx_scale'] = 'FBX_SCALE_NONE'
# Derek 2026-12-14: "his neck tweak in the middle". Bone.004 is the head. Once he is down the limp simulation let the
# head swing off its keyed direction (up to ~40 deg, with a sideways twist) and it snapped round at f35-38. The head now
# stays keyed, so it follows the neck and body; the jaw (Bone.005) still moves loosely.
SPECS['vorgath']['death'] = dict(skip=('Bone.004',))
if os.sep == '/':  # running off Windows: the spec paths are written with backslashes
    for _s in SPECS.values():
        for _k in ('rig', 'stance', 'dest'):
            if _s.get(_k):
                _s[_k] = _s[_k].replace('\\', '/')
# The Emberfang and Ashwyrm rig FBXs keep their armature and mesh at object scale 100 (cm file); the death must too, or the
# clip sets the rig root to 1 and the skin, bound to the 100x rig, collapses to a hundredth of its size.
for _n in ('emberfang', 'ashwyrm'):
    SPECS[_n]['fbx_scale'] = 'FBX_SCALE_NONE'
s = SPECS[name]
rig = Rig(s['rig'], stance_fbx=s['stance'], stance_frame=s['frame'], prefix=s.get('prefix', 'mixamorig:'), bones=s.get('bones'),
          roots=s.get('roots'), href=s.get('href'))
d = Death(rig, 'dying', s['keys'], lag=s['lag'], **s.get('death', {}))
d.fbx_scale = s.get('fbx_scale', 'FBX_SCALE_ALL')
d.bake()
os.makedirs(out, exist_ok=True)
fbx = os.path.join(out, os.path.basename(s['dest']))
d.export(fbx)
if install:
    shutil.copyfile(fbx, s['dest'])
    print('DEATH installed', s['dest'])
if render:
    tag = os.path.basename(s['dest']).split('_')[0]
    render_sheet(rig, d, os.path.join(out, tag + '_dying_sheet.png'), step=6, scale=5.5)
    last = d.frames[-1]
    pick = [k['f'] for k in s['keys'] if k['f'] > 0]
    pick = [pick[len(pick) // 3], pick[(2 * len(pick)) // 3], last]
    render_sheet(rig, d, os.path.join(out, tag + '_dying_end.png'), size=480, frames=pick, views=('side', 'front', 'q'), scale=4.5)
