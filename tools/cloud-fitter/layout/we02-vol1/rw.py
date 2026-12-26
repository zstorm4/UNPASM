# rw.py vol mat npos out minutes [init..]: random walk on the first npos fronts of one material (moves/swaps), objective
# (other volumes keep counts, first off, count); plateau moves accepted. Keeps the best.
import sys,os,pickle,copy,random,time; sys.path.insert(0,'tools')
from eng import *
V=int(sys.argv[1]); M=sys.argv[2]; NP=int(sys.argv[3]); out=sys.argv[4]; budget=float(sys.argv[5])*60
e=Eng(); b=e.b; st=dict(b.state)
for p in sys.argv[6:]: st.update(pickle.load(open(p,'rb')))
OV=[v for v in range(16) if v!=V]; REF=e.evaluate(st,OV,strict=False)[0]; GV=e.gvol(); EG0=e.EG(b.build(st))
def sc(s):
    T=b.build(s); eg=e.EG(T); diff=np.any(eg!=EG0,axis=1); ov=tuple(sorted(set(GV[diff].tolist())-{V}))
    r,d,_=e.evaluate(s,(V,)+ov,strict=True)
    if any(r[v]<REF[v] for v in ov) or r[V]<0: return (-1,0)
    f=d[V][0]; return (f if f is not None else 10**6,r[V])
cur=sc(st); best=(cur,st[(V,M)]); T0=time.time(); n=0; print('start',cur,flush=True)
while time.time()-T0<budget:
    s=copy.deepcopy(st[(V,M)]); F=s['F']; k=min(NP,len(F))
    if random.random()<0.5:
        a,c=random.sample(range(k),2); F[a],F[c]=F[c],F[a]
    else:
        a=random.randrange(k); x=F.pop(a); F.insert(random.randrange(k),x)
    if s['B'] and not s.get('exp'): s['B']=[(t,0) for t in F]
    st2=dict(st); st2[(V,M)]=s; v=sc(st2); n+=1
    if v>=cur:
        if v>cur: print('it',n,v,round(time.time()-T0),flush=True)
        cur=v; st[(V,M)]=s
        if v>best[0]: best=(v,s); pickle.dump({(V,M):s},open(out,'wb'))
print('END',best[0],'evals',n)
