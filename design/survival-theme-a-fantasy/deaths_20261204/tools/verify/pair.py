"""pair.py NAME TAG frames OUT: v2 (top) vs v3 (bottom) cached renders at the given frames, full size"""
import sys
from PIL import Image, ImageDraw
n, tag, frs, out = sys.argv[1], sys.argv[2], [int(x) for x in sys.argv[3].split(',')], sys.argv[4]
W = '/workspace/death_upgrade/work/cmp/' + n
rows = [('v2', W + '/a'), ('v3', W + '/v3_' + tag)]
ims = [[Image.open(f'{d}/s_q_{f:04d}.png').convert('RGB') for f in frs] for _, d in rows]
w, h = ims[0][0].size
S = Image.new('RGB', (w * len(frs), h * 2))
for r, (lab, _) in enumerate(rows):
    for i, f in enumerate(frs):
        S.paste(ims[r][i], (i * w, r * h)); ImageDraw.Draw(S).text((i * w + 4, r * h + 4), f'{lab} f{f}', fill=(255, 255, 0))
S.save(out)
