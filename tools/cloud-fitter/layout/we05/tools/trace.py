# trace.py group state.pkl|- vm:t:s ... : link events touching the given triangles (group-local neighbours)
import sys,pickle; sys.path.insert(0,'tools')
from local import *
grp=[(int(x.split(':')[0]),x.split(':')[1]) for x in sys.argv[1].split(',')]
b=Base2('committed/pkp.csv','committed/store/we05multi05.txt'); nb=fastnb.install(b); Lc=Local(b,nb,grp)
st=dict(b.state)
if sys.argv[2]!='-': st.update(pickle.load(open(sys.argv[2],'rb')))
T=b.build(st); G=[T[i] for i in Lc.sl]; gid=fastnb.gid; idx={gid(t):k for k,t in enumerate(G)}; EPS=rep.EPS
W=set()
for a in sys.argv[3:]:
    v,m,t,s=a.split(':'); W.add(idx[(int(v),m,int(t),s=='b')])
nm=lambda k:'%d/%s:%d%s#%d'%(G[k]['vol'],G[k]['mat'],G[k]['id'][0],'b' if G[k]['id'][1] else 'f',k)
same=lambda a,ca,b2,cb: all(abs(a['P'][3*ca+q]-b2['P'][3*cb+q])<EPS for q in range(3))
def edge(c0,c1): return 0 if {c0,c1}=={0,1} else (1 if c0+c1==3 else 2)
n=len(G); E=[[-1,-1,-1] for _ in G]; nf=[0]*n
for i in range(n):
    if nf[i]>=3:
        if i in W: print('SKIP capped',nm(i))
        continue
    near=sorted(j for j in (idx[x] for x in nb.cand.get(gid(G[i]),()) if x in idx) if j>i)
    for j in near:
        if nf[i]>=3:
            if i in W or j in W: print('  cap stops',nm(i),'->',nm(j))
            break
        ci=[];cj=[]
        for a in range(3):
            if len(ci)>=2: break
            for bb in range(3):
                if same(G[i],a,G[j],bb): ci.append(a); cj.append(bb); break
        if len(ci)!=2: continue
        ei,ej=edge(*ci),edge(*cj)
        if i in W or j in W: print('link',nm(i),'slot',ei,'(was %s)'%(nm(E[i][ei]) if E[i][ei]>=0 else '-'),'<->',nm(j),'slot',ej,'(was %s)'%(nm(E[j][ej]) if E[j][ej]>=0 else '-'),'nf',nf[i]+1,nf[j]+1)
        E[i][ei]=j; nf[i]+=1; E[j][ej]=i; nf[j]+=1
