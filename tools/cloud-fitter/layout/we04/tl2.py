# tl2.py vol mat ids init.pkl...: links of given fronts (vol-wide local evaluator), with link log
import sys,pickle
V,M,ids=sys.argv[1],sys.argv[2],sys.argv[3]; sys.argv=[sys.argv[0],V,M,ids,'0']+sys.argv[4:]
sys.path.insert(0,'tools'); import osearch as O, fastnb, rep
V=int(V); ids=[int(x) for x in ids.split(',')]
T=O.b.build(O.st0); G=[T[i] for i in O.sl]; idx={fastnb.gid(t):k for k,t in enumerate(G)}
EPS=rep.EPS; same=lambda a,ca,b2,cb: all(abs(a['P'][3*ca+q]-b2['P'][3*cb+q])<EPS for q in range(3))
def edge(c0,c1): return 0 if {c0,c1}=={0,1} else (1 if c0+c1==3 else 2)
n=len(G); E=[[-1,-1,-1] for _ in G]; nf=[0]*n; log=[]
lab=lambda k:'%d:%s:%d%s'%(G[k]['vol'],G[k]['mat'],G[k]['id'][0],'b' if G[k]['id'][1] else '')
want=set(k for k,g in enumerate(G) if g['vol']==V and g['mat']==M and g['id'][0] in ids)
for i in range(n):
    if nf[i]>=3: continue
    near=sorted(j for j in (idx[x] for x in O.nb.cand.get(fastnb.gid(G[i]),()) if x in idx) if j>i)
    for j in near:
        if nf[i]>=3: break
        ci=[];cj=[]
        for a in range(3):
            if len(ci)>=2: break
            for bb in range(3):
                if same(G[i],a,G[j],bb): ci.append(a); cj.append(bb); break
        if len(ci)!=2: continue
        E[i][edge(*ci)]=j; nf[i]+=1; E[j][edge(*cj)]=i; nf[j]+=1
        if i in want or j in want: log.append('%s[%d]=%s/%s[%d]'%(lab(i),edge(*ci),lab(j),lab(j),edge(*cj)))
for k in sorted(want): print(k,lab(k),'N',[round(x,3) for x in G[k]['N']],'E',[lab(j) if j>=0 else '-' for j in E[k]])
print(' | '.join(log))
