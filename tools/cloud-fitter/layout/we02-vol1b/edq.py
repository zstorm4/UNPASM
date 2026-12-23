# edq.py vol mat:tri ... : for each named triangle, its candidate partners and which edge (0:c0c1,1:c1c2,2:c2c0) they share
import sys; sys.path.insert(0,'tools')
from eng import *
e=Eng(); V=int(sys.argv[1])
lab=lambda g:'%s:%d%s'%(g[1],g[2],'b' if g[3] else '')
byl={}
for t in e.gl:
    g=fastnb.gid(t)
    if g[0]==V: byl[lab(g)]=t
for a in sys.argv[2:]:
    t=byl[a]; g=fastnb.gid(t); out=[]
    for h in sorted(e.nb.cand.get(g,())):
        u=byl.get(lab(h))
        if u is None: continue
        ci=[];cj=[]
        for x in range(3):
            if len(ci)>=2: break
            for y in range(3):
                if same(t,x,u,y): ci.append(x); cj.append(y); break
        if len(ci)==2: out.append('%s@e%d/e%d'%(lab(h),edge(*ci),edge(*cj)))
    print(a,' '.join(out))
