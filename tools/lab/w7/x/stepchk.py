# reads only: art alpha against retail's compiled 4-bit alpha, to learn the compressor's rounding (and the mips' rule). Nothing is written.
import sys,os,struct,collections; sys.path.insert(0,'.'); import lmdiff
rd,_=lmdiff.rd('D:/unpasm-source/Original_Sources/retailxbox.mst')
A={}
for r,d,fs in os.walk('D:/UNPASM/PASM/Art'):
    for x in fs:
        if x.lower().endswith('.tga'): A.setdefault(x[:-4].lower(),os.path.join(r,x))
R=collections.defaultdict(collections.Counter); used=0; mip=collections.Counter()
for n,p in sorted(A.items()):
    try: b=rd(n+'.tga')
    except Exception: continue
    t=open(p,'rb').read(); W,H=t[12]|t[13]<<8,t[14]|t[15]<<8
    if t[2]!=2 or t[16]!=32 or len(b)<128+W*H: continue
    o=18+t[0]; al=[[t[o+((y if t[17]&0x20 else H-1-y)*W+x)*4+3] for x in range(W)] for y in range(H)] if W*H<=65536 else None
    if al is None: continue
    S={a for r in al for a in r}
    if S<={0,255}: continue
    def nib(off,w,h): 
        g=[[0]*w for _ in range(h)]
        for by in range(h//4):
            for bx in range(w//4):
                q=off+(by*(w//4)+bx)*16
                for i in range(16): g[by*4+i//4][bx*4+i%4]=b[q+i//2]>>(4*(i&1))&15
        return g
    if len(b)-128<W*H or not (W>=8 and H>=8): continue
    g=nib(128,W,H); off=sum(abs(g[y][x]-(al[y][x]+8)//17)>1 for y in range(H) for x in range(W))
    if off>W*H*.002: continue
    used+=1
    for y in range(H):
        for x in range(W): R[al[y][x]][g[y][x]]+=1
    if len(b)-128>=W*H+W*H//4 and W>=16 and H>=16:
        g1=nib(128+W*H,W//2,H//2)
        for y in range(H//2):
            for x in range(W//2): mip[g1[y][x]==(((al[2*y][2*x]+al[2*y][2*x+1]+al[2*y+1][2*x]+al[2*y+1][2*x+1])//4)+8)//17]+=1
    if used>=150: break
print('textures',used); bad=0; tot=0
for a in sorted(R):
    w=(a+8)//17; tot+=sum(R[a].values()); bad+=sum(c for k,c in R[a].items() if k!=w)
print('texels',tot,'not by nearest',bad)
for a in (7,8,9,24,25,26,212,213,214,229,230,246,247,248): print(a,dict(R[a]))
print('mip 1 by average, cut, nearest:',dict(mip))
