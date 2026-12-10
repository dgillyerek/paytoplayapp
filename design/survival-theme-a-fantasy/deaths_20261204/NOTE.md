# Battle deaths (2026-12-04)

Derek: "a full on realistic death, custom for each character". The deaths are keyed by hand in Blender, one per fighter,
and play in the locked battle only. The runner death is unchanged. Each one plays once and holds the lie, in place of the
old shrink into the ground. A fighter whose actor has no death clip still shrinks.

| fighter | file | frames | what it looks like |
|---|---|---|---|
| Lyra | `LYRA_blenderig_dying.fbx` | 0-74 | staggers back, her knees go, and she folds down onto her right side |
| Oakenshield | `OAKENSHIELD_blenderig_dying.fbx` | 0-64 | rocked back two steps, arms fly up, goes over flat on the back like a felled tree |
| Rowan | `ROWAN_blenderig_dying.fbx` | 0-56 | spun by a blow to the right shoulder, crumples onto his left side, curled |
| Bonequill | `BONEQUILL_blenderig_dying.fbx` | 0-56 | a jolt, a shudder, drops straight into a kneeling heap and slumps over to the left |
| Vespera | `VESPERA_blenderig_dying.fbx` | 0-64 | lifted onto her toes, arms thrown wide, drops straight back, limp |
| Seraphine | `SERAPHINE_dying.fbx` | 0-68 | stumbles forward onto hands and knees, holds there, and her arms give: she goes flat on her front |
| Kaelen | `KAELEN_dying.fbx` | 0-72 | lurches forward onto his right knee, swords hanging, sways, and pitches onto his face |
| Nightfang | `NIGHTFANG_blenderig_dying.fbx` | 0-64 | yelps and rears, front legs then hind legs fold, lies on its belly, rolls onto its side |
| Ashwyrm | `ASHWYRM_blenderig_dying.fbx` | 0-56 | rears with a roar, wings flared, topples over backward, wings sprawled |
| Emberfang | `EMBERFANG_dragonrig_dying.fbx` | 0-80 | a last roar to the sky, sinks slowly onto its belly, wings fold down, neck comes down last |
| Stormcrest | `STORMCREST_blenderig_dying.fbx` | 0-66 | one faltering wingbeat, pitches forward and skids down onto its chest, wings open low |
| Ironhowl | `IRONHOWL_rig_dying.fbx` | 0-76 | a last howl, arms flung wide, drops onto both knees, sways, and topples onto his right side |
| Sir Aldric | lite pack `Sword And Shield death` | | the existing Meshy clip |
| Blightroot | creature pack `mutant dying` | | the existing pack clip |
| Vorgath, Malzareth | `VORGATH_dying.fbx`, `MALZARETH_dying.fbx` | | the existing clips, now played on defeat |

`sheets/` has a full-length sheet (`*_dying_sheet.png`) and a three-view sheet of the key frames (`*_dying_end.png`) for each.

## How they were made (bodies, rigs and weights untouched)
- `tools/deathlib.py`: loads the rig and the battle stance (frame 0 of the fighter's attack, or its idle), then
  solves keyposes. Each key sets root travel in hip heights, body tilt, world-axis bone turns, limb aims and foot IK.
  Every frame is baked with a ground pass that plants the body (props excluded) on the floor. The result exports as
  armature plus mesh, a 30 fps `Scene` take.
- `tools/chars.py` (humanoids) and `tools/creatures.py` (Nightfang, Ashwyrm, Emberfang, Stormcrest) hold the keys.
  Usage: `blender -b --python chars.py -- OUT NAME [render] [install]` (Blender 5.2).
- Ironhowl: as with his authored attacks, Blender's export adds an `Armature` root node that stops a clip binding.
  So `chars.py` exports the motion alone, and `../enemies/anim/ironhowl/authored_attacks/tools/retarget.py` writes it into
  a copy of `IRONHOWL_mixamo_standing_melee_attack_downward.fbx`. That run used Blender 5.2's own `python.exe`, with
  `fbxlib` copied from Blender 5.2's `io_scene_fbx`. Locals match to 1e-5. `tools/ironhowl_check.py` confirms that the
  Hips, Spine and leg offsets agree with the shipped ground pound (cm, Y up).
- `tools/mkmeta.py` wrote each clip's `.meta` from a sibling clip of the same rig, so the import settings the actors
  pin already match (no reimport on first play).
- Limp-body pass (2026-12-05, after "the body is often stiff in position. it should fall to the ground and bend in a
  natural way"): `Death._simulate` runs on top of the keyed pose. Each bone (spine, neck, head, limbs, tail, wings) is
  a damped spring toward its keyed world direction, so it trails the fall and overshoots on impact. Once the body is
  down the springs go slack over `limp_frames` and gravity pulls the free parts onto the floor. Each bone end meets the
  floor, so a limb folds where it lands instead of propping the body up. The lag is capped (`max_lag`) so the pose
  stays readable, and IK-planted hands and feet stay keyed. Two details matter. Targets are read before any bone moves,
  so lag does not add up along a chain. The body rests on its trunk and planted limbs (`_support_z`) before the pass,
  not on a free limb poking through the floor; that one folded Lyra in half. Last, `_settle` finds any free part whose mesh still
  reaches below the trunk (Stormcrest's long feather vanes hung half a body height under the wing bones) and turns
  that limb up at its root until it rests on the floor, so the body lies on the ground instead of on its own feathers.
- Checked in Unity with the `DeathShowcase` scene.

## v2 death pass (2026-12-07, Dev audit + rework)

What was wrong with v1 (found by frame-by-frame renders plus `tools/verify/analyze.py`, which applies the game's
`LockedBattleGrounding` rule so the numbers match what the player sees):
- No hit reaction: most deaths started with a slow ease, with no snap on the first 3 frames to say "that blow killed me".
- Dead air: long frozen holds before the fall. Ashwyrm reared for 20 frames, Emberfang stood roaring for 30, Lyra and
  Kaelen knelt for ~25. Then the fall came in a single blend, so it read as a teleport (Ashwyrm, Emberfang).
- Floating or impossible contacts: Seraphine "knelt" with her feet in front of her and hung in a crouch in mid air.
  Rowan's feet rolled onto their sides while he spun, so he looked like he was hopping. Vespera went down stiff as a plank.
- Samey end poses: four humanoids finished as flat face-down or face-up planks.
- Ironhowl (baseline): a finger joint spins 168 deg in one frame at f68 (visible pop), and the clip never comes to rest.
- Lie poses that look wrong: Emberfang's front legs stuck out stiff in the air.

What v2 does:
- deathlib: `polish()` pass (de-spikes per-frame rotation jumps, re-grounds with the game's body filter, eases into a
  clean still hold), firmer dead-body springs (less jelly wobble), `waim=` world-frame limb aims for lie poses, and
  planted feet now keep their full stance orientation (direction AND roll).
- Re-keyed with the beat structure the best games use (hit snap, then reaction/stagger, then buckle, then fall
  accelerating under gravity, then impact with a small rebound, then secondary parts landing a beat later, then a still
  hold): Lyra, Oakenshield, Vespera, Seraphine, Kaelen, Ironhowl, Ashwyrm, Emberfang. Rowan, Bonequill, Nightfang and
  Stormcrest keep their v1 keys and get only the library fixes.
- Same bones, meshes, take names, frame counts and vertex counts as v1. Checked with `tools/verify/compat.py`; the
  `.meta` files are unchanged.

## v3 joint-limit pass (2026-12-07, Derek: "limbs look broken", keep reasonable dexterity while dying)

- `tools/limits.py`: per-bone range-of-motion tables for every rig kind (humanoid, Ironhowl, Nightfang, Ashwyrm,
  Emberfang, Stormcrest). Ball joints are elliptical swing cones (separate front/back/in/out limits around a neutral
  direction) plus a twist limit. Knees, elbows and digits are hinges (flex range, small sideways and twist play).
  Clamping is soft (tanh past the last 25% of range), so a limb slows into its limit instead of hitting a wall.
  Sideways knee/elbow bends turn into hip/shoulder twist (swivel) instead of a broken-looking bend.
- `tools/deathlib.py`: limits apply after the limp simulation and after every polish pass, with a settle pass when the
  body is down. The polish runs 6 passes. Specs can keep chosen bones out of the simulation (`death=dict(skip=...)`).
- `tools/verify/limitcheck.py` (and `check_all.sh`): the gate. It counts limit violations per joint and frame and
  rotation spikes (a step over 40 deg, or over 20 deg and 3x its neighbours). v3 = 0 violations, 0 spikes on all 12.

| clip | v1 violations / spikes | v2 | v3 |
|---|---|---|---|
| Lyra | 416 / 9 | 516 / 1 | 0 / 0 |
| Oakenshield | 252 / 9 | 266 / 1 | 0 / 0 |
| Rowan | 336 / 12 | 310 / 1 | 0 / 0 |
| Bonequill | 449 / 18 | 403 / 0 | 0 / 0 |
| Vespera | 160 / 8 | 189 / 0 | 0 / 0 |
| Seraphine | 461 / 22 | 454 / 1 | 0 / 0 |
| Kaelen | 352 / 17 | 410 / 0 | 0 / 0 |
| Ironhowl | 961 / 18 | 996 / 3 | 0 / 0 |
| Nightfang | 557 / 18 | 540 / 1 | 0 / 0 |
| Ashwyrm | 123 / 6 | 120 / 0 | 0 / 0 |
| Emberfang | 663 / 24 | 828 / 2 | 0 / 0 |
| Stormcrest | 829 / 26 | 758 / 0 | 0 / 0 |

Creature re-keys:
- Emberfang: the front legs fold first (knuckle-under), then the hind legs fold. The legs lie relaxed instead of
  propped stiff. The wings droop and fold, and there is a small roll onto the side.
- Stormcrest: lies like a sphinx, with the lion hind legs splayed and the eagle legs folded at the intertarsal joint.
  The neck lowers to the ground and turns aside. It is no longer propped up on its legs.
- Nightfang: the upper-side legs droop instead of sticking out. Ashwyrm and Nightfang: tails are limited about
  straight-on, so they lie out instead of curling up and propping the body.
- Humanoids: v2 keys kept. Kaelen's end-pose feet and Ironhowl's underside arm re-keyed to stay in range.

Known items: Bonequill now ends face-down and kneeling (v2 rolled onto its side). Stormcrest lies higher than v2 (a
sphinx lie, not a flat sprawl).
## Showcase review fixes (2026-12-09, Derek's play of DeathShowcase)
- **Emberfang, Ashwyrm: "just disappear".** Their rig FBXs keep the armature and the skin at object scale 100 (a cm file). The
  death export used `FBX_SCALE_ALL`, which writes everything at 1 and keys the rig root's scale to 1 in the clip, so playing it
  on the 100x rig shrank the skin to a hundredth. `creatures.py` now exports these two with `fbx_scale = FBX_SCALE_NONE` (all
  local), the same object scales as their rig FBXs; both regenerated, same keys. Nightfang, Stormcrest and the humanoids
  already export at 1 like their rigs and were fine.
- **Vorgath: "does nothing".** `VORGATH_dying.fbx` was a copy of Malzareth's death (a Mixamo humanoid with Hips), bound to none of
  Vorgath's bones (0 of 175 curves resolved), so the clip played onto nothing. New hand-keyed death on his own rig
  (`creatures.py vorgath`): hit and rock back, the legs give, he pitches forward onto his chest, arms and head drop.
- **Nightfang** ends and holds at f30 (the belly lie); the roll onto his side (f30-f64) is no longer played. `DyingLastFrame` and the
  clip's `lastFrame` in the .meta are 30; the FBX keeps all 64 frames.
- **Lyra**: the staff leaves the hand when the death starts and falls flat behind her
  (`BattleDeath.HeldPropDropFighters`, `BlenderRigAttackDriver.DropIdlePropsForDeath`); riding the hand it ran through her
  lower legs once she lay on her side.
- **Rowan**: no yaw, no roll onto the side, no sideways root travel; same beats and timing, he folds forward onto his knees and chest.
- **Sir Aldric**: the Mixamo death clip opens with a flail (right arm thrown out and up, blade pointing back, left arm folding
  into the ribs). For the first 0.75 s the arms and fingers stay on the idle pose he stood in (layer with an arm mask, same grip),
  then release over 0.45 s into the clip. Body, fall and hold are the clip's own.
