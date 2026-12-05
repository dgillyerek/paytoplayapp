import sys, numpy as np
from fbxeval import F
A=sys.argv[1]; me=F(sys.argv[2]); gp=F(A+r'\IRONHOWL_rig_ground_pound.fbx'); dn=F(A+r'\IRONHOWL_mixamo_standing_melee_attack_downward.fbx')
np.set_printoptions(precision=3, suppress=True)
for n in ('mixamorig:Hips','mixamorig:Spine','mixamorig:LeftUpLeg'):
    for tag,f,fr in (('death f0',me,0),('death last',me,76),('groundpound f0',gp,0),('downward f0',dn,0)):
        M=f.local(n,fr); print(n,tag,'T',M[:3,3],'Rrow0',M[0,:3])
