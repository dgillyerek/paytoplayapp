"""Battle deaths for the creature rigs. usage: blender -b --python creatures.py -- OUT NAME [render] [install]"""
import os
import shutil
import sys

sys.path.insert(0, os.path.dirname(__file__))
import importlib
import deathlib
importlib.reload(deathlib)
from deathlib import K, Death, Rig, render_sheet

A = r'C:\Development\paytoplayapp\.claude\worktrees\death-animation\Assets\ThemePack\fantasy_kingdom_a\art'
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
NF_SIDE = {'upperarm.L': (0.35, 0, -0.94), 'forearm.L': (0.3, 0, -0.95), 'hand.L': (0.5, 0, -0.85),
           'upperarm.R': (0.15, 0, -0.99), 'forearm.R': (0.45, 0, -0.9), 'hand.R': (0.6, 0, -0.8),
           'thigh.L': (-0.1, 0, -1), 'shin.L': (-0.5, 0, -0.87), 'foot.L': (0.2, 0, -0.98),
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
SPECS['ashwyrm'] = dict(
    rig=A + r'\enemies\3d\ashwyrm\ASHWYRM_blenderig.fbx', stance=A + r'\enemies\3d\ashwyrm\ASHWYRM_blenderig_attack.fbx', frame=0,
    dest=A + r'\enemies\3d\ashwyrm\ASHWYRM_blenderig_dying.fbx', prefix='', roots=['root'], href='spine',
    lag={'wing_arm.L': 3, 'wing_arm.R': 3, 'wing_f1.L': 5, 'wing_f1.R': 5, 'tail_03': 3, 'tail_04': 4, 'tail_05': 5, 'tail_06': 6},
    keys=[
        K(0),
        K(6, 'out', tilt=[('L', -16)], root=(-0.04, 0, 0.04), rot=AW_FLARE),
        K(14, tilt=[('L', -20)], root=(-0.14, 0, 0.02), rot=merge(AW_FLARE, both('wing_arm', 'F', 45))),
        K(20, tilt=[('L', -26)], root=(-0.22, 0, -0.04), rot=merge(both('wing_arm', 'F', 25), both('wing_root', 'F', 5))),
        K(34, 'in', tilt=[('L', -86), ('F', -18)], root=(-0.75, 0.1, -0.7), rot=AW_SPRAWL, aim=AW_LIMP, down=True),
        K(38, 'out', tilt=[('L', -80), ('F', -20)], root=(-0.76, 0.1, -0.68), rot=merge(AW_SPRAWL, both('wing_arm', 'F', 18)), aim=AW_LIMP, down=True),
        K(56, tilt=[('L', -88), ('F', -26)], root=(-0.77, 0.12, -0.7), rot=merge(AW_SPRAWL, both('wing_arm', 'F', 4)), aim=AW_LIMP, down=True),
    ])

# ------------------------------------------------------------------------------------------------------ Emberfang
# The hero dragon does not crash: a last roar to the sky with the wings half raised, then the legs give slowly, the
# body sinks onto its belly, the wings fold down over its sides, it settles a little onto its right side and the long
# neck comes down to the ground last.
EF_NECK_UP = merge({('neck_01', 'L'): -18, ('neck_02', 'L'): -16, ('neck_03', 'L'): -12, ('head', 'L'): -10, ('jaw', 'L'): 30})
EF_NECK_DOWN = merge({('neck_01', 'L'): 18, ('neck_02', 'L'): 16, ('neck_03', 'L'): 10, ('head', 'L'): 8, ('jaw', 'L'): 8,
                      ('neck_01', 'F'): 10, ('neck_02', 'F'): 12, ('neck_03', 'F'): 10})
EF_LEGS_DOWN = {'upperarm.L': (0.3, 0.2, -0.95), 'forearm.L': (1, 0.1, -0.1), 'hand.L': (1, 0.1, -0.1),
                'upperarm.R': (0.3, -0.2, -0.95), 'forearm.R': (1, -0.1, -0.1), 'hand.R': (1, -0.1, -0.1),
                'thigh.L': (0.7, 0.3, -0.6), 'shin.L': (-1, 0.1, -0.2), 'foot.L': (0.6, 0, -0.5),
                'thigh.R': (0.7, -0.3, -0.6), 'shin.R': (-1, -0.1, -0.2), 'foot.R': (0.6, 0, -0.5)}
EF_TAIL = {('tail_0%d' % i, 'U'): 8 for i in range(2, 9)}
SPECS['emberfang'] = dict(
    rig=A + r'\heroes\3d\emberfang\EMBERFANG_dragonrig.fbx', stance=A + r'\heroes\3d\emberfang\EMBERFANG_blenderig_attack.fbx', frame=0,
    dest=A + r'\heroes\3d\emberfang\EMBERFANG_dragonrig_dying.fbx', prefix='', roots=['root'], href='hips',
    lag={'neck_01': 4, 'neck_02': 6, 'neck_03': 8, 'head': 10, 'jaw': 10, 'wing_arm.L': 3, 'wing_arm.R': 3, 'wing_forearm.L': 5, 'wing_forearm.R': 5,
         'tail_04': 3, 'tail_05': 4, 'tail_06': 5, 'tail_07': 6, 'tail_08': 7},
    keys=[
        K(0),
        K(8, 'out', tilt=[('L', -8)], root=(0, 0, 0.05), rot=merge(EF_NECK_UP, both('wing_arm', 'F', 30))),
        K(20, tilt=[('L', -10)], root=(0, 0, 0.06), rot=merge(EF_NECK_UP, both('wing_arm', 'F', 38), {('jaw', 'L'): 40})),
        K(30, tilt=[('L', 2)], root=(0, 0, -0.1), rot=merge({('neck_01', 'L'): 4, ('head', 'L'): 4, ('jaw', 'L'): 12}, both('wing_arm', 'F', 10))),
        K(44, 'in', tilt=[('L', 4)], root=(0, 0, -0.55), rot=merge({('neck_01', 'L'): 8, ('neck_02', 'L'): 4, ('jaw', 'L'): 8},
                                                                    both('wing_arm', 'F', -15), both('wing_forearm', 'F', -10), EF_TAIL),
          aim=EF_LEGS_DOWN, down=True),
        K(48, 'out', tilt=[('L', 5)], root=(0, 0, -0.52), rot=merge({('neck_01', 'L'): 8, ('neck_02', 'L'): 4, ('jaw', 'L'): 8},
                                                                     both('wing_arm', 'F', -12), both('wing_forearm', 'F', -10), EF_TAIL),
          aim=EF_LEGS_DOWN, down=True),
        K(64, tilt=[('L', 4), ('F', 30)], root=(0, -0.1, -0.58), rot=merge(EF_NECK_DOWN, both('wing_arm', 'F', -22), both('wing_forearm', 'F', -16), EF_TAIL),
          aim=EF_LEGS_DOWN, down=True),
        K(80, tilt=[('L', 4), ('F', 34)], root=(0, -0.1, -0.58), rot=merge(EF_NECK_DOWN, both('wing_arm', 'F', -24), both('wing_forearm', 'F', -18), EF_TAIL,
                                                                            {('jaw', 'L'): 4}),
          aim=EF_LEGS_DOWN, down=True),
    ])

# ----------------------------------------------------------------------------------------------------- Stormcrest
# One faltering wingbeat: the wings heave up and slam down, the legs fold, it pitches forward onto its chest and
# skids down flat, both wings falling open low over the ground, the neck limp and turned aside.
# (This rig's .L side sits on -X: the same F-axis turn raises one wing and lowers the other.)
SC_UP = {('wing_arm.L', 'F'): -45, ('wing_arm.R', 'F'): 45}
SC_DOWN = {('wing_arm.L', 'F'): 30, ('wing_arm.R', 'F'): -30}
# Front legs: on this rig thigh is a short sideways (clavicle-like) bone, shin the upper leg and foot the long lower
# leg, so the fold is on shin / foot / toe: tucked flat under the chest.
SC_LEGS = {'shin.L': (-1, 0, -0.25), 'foot.L': (1, 0, -0.15), 'toe.L': (1, 0, 0.1),
           'shin.R': (-1, 0, -0.25), 'foot.R': (1, 0, -0.15), 'toe.R': (1, 0, 0.1),
           'hind_thigh.L': (0.85, 0.1, -0.5), 'hind_shin.L': (-1, 0, -0.15), 'hind_foot.L': (0.6, 0, -0.1),
           'hind_thigh.R': (0.85, -0.1, -0.5), 'hind_shin.R': (-1, 0, -0.15), 'hind_foot.R': (0.6, 0, -0.1)}
SC_NECK_LIMP = {('neck', 'L'): 30, ('neck_02', 'L'): 25, ('head', 'L'): 15, ('neck', 'F'): -20}
SC_NECK_DOWN = {('neck', 'L'): 55, ('neck_02', 'L'): 40, ('head', 'L'): 25, ('neck', 'F'): -45}
SPECS['stormcrest'] = dict(
    rig=A + r'\heroes\3d\stormcrest\STORMCREST_blenderig.fbx', stance=A + r'\heroes\3d\stormcrest\STORMCREST_blenderig_attack.fbx', frame=0,
    dest=A + r'\heroes\3d\stormcrest\STORMCREST_blenderig_dying.fbx', prefix='', roots=['root'], href='spine',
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
        K(46, 'in', tilt=[('L', 12)], root=(0.42, 0, -0.75), rot=merge({('wing_arm.L', 'F'): 12, ('wing_arm.R', 'F'): -12}, SC_NECK_DOWN), aim=SC_LEGS, down=True),
        K(50, 'out', tilt=[('L', 9)], root=(0.43, 0, -0.73), rot=merge({('wing_arm.L', 'F'): 16, ('wing_arm.R', 'F'): -16}, SC_NECK_DOWN), aim=SC_LEGS, down=True),
        K(66, tilt=[('L', 10), ('F', 8)], root=(0.43, 0, -0.75), rot=merge({('wing_arm.L', 'F'): 10, ('wing_arm.R', 'F'): -12}, SC_NECK_DOWN, {('neck', 'F'): -55}), aim=SC_LEGS, down=True),
    ])

s = SPECS[name]
rig = Rig(s['rig'], stance_fbx=s['stance'], stance_frame=s['frame'], prefix=s.get('prefix', 'mixamorig:'), bones=s.get('bones'),
          roots=s.get('roots'), href=s.get('href'))
d = Death(rig, 'dying', s['keys'], lag=s['lag'])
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
