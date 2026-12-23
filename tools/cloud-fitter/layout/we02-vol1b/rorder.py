# Retail chart sets, boxes and placements for one volume, and retail's chart order inferred by replaying the skyline.
import csv,collections,math,sys,numpy as np
def f32(x): return float(np.float32(x))
def rnd(x):
    return f32(float(np.float32(int((float(x)+float(np.float32(0.0005)))*1000.0)))*float(np.float32(0.001)))
def axis(n):
    a=[abs(x) for x in n]; m=max(a); return a.index(m)
def load(path,vol):
    R=[r for r in csv.DictReader(open(path)) if r['vol']==str(vol)]
    R.sort(key=lambda r:int(r['i']))
    for r in R:
        r['P']=[f32(r[c+str(k)]) for k in range(3) for c in 'xyz']; r['N']=[float(r['nx']),float(r['ny']),float(r['nz'])]
        r['key']=(r['material'],r['triangle'],r['back'])
    return R
def box(rows,L):
    Lo=[min(r['P'][3*c+k] for r in rows for c in range(3)) for k in range(3)]
    Hi=[max(r['P'][3*c+k] for r in rows for c in range(3)) for k in range(3)]
    L=f32(L); inv=f32(1/L); Mn=[];S=[]
    for k in range(3):
        lo=f32(L*math.floor(rnd(Lo[k])*inv)); hi=f32(L*math.ceil(rnd(Hi[k])*inv)); Mn.append(lo); S.append(int((hi-lo)*inv)+5)
    ax=axis(rows[0]['N']); au=1 if ax==0 else 0; av=1 if ax==2 else 2
    return Mn,au,av,S[au],S[av]
def retail_groups(R):
    par={}
    def f(x):
        while par[x]!=x: par[x]=par[par[x]]; x=par[x]
        return x
    for i in range(len(R)): par[i]=i
    idx=collections.defaultdict(list)
    for i,r in enumerate(R):
        for k in range(3): idx[(round(float(r['mu%d'%k]),2),round(float(r['mv%d'%k]),2))].append(i)
    for l in idx.values():
        for t in l[1:]: par[f(t)]=f(l[0])
    g=collections.defaultdict(list)
    for i in range(len(R)): g[f(i)].append(i)
    return list(g.values())
def placement(rows,L):
    Mn,au,av,W,H=box(rows,L)
    us=[float(r['mu%d'%c])-(r['P'][3*c+au]-Mn[au])/L-0.5 for r in rows for c in range(3)]
    vs=[float(r['mv%d'%c])-(r['P'][3*c+av]-Mn[av])/L-0.5 for r in rows for c in range(3)]
    return (np.mean(us),np.mean(vs),np.ptp(us),np.ptp(vs)),W,H
