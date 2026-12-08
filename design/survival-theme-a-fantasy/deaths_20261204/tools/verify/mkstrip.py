"""mkstrip.py DIR TAG OUT frames views [cols]: grid of rendered frames cropped to the union of the moving body."""
import sys, numpy as np
from PIL import Image, ImageDraw, ImageChops
d,tag,out=sys.argv[1:4]; fr=[int(x) for x in sys.argv[4].split(',')]; views=sys.argv[5].split(','); cols=int(sys.argv[6]) if len(sys.argv)>6 else 6
tiles=[]
for v in views:
    ims=[Image.open(f'{d}/{tag}_{v}_{f:04d}.png').convert('RGB') for f in fr]
    # body pixels: bright grey shading vs floor/background; union bbox
    box=None
    for im in ims:
        a=np.asarray(im).astype(int); m=(a.max(2)-a.min(2)<12)&(a.mean(2)>120)
        ys,xs=np.where(m)
        if len(xs):
            b=[xs.min(),ys.min(),xs.max(),ys.max()]
            box=b if box is None else [min(box[0],b[0]),min(box[1],b[1]),max(box[2],b[2]),max(box[3],b[3])]
    pad=10; box=[max(0,box[0]-pad),max(0,box[1]-pad),min(ims[0].width,box[2]+pad),min(ims[0].height,box[3]+pad)]
    for f,im in zip(fr,ims):
        c=im.crop(box); ImageDraw.Draw(c).text((3,3),f'{v} f{f}',fill=(255,255,0)); tiles.append(c)
w=max(t.width for t in tiles); h=max(t.height for t in tiles)
rows=(len(tiles)+cols-1)//cols
s=Image.new('RGB',(w*cols,h*rows),(20,20,20))
for i,t in enumerate(tiles): s.paste(t,((i%cols)*w,(i//cols)*h))
s.save(out); print(s.size)
