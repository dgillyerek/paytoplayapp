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
