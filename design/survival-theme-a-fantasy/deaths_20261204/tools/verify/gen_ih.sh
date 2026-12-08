#!/bin/bash
# gen_ih.sh OUT : Ironhowl generate -> Mixamo retarget -> preview on the mesh rig
set -e
O=$(realpath -m $1); B=/workspace/death_upgrade/tools_bin/blender-5.2.2-linux-x64/blender; A=/workspace/death_upgrade/art/enemies/3d/ironhowl
export DEATH_ART=/workspace/death_upgrade/art
mkdir -p $O/fbx $O/logs $O/ih
$B -b --python /workspace/death_upgrade/gen/chars.py -- $O/fbx ironhowl > $O/logs/ironhowl.log 2>&1
grep -E "DEATH (baked|polished|limits)|Error|Trace" $O/logs/ironhowl.log | sed 's/^/ironhowl: /'
(cd /workspace/ironhowl/work && python3 retarget.py $A/IRONHOWL_rig_dying.fbx $O/fbx/IRONHOWL_rig_dying_blender.fbx $O/fbx/IRONHOWL_rig_dying.fbx)
$B -b --python /workspace/death_upgrade/verify/ih_preview.py -- $A/IRONHOWL_rig.fbx $O/fbx/IRONHOWL_rig_dying.fbx $O/ih/IH_preview.fbx 2>&1 | grep PREVIEW
