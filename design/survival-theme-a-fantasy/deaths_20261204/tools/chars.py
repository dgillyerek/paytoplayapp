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

A = os.environ.get('DEATH_ART', r'C:\Development\paytoplayapp\.claude\worktrees\death-animation\Assets\ThemePack\fantasy_kingdom_a\art')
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
# v2 (2026-12-06): Lyra. The bolt hits her chest on frame 3 (body snaps back, head whips, left hand flies up), she
# staggers a step back clutching at it, her knees go and she drops onto them hard (f26), slumps forward losing the
# fight (head drops, shoulders roll), then folds over onto her right side (impact f46), the head and free arm settle
# a beat later and she lies curled.
LYRA_CLUTCH = {'LeftArm': (0.35, 0.35, -0.85), 'LeftForeArm': (0.55, -0.75, 0.3)}
# Derek 2026-12-14: face down on her front, legs trailing behind, left arm reaching forward, right arm under/beside her.
LYRA_FRONT = {'LeftUpLeg': (-0.92, 0.12, -0.05), 'LeftLeg': (-0.97, 0.05, -0.05), 'RightUpLeg': (-0.95, -0.1, -0.03), 'RightLeg': (-0.96, -0.15, -0.03),
              'LeftArm': (0.6, 0.75, -0.05), 'LeftForeArm': (0.92, 0.35, -0.05), 'RightArm': (0.35, -0.8, -0.1), 'RightForeArm': (0.85, -0.3, -0.1)}
SPECS['lyra'] = dict(
    rig=A + r'\heroes\3d\lyra\LYRA_blenderig.fbx', stance=A + r'\heroes\3d\lyra\LYRA_blenderig_attack.fbx', frame=0,
    dest=A + r'\heroes\3d\lyra\LYRA_blenderig_dying.fbx',
    lag={'Head': 2, 'LeftArm': 2, 'LeftForeArm': 3, 'RightArm': 2, 'RightForeArm': 3},
    keys=[
        K(0),
        K(3, 'out3', root=(-0.09, 0, 0.0), rot={('Spine', 'L'): -15, ('Spine1', 'L'): -13, ('Spine2', 'L'): -8, ('Head', 'L'): 22},
          aim={'LeftArm': (0.55, 0.65, -0.35), 'LeftForeArm': (0.6, 0.4, 0.6)}, legs=PLANT),
        K(8, root=(-0.15, 0, -0.02), rot={('Spine', 'L'): -12, ('Spine1', 'L'): -9, ('Spine2', 'L'): -5, ('Head', 'L'): 8},
          aim=LYRA_CLUTCH, legs={'L': (0, 0, 0), 'R': (-0.15, 0, 0.07)}),
        K(13, root=(-0.21, 0, -0.04), rot={('Spine', 'L'): -2, ('Spine1', 'L'): 2, ('Head', 'L'): 12},
          aim=LYRA_CLUTCH, legs={'L': (0, 0, 0), 'R': (-0.3, 0, 0)}),
        K(19, root=(-0.17, 0, -0.17), rot={('Spine', 'L'): 12, ('Spine1', 'L'): 8, ('Spine2', 'L'): 4, ('Head', 'L'): 20},
          aim=LYRA_CLUTCH, legs={'L': (0, 0, 0), 'R': (-0.3, 0, 0)}),
        # knees hit the floor
        K(26, 'in', root=(0.12, 0, -0.52), rot={('Spine', 'L'): 14, ('Spine1', 'L'): 10, ('Spine2', 'L'): 6, ('Head', 'L'): 26},
          aim={'LeftArm': (0.15, 0.4, -0.9), 'LeftForeArm': (0.5, -0.3, -0.8)}, legs={'L': (-0.02, 0, 0), 'R': (-0.3, 0, 0)}, down=True),
        K(29, 'out', root=(0.13, 0, -0.49), rot={('Spine', 'L'): 22, ('Spine1', 'L'): 15, ('Spine2', 'L'): 8, ('Head', 'L'): 34},
          aim={'LeftArm': (0.2, 0.35, -0.9), 'LeftForeArm': (0.4, 0.0, -0.9)}, legs={'L': (-0.02, 0, 0), 'R': (-0.3, 0, 0)}, down=True),
        # the last of the fight goes out of her: she sags and starts to tip
        K(37, root=(0.14, 0, -0.52), rot={('Spine', 'L'): 26, ('Spine1', 'L'): 18, ('Head', 'L'): 40},
          aim={'LeftArm': (0.1, 0.35, -0.93), 'LeftForeArm': (0.2, 0.1, -0.97)}, legs={'L': (-0.02, 0, 0), 'R': (-0.3, 0, 0)}, down=True),
        # Derek 2026-12-14: "she looks good up until the end where she flips to her side". From the slump she folds FORWARD
        # onto her front (impact f46), head turned a little, the free arm settling beside her; no roll onto the side.
        K(46, 'in', tilt=[('L', 82)], root=(0.3, 0, -0.8), rot={('Spine', 'L'): 10, ('Head', 'L'): -16, ('Head', 'U'): 24},
          waim=LYRA_FRONT, down=True),
        K(49, 'out', tilt=[('L', 78)], root=(0.3, 0, -0.79), rot={('Spine', 'L'): 13, ('Head', 'L'): -22, ('Head', 'U'): 30},
          waim=LYRA_FRONT, down=True),
        K(56, tilt=[('L', 86)], root=(0.31, 0, -0.8), rot={('Spine', 'L'): 12, ('Head', 'L'): -26, ('Head', 'U'): 34},
          waim=LYRA_FRONT, down=True),
        K(74, tilt=[('L', 86)], root=(0.31, 0, -0.8), rot={('Spine', 'L'): 12, ('Head', 'L'): -26, ('Head', 'U'): 34},
          waim=LYRA_FRONT, down=True),
    ])

# --------------------------------------------------------------------------------------------------- Oakenshield
# v2 (2026-12-06): the blow to the chest snaps him back on frame 3 (head whips, arms fly), two steps back can't catch
# it, the knees buckle and he sits down hard (f30), the back slams down (f34) and the head rebounds a beat later; one
# knee rolls out, the left arm lies flung out, the right falls across his hip. No stiff plank, no T arms.
# 'waim' directions are in the standing body's frame: F forward (he falls back, so his head ends toward -F), L left.
OAK_LIE = {'LeftUpLeg': (0.72, 0.66, 0.06), 'LeftLeg': (0.88, -0.2, -0.05), 'RightUpLeg': (0.97, -0.22, 0.04), 'RightLeg': (0.95, 0.06, -0.04),
           'LeftArm': (-0.3, 0.95, 0.05), 'LeftForeArm': (-0.85, 0.5, 0.05), 'RightArm': (0.5, -0.85, 0.08), 'RightForeArm': (0.95, 0.2, 0.1)}
OAK_FLING = {'LeftArm': (0.55, 0.65, 0.3), 'LeftForeArm': (0.6, 0.3, 0.75), 'RightArm': (-0.25, -0.85, -0.1), 'RightForeArm': (-0.2, -0.6, 0.45)}
SPECS['oakenshield'] = dict(
    rig=A + r'\heroes\3d\oakenshield\OAKENSHIELD_blenderig.fbx', stance=A + r'\heroes\3d\oakenshield\OAKENSHIELD_blenderig_attack.fbx', frame=0,
    dest=A + r'\heroes\3d\oakenshield\OAKENSHIELD_blenderig_dying.fbx',
    lag={'Head': 2, 'LeftArm': 2, 'RightArm': 2, 'LeftForeArm': 3, 'RightForeArm': 3},
    keys=[
        K(0),
        # hit: chest punched back, head whips forward against it, arms thrown forward
        K(3, 'out3', root=(-0.1, 0, 0.0), rot={('Spine', 'L'): -18, ('Spine1', 'L'): -15, ('Spine2', 'L'): -10, ('Head', 'L'): 26},
          aim={'LeftArm': (0.6, 0.5, -0.3), 'LeftForeArm': (0.85, 0.3, 0.1), 'RightArm': (0.65, -0.45, -0.25), 'RightForeArm': (0.85, -0.25, 0.15)}, legs=PLANT),
        K(7, root=(-0.15, 0, -0.02), rot={('Spine', 'L'): -11, ('Spine1', 'L'): -9, ('Spine2', 'L'): -6, ('Head', 'L'): 8},
          aim={'LeftArm': (0.45, 0.7, -0.1), 'LeftForeArm': (0.5, 0.5, 0.5), 'RightArm': (0.5, -0.65, -0.05), 'RightForeArm': (0.55, -0.45, 0.55)},
          legs={'L': (0, 0, 0), 'R': (-0.13, 0, 0.07)}),
        K(12, root=(-0.25, 0, -0.03), rot={('Spine', 'L'): -12, ('Spine1', 'L'): -10, ('Head', 'L'): 4},
          aim=OAK_FLING, legs={'L': (0, 0, 0), 'R': (-0.3, 0, 0)}),
        K(17, root=(-0.37, 0, -0.04), tilt=[('L', -6)], rot={('Spine', 'L'): -12, ('Spine1', 'L'): -10, ('Head', 'L'): 10},
          aim=OAK_FLING, legs={'L': (-0.28, 0, 0.07), 'R': (-0.32, 0, 0)}),
        K(21, root=(-0.48, 0, -0.08), tilt=[('L', -14)], rot={('Spine', 'L'): -8, ('Head', 'L'): 16},
          aim=OAK_FLING, legs={'L': (-0.44, 0, 0), 'R': (-0.34, 0, 0)}),
        # knees buckle, he sits down hard
        K(30, 'in', tilt=[('L', -40)], root=(-0.72, 0, -0.62), rot={('Spine', 'L'): 6, ('Spine1', 'L'): 4, ('Head', 'L'): 26},
          aim={'LeftArm': (0.5, 0.7, 0.25), 'LeftForeArm': (0.55, 0.4, 0.7)}, waim={'LeftUpLeg': (0.9, 0.3, 0.3), 'LeftLeg': (0.6, 0.1, -0.8),
          'RightUpLeg': (0.95, -0.2, 0.22), 'RightLeg': (0.6, -0.08, -0.8), 'RightArm': (-0.55, -0.6, -0.55), 'RightForeArm': (-0.6, -0.3, -0.75)}, down=True),
        # the back slams down
        K(35, 'in', tilt=[('L', -88)], root=(-1.0, 0, -0.84), rot={('Head', 'L'): 24}, waim=OAK_LIE, down=True),
        K(38, 'out', tilt=[('L', -82)], root=(-1.0, 0, -0.82), rot={('Head', 'L'): -8, ('Spine', 'L'): -4}, waim=OAK_LIE, down=True),
        K(44, tilt=[('L', -90)], root=(-1.0, 0, -0.85), rot={('Head', 'L'): -2, ('Head', 'U'): 28, ('Spine', 'U'): 6}, waim=OAK_LIE, down=True),
        K(64, tilt=[('L', -90)], root=(-1.0, 0, -0.85), rot={('Head', 'L'): -2, ('Head', 'U'): 32, ('Spine', 'U'): 6}, waim=OAK_LIE, down=True),
    ])

# --------------------------------------------------------------------------------------------------------- Rowan
# Spun by a blow to the right shoulder: he wheels to his left, stumbles, and crumples onto his left side, curled.
# Derek 2026-12-09: "he twists to his side and falls. he could just face forward and keep the same basic motion". Same
# beats and timing, but no yaw ('U' tilt), no roll onto the side ('F' tilt), no sideways root travel and no head roll: he
# is hit, rocked, stumbles, his knees go (f23) and he folds forward onto his chest and knees, still facing the same way.
ROWAN_CURL = merge(legs_lie((0.75, 0, -0.65), (-0.6, 0, -0.8), (0.55, 0, -0.83), (-0.75, 0, -0.66)),
                   {'LeftArm': (0.85, -0.1, -0.5), 'RightArm': (0.7, 0.2, -0.65), 'RightForeArm': (0.3, 0.9, -0.3)})
# Derek 2026-12-14: on his back, legs out in front (one knee a little bent and fallen out), arms beside the body.
ROWAN_BACK = {'LeftUpLeg': (0.97, 0.18, 0.05), 'LeftLeg': (0.99, 0.1, -0.04), 'RightUpLeg': (0.9, -0.35, 0.1), 'RightLeg': (0.96, -0.2, -0.05),
              'LeftArm': (0.05, 0.95, 0.05), 'LeftForeArm': (0.35, 0.9, 0.05), 'RightArm': (0.05, -0.95, 0.05), 'RightForeArm': (0.4, -0.88, 0.05)}
SPECS['rowan'] = dict(
    rig=A + r'\heroes\3d\rowan\ROWAN_blenderig.fbx', stance=A + r'\heroes\3d\rowan\ROWAN_blenderig_attack.fbx', frame=0,
    dest=A + r'\heroes\3d\rowan\ROWAN_blenderig_dying.fbx',
    lag={'Head': 2, 'LeftArm': 2, 'RightArm': 3, 'RightForeArm': 4},
    keys=[
        K(0),
        K(4, 'out', root=(-0.04, 0, 0), rot={('Spine', 'U'): 0, ('Spine', 'L'): -18, ('Spine1', 'L'): -14, ('Spine2', 'L'): -10, ('Head', 'L'): -10},
          aim={'RightArm': (-0.3, -0.75, 0.2)}, legs=PLANT),
        K(10, tilt=[('L', -6)], root=(-0.06, 0, -0.03), rot={('Spine', 'L'): -10, ('Spine1', 'L'): -6, ('Head', 'L'): 4},
          aim={'RightArm': (-0.2, -0.85, -0.2)}, legs={'L': (0.0, 0.02, 0), 'R': (0.14, 0.2, 0.08)}),
        K(16, tilt=[('L', 10)], root=(-0.06, 0, -0.12), rot={('Spine', 'L'): 14, ('Spine1', 'L'): 10, ('Head', 'L'): 18},
          aim={'RightArm': (0.2, -0.6, -0.7), 'LeftArm': (0.3, 0.5, -0.8)}, legs={'L': (0.02, 0.05, 0), 'R': (0.22, 0.36, 0)}),
        K(23, 'in', tilt=[('L', 24)], root=(0.0, 0, -0.45), rot={('Spine', 'L'): 18, ('Spine1', 'L'): 12, ('Head', 'L'): 24},
          aim={'RightArm': (0.4, -0.3, -0.85), 'LeftArm': (0.5, 0.4, -0.75)}, legs={'L': (0.02, 0.05, 0), 'R': (0.22, 0.36, 0)}, down=True),
        # Derek 2026-12-14: "rowan should probably fall backwards from the middle of this death instead of forward". From the
        # knees (f23) he sags a little further forward, his knees give under him and he tips BACKWARD onto his back (impact
        # f37), bouncing once and settling face up, arms falling beside him. No yaw and no roll: he faces the same way throughout.
        K(28, tilt=[('L', 16)], root=(-0.04, 0, -0.5), rot={('Spine', 'L'): 8, ('Spine1', 'L'): 4, ('Head', 'L'): 10},
          aim={'RightArm': (0.3, -0.3, -0.9), 'LeftArm': (0.35, 0.35, -0.87)}, legs={'L': (-0.02, 0.02, 0), 'R': (-0.02, 0.06, 0)}, down=True),
        K(33, 'in', tilt=[('L', -35)], root=(-0.35, 0, -0.62), rot={('Spine', 'L'): -10, ('Spine1', 'L'): -6, ('Head', 'L'): -6},
          waim={'LeftArm': (-0.2, 0.6, -0.75), 'RightArm': (-0.2, -0.6, -0.75), 'LeftUpLeg': (0.85, 0.15, 0.25), 'LeftLeg': (0.55, 0.1, -0.83),
                'RightUpLeg': (0.85, -0.12, 0.25), 'RightLeg': (0.55, -0.08, -0.83)}, down=True),
        K(37, 'in', tilt=[('L', -90)], root=(-0.62, 0, -0.84), rot={('Head', 'L'): 16}, waim=ROWAN_BACK, down=True),
        K(40, 'out', tilt=[('L', -84)], root=(-0.63, 0, -0.82), rot={('Head', 'L'): -8, ('Spine', 'L'): -4}, waim=ROWAN_BACK, down=True),
        K(46, 'io', tilt=[('L', -90)], root=(-0.63, 0, -0.84), rot={('Head', 'L'): 0}, waim=ROWAN_BACK, down=True),
        K(56, tilt=[('L', -90)], root=(-0.63, 0, -0.84), rot={('Head', 'L'): 0}, waim=ROWAN_BACK, down=True),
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
        # Derek 2026-12-14: "at the end instead of to the side maybe 1/2 side half forward". Same topple timing, but it ends
        # about 45 deg between his left side and his front instead of fully on the side.
        K(38, 'in', tilt=[('F', -40), ('L', 52)], root=(0.22, 0.2, -0.74), rot={('Spine', 'L'): 30, ('Spine1', 'L'): 22, ('Head', 'L'): 40, ('Head', 'F'): -12},
          aim=BQ_HEAP, down=True),
        K(42, 'out', tilt=[('F', -37), ('L', 50)], root=(0.22, 0.19, -0.73), rot={('Spine', 'L'): 32, ('Spine1', 'L'): 24, ('Head', 'L'): 46, ('Head', 'F'): -16},
          aim=BQ_HEAP, down=True),
        K(56, tilt=[('F', -43), ('L', 54)], root=(0.23, 0.2, -0.74), rot={('Spine', 'L'): 34, ('Spine1', 'L'): 24, ('Head', 'L'): 50, ('Head', 'F'): -18},
          aim=BQ_HEAP, down=True),
    ])

# ------------------------------------------------------------------------------------------------------- Vespera
# The sorceress is lifted by the blow: she arches, rises onto her toes with her arms thrown wide, hangs there, then
# drops straight back, limp, arms spread.
VES_BACK = merge(legs_lie((0.08, 0.06, -1), (0.06, 0.08, -1), (0.25, -0.05, -0.97), (-0.15, -0.06, -0.98)),
                 {'LeftArm': (0.06, 0.9, 0.42), 'RightArm': (0.06, -0.85, 0.5), 'LeftForeArm': (0.06, 0.7, 0.7), 'RightForeArm': (0.06, -0.6, 0.8)})
# v2 (2026-12-06): Vespera. The blast lifts her: frame 3 she arches back hard, arms thrown wide, and rises onto her
# toes for a short hang (f8-13, not most of a second). Then the knees give and she twists to her right as she goes,
# landing on her back and right side (f33) with the head snapping back a beat later; she lies turned, one arm flung
# out bent, the other across her body, knees drawn together and fallen to the side.
VES_HANG = {'LeftArm': (0.05, 0.22, -0.97), 'LeftForeArm': (0.12, 0.18, -0.98), 'RightArm': (0.05, -0.22, -0.97), 'RightForeArm': (0.12, -0.18, -0.98)}
# Derek 2026-12-13: Vespera and Ironhowl both throw their hands up at the start of the death, unnatural. The early arm
# aims above (arms thrown wide and up) are replaced by arms hanging loose at the sides, following the body.
VES_LIE = {'LeftArm': (0.35, -0.3, 0.3), 'LeftForeArm': (0.2, -0.95, 0.1), 'RightArm': (-0.25, -0.95, 0.05), 'RightForeArm': (-0.8, -0.55, 0.05)}
VES_LEGS = legs_lie((0.35, -0.35, -0.85), (-0.1, 0.25, -0.95), (0.25, -0.4, -0.88), (-0.15, 0.2, -0.95))
SPECS['vespera'] = dict(
    rig=A + r'\enemies\3d\vespera\VESPERA_blenderig.fbx', stance=A + r'\enemies\3d\vespera\VESPERA_blenderig_attack.fbx', frame=0,
    dest=A + r'\enemies\3d\vespera\VESPERA_blenderig_dying.fbx', roots=['Spine1', 'LeftUpLeg', 'RightUpLeg'],
    lag={'Head': 2, 'LeftArm': 2, 'RightArm': 2, 'LeftForeArm': 3, 'RightForeArm': 3},
    keys=[
        K(0),
        K(3, 'out3', root=(-0.06, 0, 0.01), rot={('Spine1', 'L'): -18, ('Spine2', 'L'): -18, ('Head', 'L'): -30},
          legs=PLANT),
        K(8, root=(-0.08, 0, 0.05), rot={('Spine1', 'L'): -20, ('Spine2', 'L'): -20, ('Head', 'L'): -36},
          aim=VES_HANG,
          legs={'L': (-0.02, 0, 0.05), 'R': (-0.02, 0, 0.05)}, footdir={'L': (0.3, 0, -0.95), 'R': (0.3, 0, -0.95)}),
        K(13, root=(-0.09, 0, 0.05), rot={('Spine1', 'L'): -21, ('Spine2', 'L'): -20, ('Head', 'L'): -38},
          aim=VES_HANG,
          legs={'L': (-0.02, 0, 0.05), 'R': (-0.02, 0, 0.05)}, footdir={'L': (0.3, 0, -0.95), 'R': (0.3, 0, -0.95)}),
        # the knees give, she turns to her right as she drops
        K(20, root=(-0.1, 0, -0.14), tilt=[('U', -18)], rot={('Spine1', 'L'): -4, ('Spine2', 'L'): 0, ('Head', 'L'): 18},
          aim=VES_HANG,
          legs={'L': (-0.02, 0, 0), 'R': (-0.02, 0, 0)}),
        K(26, 'in', root=(-0.32, -0.1, -0.48), tilt=[('U', -35), ('L', -30)], rot={('Spine1', 'L'): 6, ('Head', 'L'): 24},
          aim={'LeftArm': (0.3, 0.3, 0.2), 'LeftForeArm': (0.5, -0.4, 0.3), 'RightArm': (-0.2, -0.85, -0.3), 'RightForeArm': (-0.3, -0.6, -0.5)}),
        # lands on her back and right side
        K(33, 'in', tilt=[('U', -35), ('L', -86), ('F', 22)], root=(-0.95, -0.25, -0.86), rot={('Head', 'L'): 24}, aim=VES_LEGS, waim=VES_LIE, down=True),
        K(36, 'out', tilt=[('U', -35), ('L', -81), ('F', 20)], root=(-0.96, -0.25, -0.84), rot={('Head', 'L'): -6}, aim=VES_LEGS, waim=VES_LIE, down=True),
        K(43, tilt=[('U', -35), ('L', -88), ('F', 24)], root=(-0.97, -0.26, -0.86), rot={('Head', 'L'): -2, ('Head', 'U'): -30}, aim=VES_LEGS, waim=VES_LIE, down=True),
        K(64, tilt=[('U', -35), ('L', -88), ('F', 24)], root=(-0.97, -0.26, -0.86), rot={('Head', 'L'): -2, ('Head', 'U'): -34}, aim=VES_LEGS, waim=VES_LIE, down=True),
    ])

# ----------------------------------------------------------------------------------------------------- Seraphine
# Wounded, she stumbles forward two steps, catches herself on her hands and knees, holds there a breath, and her arms
# give: she goes down flat on her front, wings loose.
SB = {'LeftLeg': 'LeftUpLeg.001', 'LeftFoot': 'LeftUpLeg.002', 'RightLeg': 'RightUpLeg.001', 'RightFoot': 'RightUpLeg.002'}
SER_FLAT = merge(legs_lie((-0.08, 0.08, -1), (-0.06, 0.05, -1), (-0.08, -0.06, -1), (-0.1, -0.02, -1)),
                 {'LeftArm': (-0.08, 0.45, 0.88), 'RightArm': (-0.08, -0.9, -0.3), 'LeftForeArm': (-0.08, -0.2, 0.95),
                  'RightForeArm': (-0.08, -0.6, -0.8)})
# v2 (2026-12-06): Seraphine. Wounded on frame 3 she folds forward, stumbles two steps, and her knees hit the floor
# (f24, feet behind her: a real kneel, where v1 keyed the feet in front and left her crouched in the air), she
# sways, falls forward onto her front (impact f44) and the wings drop a beat after. One arm under, one reaching out.
SER_LIE = {'LeftUpLeg': (-0.85, 0.5, -0.05), 'LeftLeg': (-0.97, -0.1, -0.05), 'RightUpLeg': (-0.97, -0.15, -0.03), 'RightLeg': (-0.95, -0.3, -0.03),
           'LeftArm': (0.5, 0.85, -0.05), 'LeftForeArm': (0.9, 0.4, -0.05), 'RightArm': (-0.35, -0.9, -0.05), 'RightForeArm': (-0.9, -0.35, -0.05)}
SPECS['seraphine'] = dict(
    rig=A + r'\preview_new_chars\seraphine\SERAPHINE_rig_rest.fbx', stance=A + r'\preview_new_chars\seraphine\SERAPHINE_idle.fbx', frame=None,
    dest=A + r'\preview_new_chars\seraphine\SERAPHINE_dying.fbx', bones=SB,
    lag={'Head': 2, 'LeftArm': 2, 'RightArm': 2, 'LeftForeArm': 3, 'RightForeArm': 3},
    keys=[
        # Derek 2026-12-14: "seraphine is all over the place. try a completely different one". New, simple death: a hit
        # reaction in place, one small stagger, the knees buckle, she drops onto both knees (f26), sways, and slumps
        # forward over her thighs, sitting back on her heels with her head bowed (settled by f50), and holds. Arms hang
        # low and follow the body; no steps, no turn, no roll, no head turn. Wings are rigid on Spine2 and follow the torso.
        K(0),
        K(4, 'out', root=(-0.05, 0, 0.0), rot={('Spine', 'L'): -12, ('Spine1', 'L'): -9, ('Spine2', 'L'): -5, ('Head', 'L'): -18},
          aim={'LeftArm': (0.05, 0.22, -0.97), 'RightArm': (0.05, -0.22, -0.97), 'LeftForeArm': (0.1, 0.18, -0.98), 'RightForeArm': (0.1, -0.18, -0.98)}, legs=PLANT),
        K(10, root=(-0.08, 0, -0.02), rot={('Spine', 'L'): -6, ('Spine1', 'L'): -4, ('Head', 'L'): -6},
          aim={'LeftArm': (0.05, 0.22, -0.97), 'RightArm': (0.05, -0.22, -0.97)}, legs={'L': (-0.08, 0, 0.04), 'R': (0, 0, 0)}),
        K(16, root=(-0.04, 0, -0.1), rot={('Spine', 'L'): 8, ('Spine1', 'L'): 6, ('Head', 'L'): 12},
          aim={'LeftArm': (0.05, 0.22, -0.97), 'RightArm': (0.05, -0.22, -0.97)}, legs={'L': (-0.08, 0, 0), 'R': (-0.05, 0, 0.04)}),
        # knees buckle and hit the floor, feet behind
        K(26, 'in', root=(0.0, 0, -0.5), rot={('Spine', 'L'): 12, ('Spine1', 'L'): 8, ('Head', 'L'): 20},
          aim={'LeftArm': (0.08, 0.22, -0.97), 'RightArm': (0.08, -0.22, -0.97)}, legs={'L': (0.0, 0, 0), 'R': (0.0, 0, 0)}, down=True),
        K(29, 'out', root=(0.0, 0, -0.48), rot={('Spine', 'L'): 18, ('Spine1', 'L'): 12, ('Head', 'L'): 28},
          aim={'LeftArm': (0.1, 0.22, -0.97), 'RightArm': (0.1, -0.22, -0.97)}, legs={'L': (0.0, 0, 0), 'R': (0.0, 0, 0)}, down=True),
        K(36, root=(-0.02, 0, -0.5), tilt=[('L', 6)], rot={('Spine', 'L'): 20, ('Spine1', 'L'): 14, ('Head', 'L'): 30},
          aim={'LeftArm': (0.1, 0.22, -0.96), 'RightArm': (0.1, -0.22, -0.96)}, legs={'L': (0.0, 0, 0), 'R': (0.0, 0, 0)}, down=True),
        # slumps forward over her thighs, settling back on her heels
        K(46, 'in', root=(-0.08, 0, -0.56), tilt=[('L', 14)], rot={('Spine', 'L'): 34, ('Spine1', 'L'): 26, ('Spine2', 'L'): 14, ('Head', 'L'): 30},
          aim={'LeftArm': (0.2, 0.2, -0.96), 'RightArm': (0.2, -0.2, -0.96), 'LeftForeArm': (0.3, 0.12, -0.95), 'RightForeArm': (0.3, -0.12, -0.95)},
          legs={'L': (0.0, 0, 0), 'R': (0.0, 0, 0)}, down=True),
        K(50, 'out', root=(-0.08, 0, -0.55), tilt=[('L', 12)], rot={('Spine', 'L'): 36, ('Spine1', 'L'): 28, ('Spine2', 'L'): 15, ('Head', 'L'): 34},
          aim={'LeftArm': (0.2, 0.2, -0.96), 'RightArm': (0.2, -0.2, -0.96)}, legs={'L': (0.0, 0, 0), 'R': (0.0, 0, 0)}, down=True),
        K(68, root=(-0.08, 0, -0.56), tilt=[('L', 14)], rot={('Spine', 'L'): 38, ('Spine1', 'L'): 28, ('Spine2', 'L'): 16, ('Head', 'L'): 36},
          aim={'LeftArm': (0.2, 0.2, -0.96), 'RightArm': (0.2, -0.2, -0.96)}, legs={'L': (0.0, 0, 0), 'R': (0.0, 0, 0)}, down=True),
    ])

# -------------------------------------------------------------------------------------------------------- Kaelen
# Run through, he lurches a step forward and drops onto his right knee, swords hanging; he tries to hold himself up,
# sways, and pitches forward onto his face.
KB = {'LeftForeArm': 'LeftArm.001', 'LeftHand': 'LeftArm.002', 'RightForeArm': 'RightArm.001', 'RightHand': 'RightArm.002'}
KAE_FACE = merge(legs_lie((-0.08, 0.1, -1), (-0.06, 0.05, -1), (-0.08, -0.08, -1), (-0.1, -0.05, -1)),
                 {'LeftArm': (-0.08, 0.9, 0.3), 'RightArm': (-0.08, -0.35, -0.95), 'LeftForeArm': (-0.08, 0.4, 0.9),
                  'RightForeArm': (-0.08, -0.25, -0.95)})
# v2 (2026-12-06): Kaelen. Run through on frame 3 he doubles over the wound, lurches a step, drops onto his right
# knee (f18) with the swords dragging, tries once to push back up (f24-28), loses it and pitches forward onto his
# face (impact f42); he lies with one arm reaching ahead and one knee drawn out to the side, not a straight plank.
# v3: the left shin was turned 35 deg sideways off the thigh (a knee bent sideways, flat on the floor); the joint
# limits turned that into a knee bent up with the foot in the air. Now the leg lies nearly straight
# (thigh at the hip's abduction range, shin in line with it; the hip's outward roll gives a relaxed frog-leg).
KAE_LIE = {'LeftUpLeg': (-0.72, 0.68, -0.15), 'LeftLeg': (-0.72, 0.67, -0.18), 'RightUpLeg': (-0.97, -0.15, -0.03), 'RightLeg': (-0.96, -0.26, -0.05),
           'LeftArm': (0.55, 0.82, -0.05), 'LeftForeArm': (0.92, 0.35, -0.05), 'RightArm': (-0.45, -0.88, -0.05), 'RightForeArm': (-0.92, -0.3, -0.05),
           # on his back the feet relax toes-up and a little out (v2 forced them ~90 deg into the floor)
           'LeftFoot': (-0.68, 0.38, -0.63), 'RightFoot': (-0.74, -0.2, -0.64)}
SPECS['kaelen'] = dict(
    rig=A + r'\preview_new_chars\kaelen\KAELEN_rig_rest.fbx', stance=A + r'\preview_new_chars\kaelen\KAELEN_idle.fbx', frame=None,
    dest=A + r'\preview_new_chars\kaelen\KAELEN_dying.fbx', bones=KB,
    lag={'Head': 2, 'LeftArm': 2, 'RightArm': 2, 'LeftForeArm': 3, 'RightForeArm': 3},
    keys=[
        K(0),
        K(3, 'out3', root=(-0.04, 0, -0.02), rot={('Spine', 'L'): 22, ('Spine1', 'L'): 16, ('Head', 'L'): -14},
          aim={'LeftArm': (0.35, 0.35, -0.85), 'RightArm': (0.35, -0.35, -0.85)}, legs=PLANT),
        K(8, root=(0.12, 0, -0.05), rot={('Spine', 'L'): 18, ('Spine1', 'L'): 12, ('Head', 'L'): 8},
          aim={'LeftArm': (0.15, 0.3, -0.95), 'RightArm': (0.15, -0.3, -0.95)}, legs={'L': (0.3, 0, 0.07), 'R': (0, 0, 0)}),
        K(12, root=(0.22, 0, -0.1), rot={('Spine', 'L'): 16, ('Head', 'L'): 14}, legs={'L': (0.36, 0, 0), 'R': (0, 0, 0)}),
        # down on the right knee
        K(18, 'in', root=(0.22, 0, -0.42), rot={('Spine', 'L'): 22, ('Spine1', 'L'): 12, ('Head', 'L'): 26},
          aim={'LeftArm': (0.05, 0.3, -0.95), 'RightArm': (0.1, -0.25, -0.95)}, legs={'L': (0.36, 0, 0), 'R': (-0.12, 0, 0)}, down=True),
        K(21, 'out', root=(0.22, 0, -0.4), rot={('Spine', 'L'): 28, ('Spine1', 'L'): 16, ('Head', 'L'): 34},
          aim={'LeftArm': (0.1, 0.3, -0.95), 'RightArm': (0.15, -0.25, -0.95)}, legs={'L': (0.36, 0, 0), 'R': (-0.12, 0, 0)}, down=True),
        # one try to rise
        K(27, root=(0.2, 0, -0.36), rot={('Spine', 'L'): 4, ('Spine1', 'L'): 2, ('Head', 'L'): 4, ('Spine', 'F'): -6},
          aim={'LeftArm': (0.2, 0.35, -0.9), 'RightArm': (0.2, -0.3, -0.9)}, legs={'L': (0.36, 0, 0), 'R': (-0.12, 0, 0)}, down=True),
        K(33, root=(0.22, 0, -0.4), rot={('Spine', 'L'): 20, ('Spine1', 'L'): 12, ('Head', 'L'): 30, ('Spine', 'F'): 4},
          aim={'LeftArm': (0.15, 0.3, -0.95), 'RightArm': (0.1, -0.3, -0.95)}, legs={'L': (0.36, 0, 0), 'R': (-0.12, 0, 0)}, down=True),
        # pitches onto his face
        K(42, 'in', tilt=[('L', 88)], root=(0.95, 0, -0.86), rot={('Head', 'U'): -30, ('Head', 'L'): -10}, waim=KAE_LIE, down=True),
        K(45, 'out', tilt=[('L', 83)], root=(0.97, 0, -0.85), rot={('Head', 'U'): -36, ('Head', 'L'): -16}, waim=KAE_LIE, down=True),
        K(52, tilt=[('L', 90)], root=(0.97, 0, -0.86), rot={('Head', 'U'): -42, ('Head', 'L'): -20}, waim=KAE_LIE, down=True),
        K(72, tilt=[('L', 90)], root=(0.97, 0, -0.86), rot={('Head', 'U'): -42, ('Head', 'L'): -20}, waim=KAE_LIE, down=True),
    ])

# ------------------------------------------------------------------------------------------------------ Ironhowl
# The boss goes down like a felled giant: a last howl to the sky with his arms flung wide, his legs go and he drops
# onto both knees with a thud, sways there upright a beat, and topples over sideways onto his right side, knees still
# bent, the top arm falling across in front of him.
IH_SIDE = merge(legs_lie((0.6, 0.06, -0.8), (-0.5, 0.06, -0.87), (0.5, 0.06, -0.87), (-0.6, 0.06, -0.8)),
                {'RightArm': (0.85, 0.06, 0.5), 'RightForeArm': (0.95, 0.06, 0.3), 'LeftArm': (0.6, 0.25, -0.75), 'LeftForeArm': (0.85, 0.3, -0.4)})
# v2 (2026-12-06): the killing blow snaps the boss's head and chest back on frame 3; he throws his arms out wide (the
# forearms too: v1 aimed only the upper arms, so the howl read as the guard pose) for a short howl (f7-14), his legs
# go and he drops onto both knees with a thud (f24, small rebound), sways upright one beat, and topples onto his right
# side (impact f44, v1 took until f54), the top arm swinging across a beat after the body.
IH_HANG = {'LeftArm': (0.0, 0.15, -0.99), 'RightArm': (0.05, -0.2, -0.98), 'LeftForeArm': (-0.05, 0.12, -0.99), 'RightForeArm': (0.12, -0.15, -0.98)}
# Derek 2026-12-13: no arms thrown up at the start; they hang loose (see VES_HANG).
IH_FRONT = merge(legs_lie((0.75, 0.05, -0.65), (-0.85, 0.05, -0.5), (0.75, -0.05, -0.65), (-0.85, -0.05, -0.5)),
                 {'LeftArm': (0.7, 0.3, -0.65), 'LeftForeArm': (0.95, 0.1, -0.3), 'RightArm': (0.7, -0.3, -0.65), 'RightForeArm': (0.95, -0.1, -0.3)})
SPECS['ironhowl'] = dict(
    rig=A + r'\enemies\3d\ironhowl\IRONHOWL_rig.fbx', stance=A + r'\enemies\3d\ironhowl\IRONHOWL_rig_attack.fbx', frame=None,
    dest=A + r'\enemies\3d\ironhowl\IRONHOWL_rig_dying.fbx', armature_only=True,
    lag={'Head': 3, 'LeftArm': 2, 'RightArm': 2, 'LeftForeArm': 4, 'RightForeArm': 4},
    keys=[
        K(0),
        K(3, 'out3', root=(-0.07, 0, 0.01), rot={('Spine', 'L'): -12, ('Spine1', 'L'): -10, ('Spine2', 'L'): -8, ('Head', 'L'): -28},
          aim=IH_HANG, legs=PLANT),
        K(8, root=(-0.08, 0, 0.03), rot={('Spine', 'L'): -16, ('Spine1', 'L'): -14, ('Spine2', 'L'): -10, ('Head', 'L'): -42},
          aim=IH_HANG, legs=PLANT),
        K(14, root=(-0.07, 0, 0.02), rot={('Spine', 'L'): -14, ('Spine1', 'L'): -12, ('Spine2', 'L'): -8, ('Head', 'L'): -38},
          aim=IH_HANG, legs=PLANT),
        # legs go: both knees hit
        K(24, 'in', root=(0.08, 0, -0.55), rot={('Spine', 'L'): 14, ('Spine1', 'L'): 10, ('Spine2', 'L'): 6, ('Head', 'L'): 26},
          aim={'LeftArm': (0.1, 0.3, -0.95), 'RightArm': (0.1, -0.3, -0.95), 'LeftForeArm': (0.2, 0.2, -0.95), 'RightForeArm': (0.2, -0.2, -0.95)},
          legs={'L': (-0.02, 0, 0), 'R': (-0.02, 0, 0)}, down=True),
        K(27, 'out', root=(0.08, 0, -0.51), rot={('Spine', 'L'): 22, ('Spine1', 'L'): 15, ('Spine2', 'L'): 8, ('Head', 'L'): 36},
          aim={'LeftArm': (0.15, 0.3, -0.92), 'RightArm': (0.15, -0.3, -0.92)}, legs={'L': (-0.02, 0, 0), 'R': (-0.02, 0, 0)}, down=True),
        # Derek 2026-12-14: "he shouldn't just flip sideways at the end". From the kneel he sways, then pitches FORWARD and
        # drops onto his chest and forearms, settling face down. No roll onto the side.
        K(34, tilt=[('L', 8)], root=(0.06, 0, -0.52), rot={('Spine', 'L'): 6, ('Spine1', 'L'): 4, ('Head', 'L'): 12},
          aim={'LeftArm': (0.1, 0.25, -0.95), 'RightArm': (0.1, -0.35, -0.92)}, legs={'L': (-0.02, 0, 0), 'R': (-0.02, 0, 0)}, down=True),
        K(38, 'lin', tilt=[('L', 26)], root=(0.1, 0, -0.56), rot={('Spine', 'L'): 10, ('Head', 'L'): 14},
          aim={'LeftArm': (0.3, 0.3, -0.9), 'RightArm': (0.3, -0.3, -0.9)}, down=True),
        K(44, 'in', tilt=[('L', 76)], root=(0.2, 0, -0.8), rot={('Spine', 'L'): 12, ('Head', 'L'): 10}, aim=IH_FRONT, down=True),
        K(47, 'out', tilt=[('L', 72)], root=(0.2, 0, -0.78), rot={('Spine', 'L'): 14, ('Head', 'L'): 14}, aim=IH_FRONT, down=True),
        K(53, 'io', tilt=[('L', 80)], root=(0.21, 0, -0.8), rot={('Spine', 'L'): 14, ('Head', 'L'): 16}, aim=IH_FRONT, down=True),
        K(76, tilt=[('L', 82)], root=(0.21, 0, -0.8), rot={('Spine', 'L'): 16, ('Head', 'L'): 18}, aim=IH_FRONT, down=True),
    ])

if os.sep == '/':  # running off Windows: the spec paths are written with backslashes
    for _s in SPECS.values():
        for _k in ('rig', 'stance', 'dest'):
            if _s.get(_k):
                _s[_k] = _s[_k].replace('\\', '/')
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
