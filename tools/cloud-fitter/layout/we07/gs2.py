# greedy chart-prefix search for one volume (moves inside material blocks + corner rotations), rejecting any step
# that changes another volume's charts. Stuck fallback: random move pairs, then exhaustive permutations of a small local set.
# usage: gs2.py vol state_in|base out_prefix seconds seed [norot]
import sys,pickle,time,random,itertools; sys.path.insert(0,'/home/user/work/we07/swarm/agentC/tools')
from s7 import *
D='/home/user/work/we07/swarm/agentC/'
w=pickle.load(open(D+'w_base.pkl','rb')); RET=pickle.load(open(D+'ret2.pkl','rb'))
v=int(sys.argv[1]); st=base_state(w) if sys.argv[2]=='base' else pickle.load(open(sys.argv[2],'rb'))
out=sys.argv[3]; TL=float(sys.argv[4]); random.seed(int(sys.argv[5])); NOROT=len(sys.argv)>6 and sys.argv[6]=='norot'
RT=[c[0] for c in RET[v]]
vrows=set(int(i) for i in np.nonzero(w.vol==v)[0])
S0,R0=w.seq(st); E0=w.neighbours(S0,R0)
def erows(S,E): return {S[i]:tuple(S[j] if j>=0 else -1 for j in E[i]) for i in range(len(S))}
REF_E=erows(S0,E0)
REF_CH={}
def chsets(S,R,E,u): return [frozenset(S[x] for x in C) for ax,C in w.charts(S,R,E,u)]
for u in range(7):
    if u!=v: REF_CH[u]=chsets(S0,R0,E0,u)
okall0=set()
for u in range(7): okall0|=set(w.score(S0,R0,E0,u,True)[6])
def obj(st):
    S,R=w.seq(st); E=w.neighbours(S,R); ch=w.charts(S,R,E,v)
    k=0
    while k<min(len(ch),len(RT)) and frozenset(S[x] for x in ch[k][1])==RT[k]: k+=1
    sk=frozenset(S[x] for x in ch[k][1]) if k<len(ch) else frozenset()
    rk=RT[k] if k<len(RT) else frozenset()
    return (k,-len(sk^rk)),S,R,E,ch
def foreign_ok(S,R,E):
    er=erows(S,E); bad=set(int(w.vol[r]) for r in er if int(w.vol[r])!=v and er[r]!=REF_E[r])
    for u in bad:
        if chsets(S,R,E,u)!=REF_CH[u]: return False
    return True
def full(st):
    S,R=w.seq(st); E=w.neighbours(S,R); ok=set()
    for u in range(7): ok|=set(w.score(S,R,E,u,True)[6])
    return len(ok),len(okall0-ok)
blk={}
for bi,(key,ts) in enumerate(st):
    for q,(row,r) in enumerate(ts): blk[row]=bi
def apply(st,mv):
    s2=[(k,[list(e) for e in ts]) for k,ts in st]
    if mv[0]=='rot':
        x,d=mv[1],mv[2]
        for e in s2[blk[x]][1]:
            if e[0]==x: e[1]=(e[1]+d)%3
    elif mv[0]=='perm':
        bi,rows,perm=mv[1],mv[2],mv[3]; ts=s2[bi][1]; idx=[q for q,e in enumerate(ts) if e[0] in rows]
        ents=[ts[q] for q in idx]
        for q,p in zip(idx,perm): ts[q]=ents[p]
    else:
        x,y,after=mv[1],mv[2],mv[3]
        if blk[x]!=blk[y] or x==y: return None
        ts=s2[blk[x]][1]; i=[e[0] for e in ts].index(x); e=ts.pop(i)
        j=[e2[0] for e2 in ts].index(y); ts.insert(j+(1 if after else 0),e)
    return s2
def seqmv(st,mvs):
    for m in mvs:
        st=apply(st,m)
        if st is None: return None
    return st
o,S,R,E,ch=obj(st); f=full(st); print('start',o,f,flush=True)
best_f=f; t0=time.time()
while time.time()-t0<TL:
    k=o[0]
    if k>=len(RT): break
    sk=frozenset(S[x] for x in ch[k][1]) if k<len(ch) else frozenset()
    X=set(sk)|set(RT[k])|(set(RT[k+1]) if k+1<len(RT) else set())
    Xp=set(X)
    for x in X: Xp|={j for j in w.part[x] if j in vrows}
    seed=S[ch[k][1][0]] if k<len(ch) else None
    anchors=set(RT[k])|set(sk)|({seed} if seed is not None else set())
    for bi in set(blk[x] for x in X): anchors.add(st[bi][1][0][0])
    cands=[]
    for x in Xp:
        if not NOROT: cands+=[('rot',x,1),('rot',x,2)]
        for y in anchors: cands+=[('mv',x,y,False),('mv',x,y,True)]
    random.shuffle(cands); cands=cands[:300]
    tried=[(c,) for c in cands]
    # pairs
    for it in range(500):
        tried.append((random.choice(cands),random.choice(cands)))
    # local permutations: biggest block among sk|rk members, up to 6 rows (members + partners near)
    loc=set(sk)|set(RT[k])
    for x in list(loc): loc|={j for j in w.part[x] if j in vrows}
    byb=collections.defaultdict(list)
    for x in loc: byb[blk[x]].append(x)
    for bi,L in byb.items():
        pos={e[0]:q for q,e in enumerate(st[bi][1])}
        L=sorted(L,key=lambda x:pos[x])
        core=[x for x in L if x in sk or x in RT[k]]
        L2=(core+[x for x in L if x not in core])[:6]
        if len(L2)<2: continue
        rows=set(L2); n=len(L2)
        for perm in itertools.permutations(range(n)):
            if perm!=tuple(range(n)): tried.append((('perm',bi,rows,perm),))
    best=None; nev=0
    for mvs in tried:
        s2=seqmv(st,mvs)
        if s2 is None: continue
        o2,S2,R2,E2,ch2=obj(s2); nev+=1
        if o2>o and (best is None or o2>best[0]):
            if foreign_ok(S2,R2,E2): best=(o2,s2,S2,R2,E2,ch2,mvs)
        if best is not None and nev>=300 and len(mvs)==1: break
    if best is None:
        print('stuck',o,round(time.time()-t0),'evals',nev,flush=True); break
    o,st,S,R,E,ch,mv=best
    f=full(st)
    print(round(time.time()-t0),'obj',o,'full',f,mv if len(str(mv))<200 else str(mv)[:200],flush=True)
    pickle.dump(st,open(out+'_last.pkl','wb'))
    if f[1]==0 and f[0]>best_f[0]: best_f=f; pickle.dump(st,open(out+'_noloss.pkl','wb'))
print('end',o,best_f)
