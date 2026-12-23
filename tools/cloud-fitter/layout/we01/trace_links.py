import sys,pickle; sys.path.insert(0,'tools')
from fsim2 import *; import fastnb,rep
b=Base2('committed/pkp.csv','committed/store/we01multi01.txt'); nb=fastnb.install(b)
st=dict(b.state); st.update(pickle.load(open('d_v1.pkl','rb')))
T=b.build(st); idx={fastnb.gid(t):i for i,t in enumerate(T)}
lab=lambda j:(T[j]['mat'],T[j]['id'][0],'b' if T[j]['id'][1] else 'f')
tg=set(idx[(1,'16',t,s)] for t in (2,3,8,11) for s in (False,True))
EPS=rep.EPS
same=lambda a,ca,b_,cb: all(abs(a['P'][3*ca+q]-b_['P'][3*cb+q])<EPS for q in range(3))
def edge(c0,c1): return 0 if {c0,c1}=={0,1} else (1 if c0+c1==3 else 2)
n=len(T); E=[[-1,-1,-1] for _ in T]; nf=[0]*n
for i in range(n):
    if nf[i]>=3: 
        if i in tg: print('skip scan',i,lab(i),'nf',nf[i])
        continue
    g=fastnb.gid(T[i]); near=sorted(j for j in (idx[x] for x in nb.cand.get(g,())) if j>i)
    for j in near:
        if nf[i]>=3: break
        ci=[];cj=[]
        for a in range(3):
            if len(ci)>=2: break
            for c in range(3):
                if same(T[i],a,T[j],c): ci.append(a); cj.append(c); break
        if len(ci)!=2: continue
        E[i][edge(*ci)]=j; nf[i]+=1; E[j][edge(*cj)]=i; nf[j]+=1
        if i in tg or j in tg: print(i,lab(i),'slot',edge(*ci),'<->',j,lab(j),'slot',edge(*cj),' nf',nf[i],nf[j])
for i in sorted(tg): print(i,lab(i),[lab(j) if j>=0 else None for j in E[i]])
