# we07 nofold packer simulator (exact copy of lmtools lmpack rules) over a state:
# state = list of blocks [(vol,seg,mat), [[row,rot],...]] ; row = row id in the base sim.csv (lmtools-sim lmpack -out), rot 0..2
# rot r: new corner c = old corner (c+r)%3  (apetris -turn then -flip gives r=1; -flip then -turn gives r=2)
import csv,math,collections,numpy as np
from numpy.lib.stride_tricks import sliding_window_view
EPS=0.01
f32=np.float32
LUM=float(f32(f32(0.1)*f32(9)))
PAGE={0:(1024,512),1:(1024,1024),2:(512,512),3:(512,512),4:(512,512),5:(1024,1024),6:(1024,512)}
def EdgeOf(a,b):
    if (a==0 and b==1) or (a==1 and b==0): return 0
    return 1 if a+b==3 else 2
def normal(p):
    p=[f32(x) for x in p]
    e0x=f32(p[3]-p[0]);e0y=f32(p[4]-p[1]);e0z=f32(p[5]-p[2]);e1x=f32(p[6]-p[0]);e1y=f32(p[7]-p[1]);e1z=f32(p[8]-p[2])
    cx=f32(float(e0y)*float(e1z)-float(e0z)*float(e1y));cy=f32(float(e0z)*float(e1x)-float(e0x)*float(e1z));cz=f32(float(e0x)*float(e1y)-float(e0y)*float(e1x))
    m2=f32(float(cx)*float(cx)+float(cy)*float(cy)+float(cz)*float(cz))
    if m2==0: return (cx,cy,cz)
    s=f32(1.0/math.sqrt(float(m2)))
    return (f32(float(cx)*float(s)),f32(float(cy)*float(s)),f32(float(cz)*float(s)))
def axis(n):
    ax,ay,az=abs(n[0]),abs(n[1]),abs(n[2])
    return 0 if ax>=ay and ax>=az else (1 if ay>=ax and ay>=az else 2)
def rnd3(x): return float(f32(float(f32(int((float(x)+float(f32(0.0005)))*1000.0)))*float(f32(0.001))))
class World:
    def __init__(s,path):
        rows=list(csv.DictReader(open(path)))
        rows.sort(key=lambda r:int(r['i']))
        s.n=n=len(rows)
        s.vol=np.array([int(r['vol']) for r in rows]); s.seg=[int(r['segment']) for r in rows]
        s.mat=[int(r['material']) for r in rows]; s.tri=[int(r['triangle']) for r in rows]
        s.P=np.array([[float(r['%s%d'%(a,c)]) for c in range(3) for a in 'xyz'] for r in rows],dtype=np.float32)
        s.R=np.array([[float(r[k]) for k in ('mu0','mv0','mu1','mv1','mu2','mv2')] for r in rows])
        s.U=np.array([[float(r[k]) for k in ('u0','v0','u1','v1','u2','v2')] for r in rows])
        s.base_ok=np.all(np.abs(s.U-s.R)<0.6,axis=1)
        # candidate partners: share >=2 corners, not Apart
        P=s.P.astype(np.float64)
        grid=collections.defaultdict(set)
        for i in range(n):
            for c in range(3): grid[tuple(np.floor(P[i,3*c:3*c+3]/EPS).astype(np.int64))].add(i)
        lo=np.minimum(np.minimum(s.P[:,0:3],s.P[:,3:6]),s.P[:,6:9]); hi=np.maximum(np.maximum(s.P[:,0:3],s.P[:,3:6]),s.P[:,6:9])
        cen=((lo.astype(np.float64)+hi)*0.5).astype(np.float32); o=(hi-cen).astype(np.float32)
        rad=np.sqrt((o.astype(np.float64)**2).sum(1)).astype(np.float32)  # approx of rcp(rsqrt); checked later vs lmpack
        s.part=[dict() for _ in range(n)]  # j -> match list per old corner of i: list of old corners of j
        for i in range(n):
            near=set()
            for c in range(3):
                x,y,z=np.floor(P[i,3*c:3*c+3]/EPS).astype(np.int64)
                for dx in (-1,0,1):
                    for dy in (-1,0,1):
                        for dz in (-1,0,1):
                            near|=grid.get((x+dx,y+dy,z+dz),set())
            near.discard(i)
            for j in near:
                if j<i: continue
                fd=rad[i]+rad[j]
                if np.any(np.abs(cen[i]-cen[j])>fd): continue
                M=[[b for b in range(3) if all(abs(float(P[i,3*a+k])-float(P[j,3*b+k]))<EPS for k in range(3))] for a in range(3)]
                if sum(1 for x in M if x)<2: continue
                Mj=[[a for a in range(3) if b in M[a]] for b in range(3)]
                s.part[i][j]=M; s.part[j][i]=Mj
        s.nmemo={}
    def corners(s,row,r):
        p=s.P[row]; return [p[3*((c+r)%3)+k] for c in range(3) for k in range(3)]
    def nrm(s,row,r):
        k=(row,r); x=s.nmemo.get(k)
        if x is None:
            N=normal(s.corners(row,r)); x=(N,axis(N)); s.nmemo[k]=x
        return x
    def seq(s,state):
        S=[];R=[]
        for key,ts in state:
            for row,r in ts: S.append(row); R.append(r)
        return S,R
    def neighbours(s,S,R):
        n=len(S); pos=np.full(s.n,-1,dtype=np.int64); pos[S]=np.arange(n)
        E=[[-1,-1,-1] for _ in range(n)]; nf=[0]*n
        for i in range(n):
            if nf[i]>=3: continue
            ri=S[i]; rr=R[i]
            later=sorted((pos[j],j) for j in s.part[ri] if pos[j]>i)
            for pj,j in later:
                if nf[i]>=3: break
                M=s.part[ri][j]; rj=R[pj]
                ci=[];cj=[]
                for a in range(3):
                    if len(ci)==2: break
                    oa=(a+rr)%3
                    if M[oa]:
                        # first of j's new corners matching
                        bs=[(b-rj)%3 for b in M[oa]]
                        ci.append(a); cj.append(min(bs))
                if len(ci)!=2: continue
                E[i][EdgeOf(ci[0],ci[1])]=pj; nf[i]+=1
                E[pj][EdgeOf(cj[0],cj[1])]=i; nf[pj]+=1
        return E
    def charts(s,S,R,E,v):
        n=len(S); taken=bytearray(n); out=[]
        for i in range(n):
            if taken[i] or s.vol[S[i]]!=v: continue
            n0,ax=s.nrm(S[i],R[i]); C=[i]; taken[i]=1; st=[i]
            while st:
                k=st.pop()
                for e in range(3):
                    j=E[k][e]
                    if j<0 or taken[j] or s.vol[S[j]]!=v: continue
                    n1,a1=s.nrm(S[j],R[j])
                    d=f32(f32(f32(n0[0]*n1[0])+f32(n0[1]*n1[1]))+f32(n0[2]*n1[2]))
                    if not d>f32(0.9) or a1!=ax: continue
                    taken[j]=1; C.append(j); st.append(j)
            out.append((ax,C))
        return out
    def boxes(s,S,charts,lum):
        L=f32(lum); inv=float(f32(1)/L); B=[]
        for ax,C in charts:
            rows=[S[x] for x in C]; P=s.P[rows].reshape(-1,3)
            lo=P.min(0); hi=P.max(0); sz=[];mn=[]
            for k in range(3):
                l=float(f32(float(L)*math.floor(rnd3(lo[k])*inv)))
                h=float(f32(float(L)*math.ceil(rnd3(hi[k])*inv)))
                mn.append(l); sz.append(int((h-l)*inv)+5)
            u=1 if ax==0 else 0; vv=1 if ax==2 else 2
            B.append((sz[u],sz[vv],u,vv,mn))
        return B
    def pack(s,B,W,H):
        Top=np.zeros(W,dtype=np.int64); pl=[]
        for b in B:
            w=min(max(b[0],6),W); h=min(max(b[1],6),H)
            mx=sliding_window_view(Top,w).max(axis=1); m=int(mx.min())
            if m+h>H: return None
            x=int(np.argmax(mx==m)); Top[x:x+w]=m+h; pl.append((x,m))
        return pl
    def layout(s,S,R,E,v):
        ch=s.charts(S,R,E,v); lum=LUM
        while True:
            B=s.boxes(S,ch,lum); W=H=16
            while True:
                pl=s.pack(B,W,H)
                if pl is not None: return ch,B,pl,(W,H),lum
                if W>=1024 and H>=1024: break
                if W>H and H<1024: H<<=1
                else: W<<=1
            lum*=2
    def score(s,S,R,E,v,detail=False):
        ch,B,pl,pg,lum=s.layout(S,R,E,v)
        ok=0; first=None; okrows=[]
        for ci,((ax,C),b,(U,V)) in enumerate(zip(ch,B,pl)):
            u,vv,mn=b[2],b[3],b[4]; good=True; cnt=0
            for x in C:
                row=S[x]; r=R[x]; p=s.P[row]
                # old corner c -> retail texel s.R[row,2c..]
                t_ok=True
                for c in range(3):
                    tu=(float(p[3*c+u])-mn[u])/lum+U+0.5; tv=(float(p[3*c+vv])-mn[vv])/lum+V+0.5
                    if abs(tu-s.R[row,2*c])>=0.6 or abs(tv-s.R[row,2*c+1])>=0.6: t_ok=False;break
                if t_ok: cnt+=1; okrows.append(row)
                else: good=False
            ok+=cnt
            if not good and first is None: first=ci
        if detail: return ok,first,ch,B,pl,pg,okrows
        return ok,first,pg
def base_state(w):
    st=[];cur=None
    for i in range(w.n):
        k=(int(w.vol[i]),w.seg[i],w.mat[i])
        if k!=cur: st.append((k,[])); cur=k
        st[-1][1].append([i,0])
    return st
