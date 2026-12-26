# Full packer simulator in Python (neighbours from rep.py, charts, boxes, skyline, texels) over a state of
# per-material front orders and back lists, starting from a base build's pkx.csv and data file.
import sys,os,csv,collections,math,copy,numpy as np
from numpy.lib.stride_tricks import sliding_window_view as swv

sys.path.insert(0,os.path.dirname(os.path.abspath(__file__)))
from rorder import f32,rnd,axis
import rep
L4=float(np.float32(np.float32(0.1)*np.float32(4)))
# we02: lumel 0.4, vols 1 and 12 doubled once (0.8); pages = retail's (vol 12: retail 1024x1024, base build 1024x512)
PAGE={0:(128,128),1:(1024,1024),2:(1024,512),3:(512,256),4:(256,256),5:(256,128),6:(256,128),7:(128,128),8:(512,256),
      9:(512,512),10:(256,256),11:(256,256),12:(1024,1024),13:(256,256),14:(256,256),15:(256,128)}
LUM={v:(2*L4 if v in (1,12) else L4) for v in PAGE}
def _prev(W,H): return (W,H//2) if W==H else (W//2,H)
class Base:
    def __init__(s,pkx,datafile):
        R=list(csv.DictReader(open(pkx))); R.sort(key=lambda r:int(r['i'])); s.R=R
        s.src=open(datafile).read().split('\n')
        bk={}
        for l in s.src:
            if l.startswith('#! backs vol'):
                a=l.split(); bk[(int(a[2][3:]),a[3])]=[(int(x.split('.')[0]),int(x.split('.')[1]) if '.' in x else 0) for x in a[4].split(',')]
        s.bk=bk
        s.T=[]; s.mats=collections.OrderedDict()   # (vol,mat) -> slots
        for r in R:
            P=[f32(r[c+str(k)]) for k in range(3) for c in 'xyz']
            t=dict(vol=int(r['vol']),mat=r['material'],tri=int(r['triangle']),back=r['back']!='0',P=P,N=[float(r['nx']),float(r['ny']),float(r['nz'])],
                   mu=[float(r['m'+q]) for q in ('u0','v0','u1','v1','u2','v2')])
            s.mats.setdefault((t['vol'],t['mat']),[]).append(len(s.T)); s.T.append(t)
        # identity of each triangle: (front id, isback, rot)
        s.state={}; s.front={}
        for (v,m),sl in s.mats.items():
            ts=[s.T[i] for i in sl]
            if (v,m) in bk:
                items=bk[(v,m)]; nf=len(ts)-len(items)
                F=list(range(nf)); B=list(items); exp=True
            else:
                F=[t['tri'] for t in ts if not t['back']]; B=[(t['tri'],0) for t in ts if t['back']]; exp=False
                nf=len(F)
            for p,i in enumerate(sl):
                t=s.T[i]
                if p<nf: t['id']=(F[p],False); s.front[(v,m,F[p])]=t
                else: t['id']=(B[p-nf][0],True)
            s.state[(v,m)]=dict(F=F,B=B,exp=exp)
        s.retail={}
        for t in s.T:
            s.retail[(t['vol'],t['mat'])+t['id']]={tuple(round(x,3) for x in t['P'][3*c:3*c+3]):(t['mu'][2*c],t['mu'][2*c+1]) for c in range(3)}
    def build(s,state):
        T=list(s.T)
        for (v,m),st in state.items():
            if st is s.state[(v,m)]: continue
            sl=s.mats[(v,m)]; F=st['F']; B=st['B']
            assert len(F)+len(B)==len(sl)
            for p,t in enumerate(F):
                T[sl[p]]=s.front[(v,m,t)]
            for p,(t,r) in enumerate(B):
                f=s.front[(v,m,t)]; P=f['P']; V=[P[3:6],P[0:3],P[6:9]]
                Q=[x for k in range(3) for x in V[(k+r)%3]]
                T[sl[len(F)+p]]=dict(vol=v,mat=m,back=True,P=Q,N=[-x for x in f['N']],id=(t,True))
        return T
SMALLER={v:[(LUM[v],)+_prev(*PAGE[v])]+([(L4,1024,1024)] if v in (1,12) else []) for v in PAGE}
STRICT=True
def pack(T,ch,vol,L=None,WH=None):
    L=f32(L) if L else LUM[vol]; INV=f32(1/L)
    W,H=WH or PAGE[vol]; Top=np.zeros(W,dtype=np.int64); out=[]; pack.wh=[]
    for C in ch:
        Lo=[min(T[i]['P'][3*c+k] for i in C for c in range(3)) for k in range(3)]
        Hi=[max(T[i]['P'][3*c+k] for i in C for c in range(3)) for k in range(3)]
        Mn=[];S=[]
        for k in range(3):
            lo=f32(L*math.floor(rnd(Lo[k])*INV)); hi=f32(L*math.ceil(rnd(Hi[k])*INV)); Mn.append(lo); S.append(int((hi-lo)*INV)+5)
        ax=axis(T[C[0]]['N']); au=1 if ax==0 else 0; av=1 if ax==2 else 2
        w=min(max(S[au],6),W); h=min(max(S[av],6),H)
        m=swv(Top,w).max(1); x=int(np.argmin(m)); b=int(m[x])
        if b+h>H: return None
        Top[x:x+w]=b+h
        if H>=100000: pack.top=max(getattr(pack,'top',0),b+h)
        out.append((C,Mn,au,av,x,b)); pack.wh.append((w,h))
    return out
def evaluate(base,T,vols=(3,4),flags=None):
    E=rep.neighbours(T); res={}; detail={}
    for v in vols:
        ch=rep.charts(T,E,v); pk=pack(T,ch,v)
        if pk is None: res[v]=-1; continue
        if STRICT and any(pack(T,ch,v,l,(w,h)) is not None for l,w,h in SMALLER.get(v,[])): res[v]=-2; continue
        at=0; first=None; per=[]
        for n,(C,Mn,au,av,x,b) in enumerate(pk):
            okc=True
            for i in C:
                t=T[i]; mu=base.retail[(t['vol'],t['mat'])+t['id']]; ok=True
                for c in range(3):
                    L=LUM[v]
                    u=(t['P'][3*c+au]-Mn[au])/L+x+0.5; vv=(t['P'][3*c+av]-Mn[av])/L+b+0.5
                    m2=mu.get(tuple(round(x,3) for x in t['P'][3*c:3*c+3]))
                    if m2 is None or abs(u-m2[0])>0.6 or abs(vv-m2[1])>0.6: ok=False
                at+=ok; okc&=ok
                if flags is not None: flags[(t['vol'],t['mat'])+t['id']]=ok
            if not okc and first is None: first=n
            per.append(okc)
        res[v]=at; detail[v]=(first,ch,per)
    return res,detail
