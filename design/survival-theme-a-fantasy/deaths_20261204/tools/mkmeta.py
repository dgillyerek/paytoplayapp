"""Write Unity .meta files for the death FBXs by cloning a sibling clip meta (same rig, same import settings),
with a fresh guid, clip name "dying", lastFrame of the bake, and loopTime as the template had it."""
import os
import re
import uuid

A = r'C:\Development\paytoplayapp\.claude\worktrees\death-animation\Assets\ThemePack\fantasy_kingdom_a\art'
ROWS = [
    (r'heroes\3d\lyra\LYRA_blenderig_dying.fbx', r'heroes\3d\lyra\LYRA_blenderig_attack.fbx.meta', 74),
    (r'heroes\3d\oakenshield\OAKENSHIELD_blenderig_dying.fbx', r'heroes\3d\oakenshield\OAKENSHIELD_blenderig_attack.fbx.meta', 64),
    (r'heroes\3d\rowan\ROWAN_blenderig_dying.fbx', r'heroes\3d\rowan\ROWAN_blenderig_attack.fbx.meta', 56),
    (r'enemies\3d\bonequill\BONEQUILL_blenderig_dying.fbx', r'enemies\3d\bonequill\BONEQUILL_blenderig_attack.fbx.meta', 56),
    (r'enemies\3d\vespera\VESPERA_blenderig_dying.fbx', r'enemies\3d\vespera\VESPERA_blenderig_attack.fbx.meta', 64),
    (r'enemies\3d\nightfang\NIGHTFANG_blenderig_dying.fbx', r'enemies\3d\nightfang\NIGHTFANG_blenderig_attack.fbx.meta', 64),
    (r'enemies\3d\ashwyrm\ASHWYRM_blenderig_dying.fbx', r'enemies\3d\ashwyrm\ASHWYRM_blenderig_attack.fbx.meta', 56),
    (r'heroes\3d\emberfang\EMBERFANG_dragonrig_dying.fbx', r'heroes\3d\emberfang\EMBERFANG_blenderig_attack.fbx.meta', 80),
    (r'heroes\3d\stormcrest\STORMCREST_blenderig_dying.fbx', r'heroes\3d\stormcrest\STORMCREST_blenderig_attack.fbx.meta', 66),
    (r'preview_new_chars\seraphine\SERAPHINE_dying.fbx', r'preview_new_chars\malzareth\MALZARETH_dying.fbx.meta', 68),
    (r'preview_new_chars\kaelen\KAELEN_dying.fbx', r'preview_new_chars\malzareth\MALZARETH_dying.fbx.meta', 72),
]
for fbx, tpl, last in ROWS:
    src = open(os.path.join(A, tpl), encoding='utf-8', newline='').read()
    assert src.count('clipAnimations:\n') + src.count('clipAnimations:\r\n') == 1, tpl
    assert len(re.findall(r'^      lastFrame: \d+', src, re.M)) == 1, tpl
    out = re.sub(r'^guid: [0-9a-f]{32}', 'guid: ' + uuid.uuid4().hex, src, count=1, flags=re.M)
    out = re.sub(r'^      name: .*?(\r?)$', r'      name: "dying"\1', out, count=1, flags=re.M)
    out = re.sub(r'^      lastFrame: \d+', '      lastFrame: ' + str(last), out, count=1, flags=re.M)
    dst = os.path.join(A, fbx) + '.meta'
    open(dst, 'w', encoding='utf-8', newline='').write(out)
    print('meta', os.path.basename(dst), last)
