# nbq.py vol mat:tri ... : candidate partners of the named triangles (gid labels), normals dot vs first
import sys; sys.path.insert(0,'tools')
from eng import *
e=Eng(); b=e.b; V=int(sys.argv[1])
lab=lambda g:'%d/%s:%d%s'%(g[0],g[1],g[2],'b' if g[3] else '')
byl={}
for t in e.gl: byl[lab(fastnb.gid(t))]=t
for a in sys.argv[2:]:
    t=byl['%d/%s'%(V,a)]; g=fastnb.gid(t)
    ps=sorted(e.nb.cand.get(g,()),key=lambda x:(x[0],int(x[1]),x[2],x[3]))
    out=[]
    for h in ps:
        u=byl.get(lab(h)); d=sum(x*y for x,y in zip(t['N'],u['N'])) if u else 0
        out.append('%s(%.2f,ax%d)'%(lab(h),d,rep.axis(u['N']) if u else -1))
    print(a,'ax',rep.axis(t['N']),'N',['%.2f'%x for x in t['N']],':',' '.join(out))
