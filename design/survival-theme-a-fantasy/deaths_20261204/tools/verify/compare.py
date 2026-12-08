"""compare.py BEFDIR AFTDIR NAME LAST OUTDIR: side-by-side GIF (before | after) and a 2-row contact sheet."""
import sys, os
from PIL import Image, ImageDraw
bd, ad, name, last, out = sys.argv[1], sys.argv[2], sys.argv[3], int(sys.argv[4]), sys.argv[5]
# optional: labels for the two sides and the file stem (default: BEFORE / AFTER, NAME_before_after)
LB = sys.argv[6] if len(sys.argv) > 6 else 'BEFORE'
LA = sys.argv[7] if len(sys.argv) > 7 else 'AFTER'
STEM = sys.argv[8] if len(sys.argv) > 8 else f'{name}_before_after'
def load(d, f): return Image.open(f'{d}/s_q_{f:04d}.png').convert('RGB')
fr = list(range(0, last + 1))
# common crop box over both sequences (non-background pixels)
def bbox(im):
    bg = im.getpixel((im.width - 2, im.height - 2))
    diff = Image.eval(im.convert('L'), lambda v: 0)
    px = im.load(); W, H = im.size
    return None
import numpy as np
boxes = []
for d in (bd, ad):
    for f in fr[::3] + [last]:
        a = np.asarray(load(d, f)).astype(int)
        bgc = np.median(a[-4:, :, :].reshape(-1, 3), axis=0)
        m = np.abs(a - bgc).sum(2) > 40
        m[:22, :] = False
        ys, xs = np.nonzero(m)
        if len(xs): boxes.append((xs.min(), ys.min(), xs.max(), ys.max()))
x0 = max(0, min(b[0] for b in boxes) - 12); y0 = max(0, min(b[1] for b in boxes) - 12)
x1 = max(b[2] for b in boxes) + 12; y1 = max(b[3] for b in boxes) + 12
def tile(f):
    A = load(bd, f).crop((x0, y0, x1, y1)); B = load(ad, f).crop((x0, y0, x1, y1))
    W, H = A.size; im = Image.new('RGB', (W * 2 + 6, H + 22), (20, 20, 20))
    im.paste(A, (0, 22)); im.paste(B, (W + 6, 22))
    dr = ImageDraw.Draw(im); dr.text((6, 5), f'{name} {LB}  f{f}', fill=(255, 210, 80)); dr.text((W + 12, 5), f'{LA}  f{f}', fill=(120, 255, 140))
    return im
frames = [tile(f) for f in fr]
s = 480 / frames[0].width
if s < 1: frames = [im.resize((int(im.width * s), int(im.height * s)), Image.LANCZOS) for im in frames]
frames += [frames[-1]] * 20  # hold the end a beat
frames[0].save(f'{out}/{STEM}.gif', save_all=True, append_images=frames[1:], duration=33, loop=0, optimize=True)
# contact sheet: 2 rows x 10 evenly spaced frames
pick = [round(i * last / 9) for i in range(10)]
cells = [(load(bd, f).crop((x0, y0, x1, y1)), load(ad, f).crop((x0, y0, x1, y1)), f) for f in pick]
W, H = cells[0][0].size; sc = min(1.0, 220 / W); w, h = int(W * sc), int(H * sc)
sheet = Image.new('RGB', (w * 10, (h + 16) * 2), (20, 20, 20)); dr = ImageDraw.Draw(sheet)
for i, (A, B, f) in enumerate(cells):
    sheet.paste(A.resize((w, h)), (i * w, 16)); sheet.paste(B.resize((w, h)), (i * w, h + 32))
    dr.text((i * w + 4, 2), f'{LB.lower()} f{f}', fill=(255, 210, 80)); dr.text((i * w + 4, h + 18), f'{LA.lower()} f{f}', fill=(120, 255, 140))
sheet.save(f'{out}/{STEM}_sheet.png')
print('OK', name)
