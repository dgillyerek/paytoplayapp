"""Battle deaths, one per humanoid fighter. usage: blender -b --python chars.py -- OUT NAME [render] [install]"""
import os
import shutil
import sys

sys.path.insert(0, os.path.dirname(__file__))
import importlib
import bpy
import deathlib
importlib.reload(deathlib)
from deathlib import K, Death, Rig, render_sheet

A = r'C:\Development\paytoplayapp\.claude\worktrees\death-animation\Assets\ThemePack\fantasy_kingdom_a\art'
args = sys.argv[sys.argv.index('--') + 1:]
out = args[0]
name = args[1]
render = 'render' in args
install = 'install' in args

PLANT = {'L': (0, 0, 0), 'R': (0, 0, 0)}


def legs_lie(lt=(0, 0, -1), ls=(0, 0, -1), rt=(0, 0, -1), rs=(0, 0, -1)):
    return {'LeftUpLeg': lt, 'LeftLeg': ls, 'RightUpLeg': rt, 'RightLeg': rs}


def merge(*ds):
    o = {}
    for d in ds:
        o.update(d)
    return o


SPECS = {}

# ---------------------------------------------------------------------------------------------------------- Lyra
LYRA_LIE = legs_lie((0.55, 0.05, -0.83), (-0.25, 0.0, -0.97), (0.3, -0.05, -0.95), (-0.45, 0.0, -0.89))
SPECS['lyra'] = dict(
    rig=A + r'\heroes\3d\lyra\LYRA_blenderig.fbx', stance=A + r'\heroes\3d\lyra\LYRA_blenderig_attack.fbx', frame=0,
    dest=A + r'\heroes\3d\lyra\LYRA_blenderig_dying.fbx',
    lag={'Head': 2, 'LeftArm': 3, 'LeftForeArm': 3, 'RightArm': 2},
    keys=[
        K(0),
        K(4, 'out', root=(-0.05, 0, 0.0), rot={('Spine', 'L'): -10, ('Spine1', 'L'): -10, ('Spine2', 'L'): -6, ('Head', 'L'): 14},
          aim={'LeftArm': (0.5, 0.6, -0.6)}, legs=PLANT),
        K(9, root=(-0.12, 0, -0.01), rot={('Spine', 'L'): -14, ('Spine1', 'L'): -10, ('Spine2', 'L'): -6, ('Head', 'L'): 10},
          aim={'LeftArm': (0.4, 0.7, -0.5)}, legs={'L': (0, 0, 0), 'R': (-0.14, 0, 0.07)}),
        K(14, root=(-0.2, 0, -0.04), rot={('Spine', 'L'): -8, ('Spine1', 'L'): -6, ('Head', 'L'): 6},
          aim={'LeftArm': (0.2, 0.6, -0.75)}, legs={'L': (0, 0, 0), 'R': (-0.3, 0, 0)}),
        K(22, root=(-0.16, 0, -0.16), rot={('Spine', 'L'): 10, ('Spine1', 'L'): 8, ('Spine2', 'L'): 4, ('Head', 'L'): 18},
          aim={'LeftArm': (0.2, 0.55, -0.8)}, legs={'L': (0, 0, 0), 'R': (-0.3, 0, 0)}),
        K(30, 'in', root=(0.12, 0, -0.52), rot={('Spine', 'L'): 14, ('Spine1', 'L'): 10, ('Spine2', 'L'): 6, ('Head', 'L'): 26},
          aim={'LeftArm': (0.15, 0.4, -0.9)}, legs={'L': (-0.02, 0, 0), 'R': (-0.3, 0, 0)}, down=True),
        K(34, 'out', root=(0.13, 0, -0.5), rot={('Spine', 'L'): 20, ('Spine1', 'L'): 14, ('Spine2', 'L'): 8, ('Head', 'L'): 30},
          aim={'LeftArm': (0.2, 0.35, -0.9)}, legs={'L': (-0.02, 0, 0), 'R': (-0.3, 0, 0)}, down=True),
        K(44, root=(0.1, 0, -0.5), rot={('Spine', 'L'): 6, ('Spine1', 'L'): 4, ('Head', 'L'): 20, ('Spine', 'F'): 6},
          aim={'LeftArm': (0.05, 0.4, -0.9)}, legs={'L': (-0.02, 0, 0), 'R': (-0.3, 0, 0)}, down=True),
        K(58, 'in', tilt=[('F', 82), ('L', 18)], root=(0.25, -0.35, -0.75), rot={('Spine', 'L'): 10, ('Head', 'F'): -20, ('Head', 'L'): 10},
          aim=merge({'LeftArm': (0.5, 0.2, -0.5)}, LYRA_LIE), down=True),
        K(62, 'out', tilt=[('F', 88), ('L', 16)], root=(0.27, -0.38, -0.78), rot={('Spine', 'L'): 12, ('Head', 'F'): -26, ('Head', 'L'): 14},
          aim=merge({'LeftArm': (0.55, 0.0, -0.45)}, LYRA_LIE), down=True),
        K(74, tilt=[('F', 90), ('L', 16)], root=(0.27, -0.38, -0.78), rot={('Spine', 'L'): 12, ('Head', 'F'): -30, ('Head', 'L'): 16},
          aim=merge({'LeftArm': (0.6, -0.1, -0.4)}, LYRA_LIE), down=True),
    ])

# --------------------------------------------------------------------------------------------------- Oakenshield
# Felled tree: the blow rocks him back, two steps can't catch it, arms fly up and he goes over flat on his back.
OAK_BACK = merge(legs_lie((0.35, -0.05, -0.94), (-0.2, 0, -0.98), (0.06, 0.05, -1), (0.06, 0.03, -1)),
                 {'LeftArm': (0.06, 0.8, 0.55), 'RightArm': (0.06, -0.75, 0.6), 'LeftForeArm': (0.06, 0.6, 0.8), 'RightForeArm': (0.06, -0.5, 0.85)})
SPECS['oakenshield'] = dict(
    rig=A + r'\heroes\3d\oakenshield\OAKENSHIELD_blenderig.fbx', stance=A + r'\heroes\3d\oakenshield\OAKENSHIELD_blenderig_attack.fbx', frame=0,
    dest=A + r'\heroes\3d\oakenshield\OAKENSHIELD_blenderig_dying.fbx',
    lag={'Head': 3, 'LeftArm': 2, 'RightArm': 2, 'LeftForeArm': 4, 'RightForeArm': 4},
    keys=[
        K(0),
        K(5, 'out', root=(-0.07, 0, -0.01), rot={('Spine', 'L'): -12, ('Spine1', 'L'): -10, ('Spine2', 'L'): -8, ('Head', 'L'): 12}, legs=PLANT),
        K(12, root=(-0.18, 0, -0.02), rot={('Spine', 'L'): -14, ('Spine1', 'L'): -12, ('Spine2', 'L'): -8, ('Head', 'L'): 8},
          legs={'L': (0, 0, 0), 'R': (-0.3, 0, 0.06)}),
        K(17, root=(-0.32, 0, -0.04), rot={('Spine', 'L'): -12, ('Spine1', 'L'): -10, ('Head', 'L'): 6},
          aim={'LeftArm': (0.55, 0.6, 0.3), 'RightArm': (0.6, -0.55, 0.35)}, legs={'L': (-0.25, 0, 0.08), 'R': (-0.36, 0, 0)}),
        K(23, tilt=[('L', -16)], root=(-0.45, 0, -0.06), rot={('Spine', 'L'): -8, ('Head', 'L'): 14},
          aim={'LeftArm': (0.6, 0.55, 0.55), 'RightArm': (0.65, -0.5, 0.55)}, legs={'L': (-0.5, 0, 0), 'R': (-0.38, 0, 0)}),
        K(37, 'in', tilt=[('L', -88)], root=(-1.25, 0, -0.85), rot={('Head', 'L'): 20},
          aim=merge(OAK_BACK, {'LeftArm': (0.3, 0.8, 0.5), 'RightArm': (0.3, -0.75, 0.55)}), down=True),
        K(41, 'out', tilt=[('L', -82)], root=(-1.27, 0, -0.84), rot={('Head', 'L'): 6}, aim=OAK_BACK, down=True),
        K(47, 'io', tilt=[('L', -90)], root=(-1.28, 0, -0.86), rot={('Head', 'L'): -4, ('Head', 'U'): 20}, aim=OAK_BACK, down=True),
        K(64, tilt=[('L', -90)], root=(-1.28, 0, -0.86), rot={('Head', 'L'): -6, ('Head', 'U'): 32}, aim=OAK_BACK, down=True),
    ])

# --------------------------------------------------------------------------------------------------------- Rowan
# Spun by a blow to the right shoulder: he wheels to his left, stumbles, and crumples onto his left side, curled.
ROWAN_CURL = merge(legs_lie((0.75, 0, -0.65), (-0.6, 0, -0.8), (0.55, 0, -0.83), (-0.75, 0, -0.66)),
                   {'LeftArm': (0.85, -0.1, -0.5), 'RightArm': (0.7, 0.2, -0.65), 'RightForeArm': (0.3, 0.9, -0.3)})
SPECS['rowan'] = dict(
    rig=A + r'\heroes\3d\rowan\ROWAN_blenderig.fbx', stance=A + r'\heroes\3d\rowan\ROWAN_blenderig_attack.fbx', frame=0,
    dest=A + r'\heroes\3d\rowan\ROWAN_blenderig_dying.fbx',
    lag={'Head': 2, 'LeftArm': 2, 'RightArm': 3, 'RightForeArm': 4},
    keys=[
        K(0),
        K(4, 'out', root=(-0.04, 0.03, 0), rot={('Spine', 'U'): 18, ('Spine1', 'U'): 14, ('Spine2', 'U'): 10, ('Spine1', 'L'): -8, ('Head', 'U'): -10},
          aim={'RightArm': (-0.3, -0.75, 0.2)}, legs=PLANT),
        K(10, tilt=[('U', 55)], root=(-0.06, 0.08, -0.03), rot={('Spine', 'U'): 14, ('Spine1', 'U'): 10, ('Spine1', 'L'): 4, ('Head', 'L'): 10},
          aim={'RightArm': (-0.2, -0.85, -0.2)}, legs={'L': (0.0, 0.02, 0), 'R': (0.14, 0.2, 0.08)}),
        K(16, tilt=[('U', 95)], root=(-0.1, 0.14, -0.12), rot={('Spine', 'L'): 14, ('Spine1', 'L'): 10, ('Head', 'L'): 18},
          aim={'RightArm': (0.2, -0.6, -0.7), 'LeftArm': (0.3, 0.5, -0.8)}, legs={'L': (0.02, 0.05, 0), 'R': (0.22, 0.36, 0)}),
        K(23, 'in', tilt=[('U', 105)], root=(-0.08, 0.18, -0.45), rot={('Spine', 'L'): 22, ('Spine1', 'L'): 14, ('Head', 'L'): 24},
          aim={'RightArm': (0.4, -0.3, -0.85), 'LeftArm': (0.5, 0.4, -0.75)}, legs={'L': (0.02, 0.05, 0), 'R': (0.22, 0.36, 0)}, down=True),
        K(33, 'in', tilt=[('F', -84), ('U', 110)], root=(-0.25, 0.45, -0.8), rot={('Spine', 'L'): 26, ('Spine1', 'L'): 18, ('Head', 'L'): 20, ('Head', 'F'): 12},
          aim=ROWAN_CURL, down=True),
        K(37, 'out', tilt=[('F', -80), ('U', 110)], root=(-0.26, 0.47, -0.79), rot={('Spine', 'L'): 28, ('Spine1', 'L'): 18, ('Head', 'L'): 26, ('Head', 'F'): 16},
          aim=ROWAN_CURL, down=True),
        K(56, tilt=[('F', -88), ('U', 110)], root=(-0.26, 0.48, -0.8), rot={('Spine', 'L'): 30, ('Spine1', 'L'): 20, ('Head', 'L'): 30, ('Head', 'F'): 20},
          aim=ROWAN_CURL, down=True),
    ])

# ----------------------------------------------------------------------------------------------------- Bonequill
# The skeleton archer comes apart at the knees: a jolt, a shudder, a straight drop into a kneeling heap, and the
# torso slumps over to his left.
BQ_HEAP = merge(legs_lie((0.95, 0.1, -0.2), (-0.95, 0.05, -0.25), (0.9, -0.15, -0.3), (-0.95, -0.05, -0.2)),
                {'LeftArm': (0.4, 0.3, -0.85), 'RightArm': (0.65, -0.1, -0.75), 'LeftForeArm': (0.8, 0.0, -0.6)})
SPECS['bonequill'] = dict(
    rig=A + r'\enemies\3d\bonequill\BONEQUILL_blenderig.fbx', stance=A + r'\enemies\3d\bonequill\BONEQUILL_blenderig_attack.fbx', frame=0,
    dest=A + r'\enemies\3d\bonequill\BONEQUILL_blenderig_dying.fbx',
    lag={'Head': 3, 'LeftArm': 3, 'RightArm': 3, 'LeftForeArm': 5, 'RightForeArm': 5},
    keys=[
        K(0),
        K(4, 'out', root=(-0.05, 0, 0.01), rot={('Spine1', 'L'): -12, ('Spine2', 'L'): -10, ('Head', 'L'): -24}, legs=PLANT),
        K(8, root=(-0.04, 0, -0.02), rot={('Spine1', 'L'): -4, ('Spine2', 'L'): -2, ('Head', 'L'): 10, ('Spine1', 'F'): 6}, legs=PLANT),
        K(11, root=(-0.04, 0, -0.03), rot={('Spine1', 'L'): -6, ('Head', 'L'): -6, ('Spine1', 'F'): -6}, legs=PLANT),
        K(20, 'in', root=(0.12, 0, -0.55), rot={('Spine', 'L'): 18, ('Spine1', 'L'): 14, ('Spine2', 'L'): 10, ('Head', 'L'): 40},
          aim={'LeftArm': (0.1, 0.25, -0.95), 'RightArm': (0.15, -0.25, -0.95)}, legs={'L': (-0.02, 0, 0), 'R': (-0.02, 0, 0)}, down=True),
        K(24, 'out', root=(0.12, 0, -0.52), rot={('Spine', 'L'): 26, ('Spine1', 'L'): 20, ('Spine2', 'L'): 14, ('Head', 'L'): 48},
          aim={'LeftArm': (0.2, 0.25, -0.9), 'RightArm': (0.25, -0.25, -0.9)}, legs={'L': (-0.02, 0, 0), 'R': (-0.02, 0, 0)}, down=True),
        K(38, 'in', tilt=[('F', -62), ('L', 25)], root=(0.1, 0.35, -0.72), rot={('Spine', 'L'): 30, ('Spine1', 'L'): 22, ('Head', 'L'): 40, ('Head', 'F'): -20},
          aim=BQ_HEAP, down=True),
        K(42, 'out', tilt=[('F', -58), ('L', 25)], root=(0.1, 0.34, -0.71), rot={('Spine', 'L'): 32, ('Spine1', 'L'): 24, ('Head', 'L'): 46, ('Head', 'F'): -26},
          aim=BQ_HEAP, down=True),
        K(56, tilt=[('F', -66), ('L', 25)], root=(0.1, 0.36, -0.72), rot={('Spine', 'L'): 34, ('Spine1', 'L'): 24, ('Head', 'L'): 50, ('Head', 'F'): -30},
          aim=BQ_HEAP, down=True),
    ])

# ------------------------------------------------------------------------------------------------------- Vespera
# The sorceress is lifted by the blow: she arches, rises onto her toes with her arms thrown wide, hangs there, then
# drops straight back, limp, arms spread.
VES_BACK = merge(legs_lie((0.08, 0.06, -1), (0.06, 0.08, -1), (0.25, -0.05, -0.97), (-0.15, -0.06, -0.98)),
                 {'LeftArm': (0.06, 0.9, 0.42), 'RightArm': (0.06, -0.85, 0.5), 'LeftForeArm': (0.06, 0.7, 0.7), 'RightForeArm': (0.06, -0.6, 0.8)})
SPECS['vespera'] = dict(
    rig=A + r'\enemies\3d\vespera\VESPERA_blenderig.fbx', stance=A + r'\enemies\3d\vespera\VESPERA_blenderig_attack.fbx', frame=0,
    dest=A + r'\enemies\3d\vespera\VESPERA_blenderig_dying.fbx', roots=['Spine1', 'LeftUpLeg', 'RightUpLeg'],
    lag={'Head': 3, 'LeftArm': 2, 'RightArm': 2, 'LeftForeArm': 4, 'RightForeArm': 4},
    keys=[
        K(0),
        K(5, 'out', root=(-0.05, 0, 0), rot={('Spine1', 'L'): -14, ('Spine2', 'L'): -16, ('Head', 'L'): -26},
          aim={'LeftArm': (-0.1, 0.9, 0.1), 'RightArm': (-0.1, -0.9, 0.1)}, legs=PLANT),
        K(16, root=(-0.07, 0, 0.05), rot={('Spine1', 'L'): -18, ('Spine2', 'L'): -20, ('Head', 'L'): -34},
          aim={'LeftArm': (-0.15, 0.8, 0.5), 'RightArm': (-0.15, -0.8, 0.5)}, legs={'L': (-0.02, 0, 0.04), 'R': (-0.02, 0, 0.04)},
          footdir={'L': (0.3, 0, -0.95), 'R': (0.3, 0, -0.95)}),
        K(22, root=(-0.08, 0, 0.05), rot={('Spine1', 'L'): -20, ('Spine2', 'L'): -20, ('Head', 'L'): -36},
          aim={'LeftArm': (-0.2, 0.75, 0.6), 'RightArm': (-0.2, -0.75, 0.6)}, legs={'L': (-0.02, 0, 0.05), 'R': (-0.02, 0, 0.05)},
          footdir={'L': (0.3, 0, -0.95), 'R': (0.3, 0, -0.95)}),
        K(27, root=(-0.1, 0, -0.04), tilt=[('L', -10)], rot={('Spine1', 'L'): -6, ('Spine2', 'L'): -4, ('Head', 'L'): 20},
          aim={'LeftArm': (0.0, 0.7, 0.3), 'RightArm': (0.0, -0.7, 0.3)}, legs={'L': (-0.02, 0, 0), 'R': (-0.02, 0, 0)}),
        K(39, 'in', tilt=[('L', -88)], root=(-1.05, 0, -0.86), rot={('Head', 'L'): 26}, aim=VES_BACK, down=True),
        K(43, 'out', tilt=[('L', -83)], root=(-1.07, 0, -0.85), rot={('Head', 'L'): 4}, aim=VES_BACK, down=True),
        K(50, tilt=[('L', -90)], root=(-1.08, 0, -0.86), rot={('Head', 'L'): -2, ('Head', 'U'): -28}, aim=VES_BACK, down=True),
        K(64, tilt=[('L', -90)], root=(-1.08, 0, -0.86), rot={('Head', 'L'): -4, ('Head', 'U'): -36}, aim=VES_BACK, down=True),
    ])

# ----------------------------------------------------------------------------------------------------- Seraphine
# Wounded, she stumbles forward two steps, catches herself on her hands and knees, holds there a breath, and her arms
# give: she goes down flat on her front, wings loose.
SB = {'LeftLeg': 'LeftUpLeg.001', 'LeftFoot': 'LeftUpLeg.002', 'RightLeg': 'RightUpLeg.001', 'RightFoot': 'RightUpLeg.002'}
SER_FLAT = merge(legs_lie((-0.08, 0.08, -1), (-0.06, 0.05, -1), (-0.08, -0.06, -1), (-0.1, -0.02, -1)),
                 {'LeftArm': (-0.08, 0.45, 0.88), 'RightArm': (-0.08, -0.9, -0.3), 'LeftForeArm': (-0.08, -0.2, 0.95),
                  'RightForeArm': (-0.08, -0.6, -0.8)})
SPECS['seraphine'] = dict(
    rig=A + r'\preview_new_chars\seraphine\SERAPHINE_rig_rest.fbx', stance=A + r'\preview_new_chars\seraphine\SERAPHINE_idle.fbx', frame=None,
    dest=A + r'\preview_new_chars\seraphine\SERAPHINE_dying.fbx', bones=SB,
    lag={'Head': 2, 'LeftArm': 2, 'RightArm': 2, 'LeftForeArm': 3, 'RightForeArm': 3},
    keys=[
        K(0),
        K(4, 'out', root=(0.02, 0, -0.01), rot={('Spine', 'L'): 14, ('Spine1', 'L'): 12, ('Spine2', 'L'): 6, ('Head', 'L'): -10}, legs=PLANT),
        K(10, root=(0.15, 0, -0.04), rot={('Spine', 'L'): 18, ('Spine1', 'L'): 12, ('Head', 'L'): 10},
          aim={'LeftArm': (0.4, 0.4, -0.8), 'RightArm': (0.4, -0.4, -0.8)}, legs={'L': (0.3, 0, 0.07), 'R': (0, 0, 0)}),
        K(15, root=(0.36, 0, -0.08), rot={('Spine', 'L'): 22, ('Spine1', 'L'): 14, ('Head', 'L'): 6},
          aim={'LeftArm': (0.5, 0.35, -0.75), 'RightArm': (0.5, -0.35, -0.75)}, legs={'L': (0.42, 0, 0), 'R': (0.2, 0, 0.08)}),
        K(20, root=(0.55, 0, -0.14), rot={('Spine', 'L'): 30, ('Spine1', 'L'): 20, ('Head', 'L'): -4},
          aim={'LeftArm': (0.7, 0.3, -0.6), 'RightArm': (0.7, -0.3, -0.6)}, legs={'L': (0.42, 0, 0), 'R': (0.62, 0, 0)}),
        K(28, 'in', tilt=[('L', 55)], root=(0.75, 0, -0.5), rot={('Spine', 'L'): 6, ('Head', 'L'): -30},
          aim={'LeftArm': (0.0, 0.25, -1), 'RightArm': (0.0, -0.25, -1), 'LeftForeArm': (0.0, 0.1, -1), 'RightForeArm': (0.0, -0.1, -1)},
          legs={'L': (0.42, 0, 0), 'R': (0.62, 0, 0)}, down=True),
        K(32, 'out', tilt=[('L', 50)], root=(0.75, 0, -0.48), rot={('Spine', 'L'): 4, ('Head', 'L'): -26},
          aim={'LeftArm': (0.05, 0.25, -1), 'RightArm': (0.05, -0.25, -1), 'LeftForeArm': (0.0, 0.1, -1), 'RightForeArm': (0.0, -0.1, -1)},
          legs={'L': (0.42, 0, 0), 'R': (0.62, 0, 0)}, down=True),
        K(42, tilt=[('L', 56)], root=(0.76, 0, -0.52), rot={('Spine', 'L'): 10, ('Head', 'L'): 10},
          aim={'LeftArm': (0.1, 0.3, -1), 'RightArm': (0.1, -0.3, -1), 'LeftForeArm': (0.1, 0.1, -1), 'RightForeArm': (0.1, -0.1, -1)},
          legs={'L': (0.42, 0, 0), 'R': (0.62, 0, 0)}, down=True),
        K(51, 'in', tilt=[('L', 88)], root=(0.95, 0, -0.86), rot={('Head', 'L'): -20, ('Head', 'U'): 30}, aim=SER_FLAT, down=True),
        K(55, 'out', tilt=[('L', 84)], root=(0.96, 0, -0.85), rot={('Head', 'L'): -26, ('Head', 'U'): 40}, aim=SER_FLAT, down=True),
        K(68, tilt=[('L', 90)], root=(0.96, 0, -0.86), rot={('Head', 'L'): -30, ('Head', 'U'): 48}, aim=SER_FLAT, down=True),
    ])

# -------------------------------------------------------------------------------------------------------- Kaelen
# Run through, he lurches a step forward and drops onto his right knee, swords hanging; he tries to hold himself up,
# sways, and pitches forward onto his face.
KB = {'LeftForeArm': 'LeftArm.001', 'LeftHand': 'LeftArm.002', 'RightForeArm': 'RightArm.001', 'RightHand': 'RightArm.002'}
KAE_FACE = merge(legs_lie((-0.08, 0.1, -1), (-0.06, 0.05, -1), (-0.08, -0.08, -1), (-0.1, -0.05, -1)),
                 {'LeftArm': (-0.08, 0.9, 0.3), 'RightArm': (-0.08, -0.35, -0.95), 'LeftForeArm': (-0.08, 0.4, 0.9),
                  'RightForeArm': (-0.08, -0.25, -0.95)})
SPECS['kaelen'] = dict(
    rig=A + r'\preview_new_chars\kaelen\KAELEN_rig_rest.fbx', stance=A + r'\preview_new_chars\kaelen\KAELEN_idle.fbx', frame=None,
    dest=A + r'\preview_new_chars\kaelen\KAELEN_dying.fbx', bones=KB,
    lag={'Head': 3, 'LeftArm': 2, 'RightArm': 2, 'LeftForeArm': 4, 'RightForeArm': 4},
    keys=[
        K(0),
        K(4, 'out', root=(0.03, 0, -0.01), rot={('Spine', 'L'): 18, ('Spine1', 'L'): 14, ('Head', 'L'): -12},
          aim={'LeftArm': (0.3, 0.35, -0.9), 'RightArm': (0.3, -0.35, -0.9)}, legs=PLANT),
        K(10, root=(0.16, 0, -0.05), rot={('Spine', 'L'): 16, ('Spine1', 'L'): 12, ('Head', 'L'): 10},
          aim={'LeftArm': (0.15, 0.3, -0.95), 'RightArm': (0.15, -0.3, -0.95)}, legs={'L': (0.32, 0, 0.06), 'R': (0, 0, 0)}),
        K(14, root=(0.24, 0, -0.08), rot={('Spine', 'L'): 14, ('Head', 'L'): 14}, legs={'L': (0.36, 0, 0), 'R': (0, 0, 0)}),
        K(21, 'in', root=(0.22, 0, -0.42), rot={('Spine', 'L'): 20, ('Spine1', 'L'): 12, ('Head', 'L'): 26},
          aim={'LeftArm': (0.05, 0.3, -0.95), 'RightArm': (0.1, -0.25, -0.95)}, legs={'L': (0.36, 0, 0), 'R': (-0.12, 0, 0)}, down=True),
        K(25, 'out', root=(0.22, 0, -0.4), rot={('Spine', 'L'): 26, ('Spine1', 'L'): 16, ('Head', 'L'): 32},
          aim={'LeftArm': (0.1, 0.3, -0.95), 'RightArm': (0.15, -0.25, -0.95)}, legs={'L': (0.36, 0, 0), 'R': (-0.12, 0, 0)}, down=True),
        K(36, root=(0.2, 0, -0.38), rot={('Spine', 'L'): 4, ('Spine1', 'L'): 2, ('Head', 'L'): 4, ('Spine', 'F'): -6},
          aim={'LeftArm': (0.2, 0.35, -0.9), 'RightArm': (0.2, -0.3, -0.9)}, legs={'L': (0.36, 0, 0), 'R': (-0.12, 0, 0)}, down=True),
        K(42, root=(0.21, 0, -0.39), rot={('Spine', 'L'): 14, ('Spine1', 'L'): 8, ('Head', 'L'): 24, ('Spine', 'F'): 4},
          aim={'LeftArm': (0.1, 0.3, -0.95), 'RightArm': (0.1, -0.3, -0.95)}, legs={'L': (0.36, 0, 0), 'R': (-0.12, 0, 0)}, down=True),
        K(54, 'in', tilt=[('L', 88)], root=(0.95, 0, -0.86), rot={('Head', 'U'): -30, ('Head', 'L'): -10}, aim=KAE_FACE, down=True),
        K(58, 'out', tilt=[('L', 83)], root=(0.97, 0, -0.85), rot={('Head', 'U'): -36, ('Head', 'L'): -16}, aim=KAE_FACE, down=True),
        K(72, tilt=[('L', 90)], root=(0.97, 0, -0.86), rot={('Head', 'U'): -42, ('Head', 'L'): -20}, aim=KAE_FACE, down=True),
    ])

# ------------------------------------------------------------------------------------------------------ Ironhowl
# The boss goes down like a felled giant: a last howl to the sky with his arms flung wide, his legs go and he drops
# onto both knees with a thud, sways there upright a beat, and topples over sideways onto his right side, knees still
# bent, the top arm falling across in front of him.
IH_SIDE = merge(legs_lie((0.6, 0.06, -0.8), (-0.5, 0.06, -0.87), (0.5, 0.06, -0.87), (-0.6, 0.06, -0.8)),
                {'RightArm': (0.85, 0.06, 0.5), 'RightForeArm': (0.95, 0.06, 0.3), 'LeftArm': (0.6, 0.25, -0.75), 'LeftForeArm': (0.85, 0.3, -0.4)})
SPECS['ironhowl'] = dict(
    rig=A + r'\enemies\3d\ironhowl\IRONHOWL_rig.fbx', stance=A + r'\enemies\3d\ironhowl\IRONHOWL_rig_attack.fbx', frame=None,
    dest=A + r'\enemies\3d\ironhowl\IRONHOWL_rig_dying.fbx', armature_only=True,
    lag={'Head': 3, 'LeftArm': 2, 'RightArm': 2, 'LeftForeArm': 4, 'RightForeArm': 4},
    keys=[
        K(0),
        K(6, 'out', root=(-0.06, 0, 0.02), rot={('Spine', 'L'): -12, ('Spine1', 'L'): -10, ('Spine2', 'L'): -8, ('Head', 'L'): -30},
          aim={'LeftArm': (0.15, 0.85, 0.4), 'RightArm': (0.15, -0.85, 0.4)}, legs=PLANT),
        K(13, root=(-0.08, 0, 0.02), rot={('Spine', 'L'): -16, ('Spine1', 'L'): -14, ('Spine2', 'L'): -10, ('Head', 'L'): -42},
          aim={'LeftArm': (0.05, 0.8, 0.55), 'RightArm': (0.05, -0.8, 0.55)}, legs=PLANT),
        K(18, root=(-0.07, 0, 0.01), rot={('Spine', 'L'): -14, ('Spine1', 'L'): -12, ('Spine2', 'L'): -8, ('Head', 'L'): -36},
          aim={'LeftArm': (0.1, 0.8, 0.45), 'RightArm': (0.1, -0.8, 0.45)}, legs=PLANT),
        K(27, 'in', root=(0.08, 0, -0.55), rot={('Spine', 'L'): 14, ('Spine1', 'L'): 10, ('Spine2', 'L'): 6, ('Head', 'L'): 26},
          aim={'LeftArm': (0.1, 0.3, -0.95), 'RightArm': (0.1, -0.3, -0.95)}, legs={'L': (-0.02, 0, 0), 'R': (-0.02, 0, 0)}, down=True),
        K(31, 'out', root=(0.08, 0, -0.52), rot={('Spine', 'L'): 20, ('Spine1', 'L'): 14, ('Spine2', 'L'): 8, ('Head', 'L'): 34},
          aim={'LeftArm': (0.15, 0.3, -0.92), 'RightArm': (0.15, -0.3, -0.92)}, legs={'L': (-0.02, 0, 0), 'R': (-0.02, 0, 0)}, down=True),
        K(40, tilt=[('F', 8)], root=(0.06, -0.03, -0.52), rot={('Spine', 'L'): 6, ('Spine1', 'L'): 4, ('Head', 'L'): 12, ('Head', 'F'): 10},
          aim={'LeftArm': (0.1, 0.25, -0.95), 'RightArm': (0.1, -0.35, -0.92)}, legs={'L': (-0.02, 0, 0), 'R': (-0.02, 0, 0)}, down=True),
        K(46, tilt=[('F', 30)], root=(0.06, -0.15, -0.58), rot={('Spine', 'L'): 10, ('Head', 'L'): 14, ('Head', 'F'): 16},
          aim={'LeftArm': (0.3, 0.3, -0.9), 'RightArm': (0.3, -0.6, -0.6)}, down=True),
        K(54, 'in', tilt=[('F', 84)], root=(0.12, -0.5, -0.8), rot={('Spine', 'L'): 12, ('Head', 'F'): 20, ('Head', 'L'): 10}, aim=IH_SIDE, down=True),
        K(58, 'out', tilt=[('F', 79)], root=(0.12, -0.49, -0.79), rot={('Spine', 'L'): 14, ('Head', 'F'): 6, ('Head', 'L'): 14}, aim=IH_SIDE, down=True),
        K(64, 'io', tilt=[('F', 86)], root=(0.12, -0.5, -0.8), rot={('Spine', 'L'): 14, ('Head', 'F'): 22, ('Head', 'L'): 16}, aim=IH_SIDE, down=True),
        K(76, tilt=[('F', 86)], root=(0.12, -0.5, -0.8), rot={('Spine', 'L'): 16, ('Head', 'F'): 26, ('Head', 'L'): 18}, aim=IH_SIDE, down=True),
    ])

s = SPECS[name]
rig = Rig(s['rig'], stance_fbx=s['stance'], stance_frame=s['frame'], bones=s.get('bones'), roots=s.get('roots'))
d = Death(rig, 'dying', s['keys'], lag=s['lag'])
d.bake()
os.makedirs(out, exist_ok=True)
fbx = os.path.join(out, os.path.basename(s['dest']))
if s.get('armature_only'):
    # Mixamo rig: export the motion alone (as the authored Ironhowl attacks were); retarget.py then writes it into a copy
    # of a Mixamo clip FBX, since the Armature root node Blender adds stops a clip binding.
    fbx = fbx.replace('.fbx', '_blender.fbx')
    for o in bpy.context.view_layer.objects:
        o.select_set(o == rig.arm)
    bpy.context.view_layer.objects.active = rig.arm
    bpy.context.scene.frame_set(bpy.context.scene.frame_start)
    bpy.ops.export_scene.fbx(filepath=fbx, use_selection=True, object_types={'ARMATURE'}, add_leaf_bones=False, bake_anim=True,
                             bake_anim_use_all_actions=False, bake_anim_use_nla_strips=False, bake_anim_force_startend_keying=True,
                             bake_anim_simplify_factor=0.0, apply_unit_scale=True, global_scale=1.0, primary_bone_axis='Y',
                             secondary_bone_axis='X', armature_nodetype='NULL', use_armature_deform_only=False)
    print('DEATH exported', fbx)
    install = False
else:
    d.export(fbx)
if install:
    shutil.copyfile(fbx, s['dest'])
    print('DEATH installed', s['dest'])
if render:
    tag = os.path.basename(s['dest']).split('_')[0]
    render_sheet(rig, d, os.path.join(out, tag + '_dying_sheet.png'), step=6)
    last = d.frames[-1]
    pick = [k['f'] for k in s['keys'] if k['f'] > 0]
    pick = [pick[len(pick) // 3], pick[(2 * len(pick)) // 3], last]
    render_sheet(rig, d, os.path.join(out, tag + '_dying_end.png'), size=480, frames=pick, views=('side', 'front', 'q'), scale=3.2)
