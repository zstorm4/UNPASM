# view.py <tris.pkl> <out.png> <maps,> <x0 x1 y0 y1 z0 z1> <proj e.g. xz> [scale] [mode diff|ret|ours] [lights file]
import sys,pickle,numpy as np
from PIL import Image,ImageDraw
T=pickle.load(open(sys.argv[1],'rb')); out=sys.argv[2]; maps=[int(m) for m in sys.argv[3].split(',')]
bx=[float(v) for v in sys.argv[4:10]]; proj=['xyz'.index(ch) for ch in sys.argv[10]]
S=float(sys.argv[11]) if len(sys.argv)>11 else 8; mode=sys.argv[12] if len(sys.argv)>12 else 'diff'
lo=np.array([bx[0],bx[2],bx[4]]); hi=np.array([bx[1],bx[3],bx[5]])
W=int((hi[proj[0]]-lo[proj[0]])*S)+1; H=int((hi[proj[1]]-lo[proj[1]])*S)+1
im=Image.new('RGB',(W,H),(255,255,255)); dr=ImageDraw.Draw(im)
items=[]
for a,b,P,x,y in T:
    if a not in maps: continue
    C=P[1:]; c=C.mean(0)
    if np.any(c<lo) or np.any(c>hi): continue
    depth=c[3-proj[0]-proj[1]]
    items.append((depth,C,x,y))
items.sort(key=lambda t:t[0])  # draw far (low) first: viewer looks from +depth
for depth,C,x,y in items:
    pts=[((p[proj[0]]-lo[proj[0]])*S,(hi[proj[1]]-p[proj[1]])*S) for p in C]
    if mode=='diff':
        d=(y-x).mean(); t=max(-1,min(1,d/40))
        col=(255,int(255*(1-t)),int(255*(1-t))) if t>0 else (int(255*(1+t)),int(255*(1+t)),255)
    else:
        v=(x if mode=='ret' else y).mean(0); col=tuple(int(min(255,q)) for q in v)
    dr.polygon(pts,fill=col,outline=(0,0,0))
if len(sys.argv)>13:
    for L in open(sys.argv[13]):
        if L.startswith('#'): continue
        a=L.split()
        if len(a)<13 or a[1] not in('0','1'): continue
        p=np.array([float(v) for v in a[2:5]])
        if np.any(p<lo-2) or np.any(p>hi+2): continue
        X=(p[proj[0]]-lo[proj[0]])*S; Y=(hi[proj[1]]-p[proj[1]])*S
        dr.ellipse([X-3,Y-3,X+3,Y+3],fill=(0,160,0)); dr.text((X+4,Y-4),a[0],fill=(0,100,0))
im.save(out)
