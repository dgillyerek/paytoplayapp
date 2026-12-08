"""python3 analyze.py DUMP.npz [...]: motion-quality metrics for a death clip dump (fbxdump.py)."""
import sys, numpy as np, json
def bone_axis_deg(M):
    # angle between consecutive frames' bone rotation (deg), per bone
    R = M[:, :, :3, :3]
    Rn = R / np.linalg.norm(R, axis=2, keepdims=True)
    rel = np.einsum('fbij,fbik->fbjk', Rn[:-1], Rn[1:])
    tr = np.clip((np.trace(rel, axis1=2, axis2=3) - 1) / 2, -1, 1)
    return np.degrees(np.arccos(tr))
def analyze(p):
    d = np.load(p)
    M = d['M']; names = list(d['names']); minz = d['minz']; V = d['verts']
    n = len(minz)
    # as the game shows it: LockedBattleGrounding plants the lowest Unity body-skin point on the floor every frame
    uz = d['uminz'] if 'uminz' in d else minz
    V = V - np.array([0, 0, 1.0])[None, None, :] * uz[:, None, None]
    M = M.copy(); M[:, :, 2, 3] -= uz[:, None]
    game_shift = np.abs(np.diff(uz)).max() if n > 1 else 0.0
    minz = minz - uz
    com = V.mean(axis=1)                      # (f,3) vertex centroid
    top = V[:, :, 2].max(axis=1)
    H = float(top[0])                         # standing height
    sp = np.linalg.norm(np.diff(com, axis=0), axis=1) / H * 30   # heights / s
    acc = np.abs(np.diff(sp))
    ang = bone_axis_deg(M)                    # (f-1, bones)
    feet = [i for i, nm in enumerate(names) if any(k in nm.lower() for k in ('foot', 'toe'))]
    # foot slide: frames where foot head is within 4% H of floor in both frames
    slide = 0.0; slide_f = -1
    for j in feet:
        pz = M[:, j, 2, 3]; pxy = M[:, j, :2, 3]
        for f in range(n - 1):
            if pz[f] - minz[f] < 0.06 * H and pz[f + 1] - minz[f + 1] < 0.06 * H:
                s = np.linalg.norm(pxy[f + 1] - pxy[f]) / H
                if s > slide: slide, slide_f = s, f
    comz = com[:, 2]
    down = int(np.argmax(comz < comz[0] * 0.45)) if (comz < comz[0] * 0.45).any() else -1
    vz = np.diff(comz) * 30 / H
    hold = float(np.abs(np.diff(V[-10:], axis=0)).max() / H)
    topbone = np.argsort(-ang.max(0))[:3]
    r = dict(clip=p.split('/')[-1].replace('.npz', ''), frames=n, H=round(H, 3),
             pen_cm=round(float(minz.min()) * 100, 2), float_cm_end=round(float(minz[-1]) * 100, 2),
             floor_jump_cm=round(float(game_shift) * 100, 2),
             max_com_speed_Hps=round(float(sp.max()), 2), max_com_accel_jump=round(float(acc.max()), 2),
             peak_fall_vz_Hps=round(float(-vz.min()), 2), f_peak_fall=int(vz.argmin()),
             down_frame=down, end_com_height=round(float(comz[-1] / comz[0]), 2),
             max_bone_deg_per_frame=[(names[b], round(float(ang[:, b].max()), 1), int(ang[:, b].argmax())) for b in topbone],
             foot_slide_H_per_frame=round(float(slide), 4), slide_frame=slide_f, last10_motion_H=round(hold, 4),
             still_frames_tail=int(np.argmax(np.abs(np.diff(V[::-1], axis=0)).max(axis=(1, 2)) / H > 0.002)))
    return r
if __name__ == '__main__':
    for p in sys.argv[1:]:
        print(json.dumps(analyze(p)))
