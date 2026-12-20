import sys,pickle,itertools,numpy as np
from capsim import *
from load13 import lmvload
A,Bt,T=lmvload(BK+'we06multi06.lmv')
TG=[np.array(Image.open(BK+'tga/%smulti06.tga'%n).convert('RGB')).astype(float) for n in MAPN]
# DXT bias table by level per channel (ours dec - ours unc)
bias=np.zeros((256,3))
for c in range(3):
    u=np.concatenate([TG[m][:,:,c].ravel() for m in range(4)]); d=np.concatenate([(Bt[m]-TG[m])[:,:,c].ravel() for m in range(4)])
    for lv in range(0,256,8):
        s=(u>=lv)&(u<lv+8)
        if s.sum()>30: bias[lv:lv+8,c]=d[s].mean()
rows=pickle.load(open('rows33.pkl','rb'))
P=[(r['b'],s['tb'],s['r']) for r in rows for s in r['S']]
MAPS=tuple(int(x) for x in sys.argv[1].split(','))
P=[p for p in P if p[0] in MAPS]
def err(o):
    e=np.zeros(3)
    for m,tb,rv in P:
        v=sum(w*o[m][y,x] for y,x,w in tb); vb=v+np.array([bias[min(255,int(v[c])),c] for c in range(3)])
        e+=(vb-rv)**2
    return e
base=bake(maps=MAPS); e0=err(base)
NP=17592
def score_delta(e): return (np.sqrt((TOT+e-e0)/NP).mean()-np.sqrt(TOT/NP).mean())
E=np.load('E.npy'); TOT=(E**2).sum(0)
print('base err maps',MAPS,e0.round(0))
lamps=sys.argv[2].split(',')
cur={n:[1.0,1.0,1.0] for n in lamps}; best=e0.sum()
for it in range(3):
    for n in lamps:
        for c in range(3):
            for step in (0.85,0.93,1.07,1.15):
                tr={k:list(v) for k,v in cur.items()}; tr[n][c]*=step
                e=err(bake(tr,maps=MAPS)).sum()
                if e<best-1: best=e; cur=tr; print(it,n,c,step,'err %.0f (%.1f%% of maps err) est score delta %.4f'%(e,100*(e-e0.sum())/e0.sum(),score_delta(err(bake(cur,maps=MAPS)))),flush=True)
print('final',{k:[round(x,3) for x in v] for k,v in cur.items()})
pickle.dump(cur,open('fixfit_%s.pkl'%sys.argv[3],'wb'))
