# blk.py vol out.pkl minutes [init..]: block-order search at the frontier: retail groups (rseq C) of the seed material, as
# blocks (members in label order) put at the frontier seed position; singles, then pairs (and triples with TRI=1).
import sys,os,pickle,copy,time,itertools,collections; sys.path.insert(0,os.path.dirname(os.path.abspath(__file__)))
from eng import *
V=int(sys.argv[1]); out=sys.argv[2]; budget=float(sys.argv[3])*60
e=Eng(); b=e.b; st=dict(b.state)
for p in sys.argv[4:]: st.update(pickle.load(open(p,'rb')))
S,C=pickle.load(open('tools/rseq_v%d.pkl'%V,'rb')); vt=[t for t in b.T if t['vol']==V]
SI={id(c):k for k,c in enumerate(S)}
GR=[(SI.get(id(c),10**6),[(vt[i]['mat'],vt[i]['id'][0],vt[i]['id'][1]) for i in c['g']]) for c in S]
import canon
def sc(s):
    s=canon.canon(b,s)
    r,d,T=e.evaluate(s,(V,),strict=False); f=d[V][0]; return (f if f is not None else 10**6,r[V]),d,T
def _gg(t):
    pts=[tuple(round(t['P'][3*c+q],2) for q in range(3)) for c in range(3)]; o=sorted(range(3),key=lambda j:pts[j])
    return (t['mat'],tuple(pts[j] for j in o),tuple(o) in ((0,1,2),(1,2,0),(2,0,1)))
_g=collections.defaultdict(list)
for t in b.T:
    if t['vol']==V and not t['id'][1]: _g[_gg(t)].append(t['id'][0])
TW={}
for t in b.T:
    if t['vol']==V and not t['id'][1]: TW[(t['mat'],t['id'][0])]=[x for x in _g[_gg(t)] if x!=t['id'][0]]
cur,d,T=sc(st); print('start',cur,flush=True); T0=time.time(); NW=int(os.environ.get('NW','30'))
while time.time()-T0<budget:
    f,ch,per=d[V]
    if f is None: break
    taken=set(i for k in range(f) for i in ch[k]); tl=set((T[i]['mat'],)+T[i]['id'] for i in taken)
    vi=[i for i,t in enumerate(T) if t['vol']==V]; seed=next(i for i in vi if i not in taken); M0=T[seed]['mat']
    s0=st[(V,M0)]; F=list(s0['F']); p=F.index(T[seed]['id'][0])
    if s0['B']: print('two-sided seed material, stop'); break
    blocks=[]
    for k,g in GR:
        if any(x in tl for x in g): continue
        m=[x[1] for x in g if x[0]==M0 and not x[2]]
        if m:
            blocks.append((k,m))
            tw=[y for x in m for y in TW.get((M0,x),()) if (M0,y,False) not in tl and y not in m]
            if tw: blocks.append((k+0.5,m+sorted(set(tw))))
    blocks.sort(); blocks=blocks[:NW]
    def trial(bl):
        blk=[]; [blk.append(x) for m in bl for x in m if x not in blk]; rest=[x for x in F if x not in blk]; q=p-sum(1 for x in F[:p] if x in blk)
        s=copy.deepcopy(s0); s['F']=rest[:q]+blk+rest[q:]; st2=dict(st); st2[(V,M0)]=s; v,dd,TT=sc(st2); return v,st2,dd,TT
    best=None
    for k,m in blocks:
        r_=trial([m])
        if best is None or r_[0]>best[0]: best=r_
    if best[0][0]<=f:
        for (k1,m1),(k2,m2) in itertools.permutations(blocks[:int(os.environ.get('NP','18'))],2):
            r_=trial([m1,m2])
            if r_[0]>best[0]: best=r_
            if time.time()-T0>budget: break
    if best[0][0]<=f and os.environ.get('SHUF'):
        import random
        for k,m in blocks[:int(os.environ.get('NS','6'))]:
            for _ in range(int(os.environ['SHUF'])):
                mm=list(m); random.shuffle(mm); r_=trial([mm])
                if r_[0]>best[0]: best=r_
                if best[0][0]>f: break
            if best[0][0]>f: break
    if best[0]<=cur: print('stuck',cur,'blocks',len(blocks),round(time.time()-T0),flush=True); break
    cur,st,d,T=best[0],best[1],best[2],best[3]
    print('it',cur,round(time.time()-T0),flush=True)
    pickle.dump({k:x for k,x in st.items() if x is not b.state[k]},open(out,'wb'))
pickle.dump({k:x for k,x in st.items() if x is not b.state[k]},open(out,'wb')); print('END',cur)
