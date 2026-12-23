# fix.py vol out.pkl minutes [init.pkl...]: greedy single-triangle moves (fronts within F, backs within B of their
# material) around the first off-place chart of a volume. Score = (first off chart index, volume count); a move is
# kept only if no volume loses against the start. Saves the volume's changed materials to out.pkl after each step.
import sys,copy,pickle,time; sys.path.insert(0,'tools')
from fsim2 import *; import fastnb,rep,warnings; warnings.filterwarnings('ignore')
b=Base2('committed/pkp.csv','committed/store/we01multi01.txt'); fastnb.install(b)
V=int(sys.argv[1]); out=sys.argv[2]; budget=float(sys.argv[3])*60; T0=time.time()
st=dict(b.state)
for p in sys.argv[4:]: st.update(pickle.load(open(p,'rb')))
VOLS=tuple(sorted(PAGE))
r0,_=evaluate(b,b.build(st),VOLS); print('start all',sum(r0.values()),flush=True)
R=[r for r in __import__('csv').DictReader(open('committed/pkp.csv'))]
# retail chart of each triangle id (by shared retail texels)
from rorder import load,retail_groups
RV=load('committed/pkp.csv',V); vt=[t for t in b.T if t['vol']==V]
rch={}
for g in retail_groups(RV):
    s=frozenset((vt[i]['mat'],)+tuple(vt[i]['id']) for i in g)
    for x in s: rch[x]=s
def score(s):
    T=b.build(s); r,d=evaluate(b,T,(V,))
    if r[V]<0: return (-1,r[V]),d,T
    f=d[V][0]; return ((f if f is not None else 99999),r[V]),d,T
cur,d,T=score(st); print('start',cur,flush=True)
def moves(st,ids):
    for (m,t,bk) in ids:
        s0=st[(V,m)]
        if not bk:
            L=s0['F']; p0=L.index(t)
            for p in range(max(0,p0-40),min(len(L),p0+41)):
                if p==p0: continue
                L2=L[:p0]+L[p0+1:]; L2.insert(p,t); s=dict(s0); s['F']=L2
                if s0['B'] and not s0.get('ownB'): pass
                yield (V,m),s,('F',m,t,p)
        else:
            L=s0['B']; ks=[x[0] for x in L]; p0=ks.index(t); it=L[p0]
            for p in range(max(0,p0-40),min(len(L),p0+41)):
                if p==p0: continue
                L2=L[:p0]+L[p0+1:]; L2.insert(p,it); s=dict(s0); s['B']=L2
                yield (V,m),s,('B',m,t,p)
while time.time()-T0<budget:
    first,ch,per=d[V]
    if first is None or cur[0]<0: break
    ids=set()
    for n in range(first,min(first+2,len(ch))):
        for i in ch[n]:
            x=(T[i]['mat'],)+tuple(T[i]['id']); ids.add(x); ids|=rch.get(x,set())
    best=cur; bs=None; bm=None; n=0
    for k,s,mv in moves(st,sorted(ids)):
        st2=dict(st); st2[k]=s; v,_,_=score(st2); n+=1
        if v>best:
            r,_=evaluate(b,b.build(st2),VOLS)
            if all(r[q]>=r0[q] for q in VOLS if q!=V): best=v; bs=(k,s); bm=mv
        if time.time()-T0>budget: break
    if bs is None: print('stuck',cur,'tried',n,'ids',len(ids),flush=True); break
    st[bs[0]]=bs[1]; cur,d,T=score(st); print('move',bm,'->',cur,'tried',n,round(time.time()-T0),flush=True)
    pickle.dump({k:x for k,x in st.items() if x is not b.state[k]},open(out,'wb'))
r,_=evaluate(b,b.build(st),VOLS); print('END',cur,'all',sum(r.values()),r)
