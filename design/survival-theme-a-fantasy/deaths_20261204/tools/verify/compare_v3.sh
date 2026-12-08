#!/bin/bash
# compare_v3.sh NAME V3_FBX LAST TAG: render the v3 clip (work/cmp/NAME/v3_TAG) and write
#   deliver/v3/NAME_v2_v3.gif (+ _sheet.png)  v2 (cached work/cmp/NAME/a) | v3
#   deliver/v3/NAME_v1_v3.gif (+ _sheet.png)  v1 (cached work/cmp/NAME/b) | v3
set -e
B=/workspace/death_upgrade/tools_bin/blender-5.2.2-linux-x64/blender; V=/workspace/death_upgrade/verify
W=/workspace/death_upgrade/work/cmp/$1; O=/workspace/death_upgrade/deliver/v3; mkdir -p $W/v3_$4 $O
F=$(seq -s, 0 $3)
for d in a b; do [ -f $W/$d/s_q_$(printf %04d $3).png ] || { echo "missing cached render $W/$d"; exit 1; }; done
[ -f $W/v3_$4/s_q_$(printf %04d $3).png ] || $B -b --python $V/render_clip.py -- $2 $W/v3_$4 s 360 q $F >/dev/null 2>&1
[ -f $W/v3_$4/s_q_$(printf %04d $3).png ] || { echo "render failed $1"; exit 1; }
python3 $V/compare.py $W/a $W/v3_$4 $1 $3 $O V2 V3 ${1}_v2_v3
python3 $V/compare.py $W/b $W/v3_$4 $1 $3 $O V1 V3 ${1}_v1_v3
echo ok $1
