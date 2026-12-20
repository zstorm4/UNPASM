import sys,pickle,collections,numpy as np
import capsim as C
from load13 import lmvload
from PIL import Image
f=open('suns.ld'); nm=f.readline().split()[2:]
sun=collections.defaultdict(list)
for L in f:
    a=L.split(); m=C.MAPI.get(a[0])
    if m is None or int(a[1])<0: continue
    for t in a[6:]:
        n,val=t.split(':')
        if n=='sky': continue
        sun[nm[int(n)]].append((m,int(a[2]),int(a[1]),np.array([float(q) for q in val.split('/')])))
d0=sum(np.abs(x).sum() for *_,x in C.per['lmfit001']); d1=sum(np.abs(x).sum() for *_,x in sun['sun_2_2'])
print('check centre variant = lmfit001 total',round(d0),round(d1))
A,Bt,T=lmvload(C.BK+'we06multi06.lmv')
TG=[np.array(Image.open(C.BK+'tga/%smulti06.tga'%n).convert('RGB')).astype(float) for n in C.MAPN]
bias=np.zeros((256,3))
for c in range(3):
    u=np.concatenate([TG[m][:,:,c].ravel() for m in range(4)]); d=np.concatenate([(Bt[m]-TG[m])[:,:,c].ravel() for m in range(4)])
    for lv in range(0,256,8):
        s=(u>=lv)&(u<lv+8)
        if s.sum()>30: bias[lv:lv+8,c]=d[s].mean()
rows=pickle.load(open('rows33.pkl','rb'))
# vectorized sampling
idx=[[] for _ in range(4)]; 
P=[(r['b'],s['tb'],s['r']) for r in rows for s in r['S']]
R=np.array([p[2] for p in P])
def val(o):
    out=np.zeros((len(P),3))
    for k,(m,tb,rv) in enumerate(P):
        out[k]=sum(w*o[m][y,x] for y,x,w in tb)
    return out
def err(o):
    v=val(o); vb=v+np.stack([bias[np.clip(v[:,c].astype(int),0,255),c] for c in range(3)],1)
    return ((vb-R)**2).sum(0)
raw0=[r.copy() for r in C.raw]
def bake_with(sunname,scale=1.0):
    for m in range(4): C.raw[m]=raw0[m].copy()
    for m,v,u,x in C.per['lmfit001']: C.raw[m][v,u]-=x
    for m,v,u,x in sun[sunname]: C.raw[m][v,u]+=x*scale
    o=C.bake(); 
    for m in range(4): C.raw[m]=raw0[m]
    return o
E=np.load('E.npy'); TOT=(E**2).sum(0); NP=len(P)
e0=err(C.bake()); print('base sim err',e0.round(0))
res={}
for i in range(5):
    for j in range(5):
        for sc in ((1.0,) if (i,j)!=(2,2) else (0.97,1.0,1.03)):
            e=err(bake_with('sun_%d_%d'%(i,j),sc)); res[(i,j,sc)]=e
            print('sun_%d_%d x%.1f err change %+.2f%%  est score %+.4f'%(i,j,sc,100*(e.sum()-e0.sum())/e0.sum(),np.sqrt((TOT+e-e0)/NP).mean()-np.sqrt(TOT/NP).mean()),flush=True)
pickle.dump(res,open('suneval.pkl','wb'))
