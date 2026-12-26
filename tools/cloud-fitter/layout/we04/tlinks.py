# tlinks.py vol mat state.pkl [ids]: links (E slots) of the material's triangles in the given state, in processing order
import sys,pickle; sys.path.insert(0,'tools')
from fsim2 import *; import fastnb,rep
V=int(sys.argv[1]); M=sys.argv[2]
b=Base2('committed/pkx.csv','committed/store/we04multi04.txt'); nb=fastnb.install(b)
st=dict(b.state); st.update(pickle.load(open(sys.argv[3],'rb')))
T=b.build(st); sl=b.mats[(V,M)]; G=[T[i] for i in sl]
idx={fastnb.gid(t):k for k,t in enumerate(G)}
EPS=rep.EPS; same=lambda a,ca,b2,cb: all(abs(a['P'][3*ca+q]-b2['P'][3*cb+q])<EPS for q in range(3))
def edge(c0,c1): return 0 if {c0,c1}=={0,1} else (1 if c0+c1==3 else 2)
n=len(G); E=[[-1,-1,-1] for _ in G]; nf=[0]*n; log=[]
lab=lambda k:'%d%s'%(G[k]['id'][0],'b' if G[k]['id'][1] else '')
for i in range(n):
    if nf[i]>=3: continue
    near=sorted(j for j in (idx[x] for x in nb.cand.get(fastnb.gid(G[i]),()) if x in idx) if j>i)
    for j in near:
        if nf[i]>=3: break
        ci=[];cj=[]
        for a in range(3):
            if len(ci)>=2: break
            for bb in range(3):
                if same(G[i],a,G[j],bb): ci.append(a); cj.append(bb); break
        if len(ci)!=2: continue
        E[i][edge(*ci)]=j; nf[i]+=1; E[j][edge(*cj)]=i; nf[j]+=1
        log.append('%s[%d]=%s %s[%d]=%s'%(lab(i),edge(*ci),lab(j),lab(j),edge(*cj),lab(i)))
ids=set(sys.argv[4].split(',')) if len(sys.argv)>4 else None
for k in range(n):
    if ids is None or str(G[k]['id'][0]) in ids:
        print(k,lab(k),'N',[round(x,2) for x in G[k]['N']],'E',[lab(j) if j>=0 else '-' for j in E[k]])
print(' | '.join(l for l in log if ids is None or any(l.startswith(x) or l.startswith(x+'b') for x in ids)))
