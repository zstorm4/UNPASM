import csv,collections,math,numpy as np
import os
R=list(csv.DictReader(open(os.environ.get('PKX','cur/pkx.csv'))))
R.sort(key=lambda r:int(r['i']))
EPS=0.01
def mk(r): 
    P=[float(r[c+str(k)]) for k in range(3) for c in 'xyz']
    return dict(vol=int(r['vol']),mat=r['material'],tri=int(r['triangle']),back=r['back']!='0',P=P,N=[float(r['nx']),float(r['ny']),float(r['nz'])],row=r)
BASE=[mk(r) for r in R]
def axis(n):
    a=[abs(x) for x in n]; m=max(a); return a.index(m)
def neighbours(T):
    n=len(T); grid=collections.defaultdict(list)
    cell=lambda x: math.floor(x/EPS)
    for i,t in enumerate(T):
        for c in range(3):
            k=(cell(t['P'][3*c]),cell(t['P'][3*c+1]),cell(t['P'][3*c+2])); L=grid[k]
            if not L or L[-1]!=i: L.append(i)
    cen=[];rad=[]
    for t in T:
        o=[];cc=[]
        for k in range(3):
            v=[t['P'][k],t['P'][3+k],t['P'][6+k]]; lo,hi=min(v),max(v); c=(lo+hi)*0.5; cc.append(c); o.append(hi-c)
        cen.append(cc); rad.append(math.sqrt(sum(x*x for x in o)))
    def same(a,ca,b,cb): return all(abs(a['P'][3*ca+q]-b['P'][3*cb+q])<EPS for q in range(3))
    def edge(c0,c1): return 0 if {c0,c1}=={0,1} else (1 if c0+c1==3 else 2)
    E=[[-1,-1,-1] for _ in T]; nf=[0]*n
    for i in range(n):
        if nf[i]>=3: continue
        near=set()
        for c in range(3):
            x,y,z=(cell(T[i]['P'][3*c+q]) for q in range(3))
            for dx in (-1,0,1):
                for dy in (-1,0,1):
                    for dz in (-1,0,1):
                        for j in grid.get((x+dx,y+dy,z+dz),()):
                            if j>i: near.add(j)
        for j in sorted(near):
            if nf[i]>=3: break
            fd=rad[i]+rad[j]
            if any(abs(cen[i][k]-cen[j][k])>fd for k in range(3)): continue
            ci=[];cj=[]
            for a in range(3):
                if len(ci)>=2: break
                for b in range(3):
                    if same(T[i],a,T[j],b): ci.append(a); cj.append(b); break
            if len(ci)!=2: continue
            E[i][edge(*ci)]=j; nf[i]+=1; E[j][edge(*cj)]=i; nf[j]+=1
    return E
def charts(T,E,vol):
    taken=[False]*len(T); out=[]
    for i,t in enumerate(T):
        if t['vol']!=vol or taken[i]: continue
        n0=t['N']; ax=axis(n0); C=[i]; taken[i]=True; st=[i]
        while st:
            k=st.pop()
            for e in range(3):
                j=E[k][e]
                if j<0 or taken[j] or T[j]['vol']!=vol: continue
                n=T[j]['N']; d=sum(a*b for a,b in zip(n0,n))
                if not d>0.9 or axis(n)!=ax: continue
                taken[j]=True; C.append(j); st.append(j)
        out.append(C)
    return out
def with_backs(T,vol,mat,items):
    """items: list of (t,r). Replace the material's back rows (in order) by explicit backs."""
    idx=[i for i,t in enumerate(T) if t['vol']==vol and t['mat']==mat]
    fr={t['tri']:t for t in (T[i] for i in idx) if not t['back']}
    bk=[i for i in idx if T[i]['back']]
    T2=list(T); nf=len(fr)
    for pos,(i,(t,r)) in enumerate(zip(bk,items)):
        f=fr[t]; P=f['P']; V=[P[3:6],P[0:3],P[6:9]]
        Q=[x for k in range(3) for x in V[(k+r)%3]]
        T2[i]=dict(vol=vol,mat=mat,tri=t,back=True,P=Q,N=[-x for x in f['N']],row=None,newtri=nf+pos)
    return T2
