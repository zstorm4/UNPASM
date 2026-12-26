# x7.py blk(a,b,..) statefiles: try the block at every position of material 14 (vol 1); report best (first, count) and whether block ok
import sys,pickle; sys.path.insert(0,'tools')
from eng import *
e=Eng(); b=e.b; st=dict(b.state); V=1; M='14'
blk=[int(x) for x in sys.argv[1].split(',')]
for p in sys.argv[2:]: st.update(pickle.load(open(p,'rb')))
r,d,T=e.evaluate(st,[V],strict=False); f0=d[V][0]; F=list(st[(V,M)]['F']); best=None
rest=[x for x in F if x not in blk]
for order in (blk,blk[::-1]):
    for q in range(len(rest)+1):
        nF=rest[:q]+order+rest[q:]; s2=dict(st); s2[(V,M)]=dict(st[(V,M)],F=nF); fl={}
        r2,d2,T2=e.evaluate(s2,[V],flags=fl,strict=False); f2=d2[V][0]
        okb=all(fl.get((V,M,x,False)) for x in blk)
        v=(okb,f2>=f0,f2,r2[V])
        if best is None or v>best[0]: best=(v,nF); print(q,order,v,flush=True)
pickle.dump({(V,M):dict(st[(V,M)],F=best[1])},open('runs/x7.pkl','wb'))
