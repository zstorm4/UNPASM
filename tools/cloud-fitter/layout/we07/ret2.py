# retail charts from retail texels: per tri, offset along own axis; group by (vol,axis,offset) and split by edge connectivity.
# order from ord_nf.pkl boxes (U,V). -> ret2.pkl {v:[(frozenset rows, U, V, ax)]} in retail order
import sys,pickle,collections,numpy as np; sys.path.insert(0,'/home/user/work/we07/swarm/agentC/tools')
from s7 import *
w=pickle.load(open(sys.argv[1],'rb'))
lum=LUM
grp=collections.defaultdict(list); bad=0
for i in range(w.n):
    N,ax=w.nrm(i,0); u=1 if ax==0 else 0; vv=1 if ax==2 else 2
    ou=[w.R[i,2*c]-float(w.P[i,3*c+u])/lum for c in range(3)]; ov=[w.R[i,2*c+1]-float(w.P[i,3*c+vv])/lum for c in range(3)]
    if max(ou)-min(ou)>0.05 or max(ov)-min(ov)>0.05: bad+=1
    grp[(int(w.vol[i]),ax,round(np.mean(ou)*20),round(np.mean(ov)*20))].append(i)
print('inconsistent tris',bad)
charts=collections.defaultdict(list)
for k,L in grp.items():
    Ls=set(L); seen=set()
    for i in L:
        if i in seen: continue
        comp=[i]; seen.add(i); st=[i]
        while st:
            a=st.pop()
            for j in w.part[a]:
                if j in Ls and j not in seen: seen.add(j); comp.append(j); st.append(j)
        # box place: U = off_u -0.5 + Min_u/lum
        P=w.P[comp].reshape(-1,3); ax=k[1]; u=1 if ax==0 else 0; vv=1 if ax==2 else 2
        L32=f32(lum); inv=float(f32(1)/L32)
        mn=[float(f32(float(L32)*math.floor(rnd3(P[:,q].min())*inv))) for q in range(3)]
        i0=comp[0]
        U=w.R[i0,0]-(float(w.P[i0,u])-mn[u])/lum-0.5; V=w.R[i0,1]-(float(w.P[i0,vv])-mn[vv])/lum-0.5
        charts[k[0]].append((frozenset(comp),int(round(U)),int(round(V)),ax,abs(U-round(U))+abs(V-round(V))))
o=pickle.load(open('/home/user/work/we07/sim/ord_nf.pkl','rb'))
out={}
for v in sorted(charts):
    ch,order=o[v]; rank={(ch[c]['U'],ch[c]['V']):n for n,c in enumerate(order)}
    L=charts[v]; miss=[c for c in L if (c[1],c[2]) not in rank]
    dev=max(c[4] for c in L)
    L.sort(key=lambda c:rank.get((c[1],c[2]),10**6))
    out[v]=[c[:4] for c in L]
    print(v,'charts',len(L),'unranked',len(miss),'maxdev',round(dev,3),'ord_nf',len(order))
pickle.dump(out,open(sys.argv[2],'wb'))
