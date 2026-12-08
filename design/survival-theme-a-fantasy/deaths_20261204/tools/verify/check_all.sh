#!/bin/bash
# check_all.sh TAG FBXDIR [IH_FBX]: limitcheck every dying clip in FBXDIR -> work/v3/check/TAG_*.json, then a table
B=/workspace/death_upgrade/tools_bin/blender-5.2.2-linux-x64/blender; V=/workspace/death_upgrade/verify; O=/workspace/death_upgrade/work/v3/check
mkdir -p $O
for f in $(find $2 -name "*_dying.fbx" ! -name "IRONHOWL*"); do n=$(basename $f _dying.fbx); n=${n%%_*}; echo "$f $O/$1_$n.json"; done > /tmp/chk_$1.txt
[ -n "$3" ] && echo "$3 $O/$1_IRONHOWL.json ironhowl" >> /tmp/chk_$1.txt
cat /tmp/chk_$1.txt | xargs -P 6 -L1 bash -c "$B -b --python $V/limitcheck.py -- \$0 \$1 \$2 2>&1 | grep -E 'LIMITCHECK|Error'"
