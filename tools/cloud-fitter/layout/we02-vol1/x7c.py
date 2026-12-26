# x7c.py blk statefiles: the block at every position of material 14 (vol 1), canonical twins; best (first, count) -> runs/x7c.pkl
import sys,pickle; sys.path.insert(0,'tools')
from eng import *
import canon
e=Eng(); b=e.b; st=dict(b.state); V=1; M='14'
blk=[int(x) for x in sys.argv[1].split(',')]
for p in sys.argv[2:]: st.update(pickle.load(open(p,'rb')))
r,d,T=e.evaluate(st,[V],strict=False); f0=d[V][0]; F=list(st[(V,M)]['F']); best=((f0,r[V]),None); print('start',best[0])
rest=[x for x in F if x not in blk]
for order in (blk,blk[::-1]) if len(blk)>1 else (blk,):
    for q in range(len(rest)+1):
        nF=canon.canonF(b,V,M,rest[:q]+order+rest[q:]); s2=dict(st); s2[(V,M)]=dict(st[(V,M)],F=nF)
        r2,d2,T2=e.evaluate(s2,[V],strict=False); v=(d2[V][0] if d2[V][0] is not None else 10**6,r2[V])
        if v>best[0]: best=(v,nF); print(q,order,v,flush=True)
if best[1]: pickle.dump({(V,M):dict(st[(V,M)],F=best[1])},open('runs/x7c.pkl','wb'))
print('best',best[0])
