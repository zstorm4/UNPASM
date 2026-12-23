# lost.py vol statefiles: triangles at place in base but not in the state (eng flags, lmpack semantics), by geometry
import sys,pickle,collections; sys.path.insert(0,'tools')
from eng import *
e=Eng(); b=e.b; V=int(sys.argv[1]); st=dict(b.state)
for p in sys.argv[2:]: st.update(pickle.load(open(p,'rb')))
def okset(s):
    fl={}; r,d,T=e.evaluate(s,[V],flags=fl,strict=False)
    c=collections.Counter()
    for k,ok in fl.items():
        if ok:
            t=b.front.get((k[0],k[1],k[2])) if not k[3] else None
            c[k]+=1
    return r,c,d
r0,c0,_=okset(b.state); r1,c1,d=okset(st)
lost=[k for k in c0 if c0[k]>c1.get(k,0)]
# duplicates: compare by geometry count
def geo(k):
    t=next(t for t in b.T if (t['vol'],t['mat'])+t['id']==k)
    return tuple(sorted(tuple(round(x,2) for x in t['P'][3*c:3*c+3]) for c in range(3)))
g0=collections.Counter(geo(k) for k in c0); g1=collections.Counter(geo(k) for k in c1)
gl=sum(max(0,g0[k]-g1.get(k,0)) for k in g0)
print('base',r0,'state',r1,'first',d[V][0],'lost (labels)',len(lost),'lost (geometry)',gl,sorted(lost)[:20])
