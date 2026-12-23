# gs2's search on the incremental evaluator (fast7). usage: gs3.py vol state_in|base out_prefix seconds seed [norot]
import os,sys,pickle,time,random,itertools,collections; sys.path.insert(0,'/home/user/work/we07/swarm/agentC/tools')
from s7 import *
from fast7 import Fast
D='/home/user/work/we07/swarm/agentC/'
w=pickle.load(open(D+'w_base.pkl','rb')); RET=pickle.load(open(D+'ret2.pkl','rb'))
v=int(sys.argv[1]); st=base_state(w) if sys.argv[2]=='base' else pickle.load(open(sys.argv[2],'rb'))
out=sys.argv[3]; TL=float(sys.argv[4]); random.seed(int(sys.argv[5])); NOROT=len(sys.argv)>6 and sys.argv[6]=='norot'
RT=[c[0] for c in RET[v]]; F=Fast(w)
vrows=set(int(i) for i in np.nonzero(w.vol==v)[0])
def posrot(st):
    pos={};rot={};p=0
    for key,ts in st:
        for row,r in ts: pos[row]=p; rot[row]=r; p+=1
    return pos,rot
pos0,rot0=posrot(st); E0=F.all_E(pos0,rot0)
def vsorted(pos,u): return sorted((r for r in range(w.n) if w.vol[r]==u),key=lambda r:pos[r])
VR={u:[int(r) for r in np.nonzero(w.vol==u)[0]] for u in range(7)}
REF_CH={u:F.charts(sorted(VR[u],key=lambda r:pos0[r]),rot0,E0,u)[2] for u in range(7) if u!=v}
okall0=None
def full(st):
    S,R=w.seq(st); E=w.neighbours(S,R); ok=set()
    for u in range(7): ok|=set(w.score(S,R,E,u,True)[6])
    return ok
okall0=full(st)
blk={}
for bi,(key,ts) in enumerate(st):
    for q,(row,r) in enumerate(ts): blk[row]=bi
cur_pos,cur_rot,cur_E=pos0,rot0,E0
def evaluate(s2,changed):
    pos,rot=posrot(s2); E=dict(cur_E)
    comps=set(F.comp[r] for r in changed)
    for c in comps: E.update(F.comp_E(c,pos,rot))
    k,fs,_=F.charts(sorted(VR[v],key=lambda r:pos[r]),rot,E,v,RT)
    rk=RT[k] if k<len(RT) else frozenset()
    return (k,-len(fs^rk)),pos,rot,E,comps,fs
def foreign_ok(pos,rot,E,comps):
    bad=set()
    for c in comps:
        for r in F.members[c]:
            u=int(w.vol[r])
            if u!=v and E[r]!=cur_E[r]: bad.add(u)
    bad=[u for u in bad if F.charts(sorted(VR[u],key=lambda r:pos[r]),rot,E,u)[2]!=REF_CH[u]]
    if not bad: return True
    if os.environ.get('STRICT'): return False
    S=sorted(pos,key=lambda r:pos[r]); R=[rot[r] for r in S]; El=w.neighbours(S,R)
    for u in bad:
        if not REF_OK[u]<=set(w.score(S,R,El,u,True)[6]): return False
    return True
def apply(st,mv):
    s2=list(st); 
    if mv[0]=='rot':
        x,d=mv[1],mv[2]; bi=blk[x]; ts=[list(e) for e in s2[bi][1]]
        for e in ts:
            if e[0]==x: e[1]=(e[1]+d)%3
        s2[bi]=(s2[bi][0],ts); return s2,{x}
    if mv[0]=='perm':
        bi,rows,perm=mv[1],mv[2],mv[3]; ts=list(s2[bi][1]); idx=[q for q,e in enumerate(ts) if e[0] in rows]
        ents=[ts[q] for q in idx]
        for q,p in zip(idx,perm): ts[q]=ents[p]
        s2[bi]=(s2[bi][0],ts); return s2,set(rows)
    x,y,after=mv[1],mv[2],mv[3]
    if blk[x]!=blk[y] or x==y: return None,None
    bi=blk[x]; ts=list(s2[bi][1]); i=[e[0] for e in ts].index(x); e=ts.pop(i)
    j=[e2[0] for e2 in ts].index(y); j2=j+(1 if after else 0); ts.insert(j2,e)
    lo,hi=min(i,j2),max(i,j2)
    s2[bi]=(s2[bi][0],ts); return s2,set(q[0] for q in ts[lo:hi+1])
def seqmv(st,mvs):
    ch=set()
    for m in mvs:
        st,c=apply(st,m)
        if st is None: return None,None
        ch|=c
    return st,ch
o,_,_,_,_,fs=evaluate(st,set()); print('start',o,len(okall0),flush=True)
best_n=len(okall0); t0=time.time(); PERMN=int(os.environ.get('PERMN','7')); RANDPICK=bool(os.environ.get('RANDPICK')); BEAM=int(os.environ.get('BEAM','25')); BEAMW=int(os.environ.get('BEAMW','400'))
REF_OK={u:set(r for r in okall0 if w.vol[r]==u) for u in range(7)}
while time.time()-t0<TL:
    k=o[0]
    if k>=len(RT): break
    sk=fs; rk=RT[k]
    X=set(sk)|set(rk)|(set(RT[k+1]) if k+1<len(RT) else set())
    Xp=set(X)
    for x in X: Xp|={j for j in w.part[x] if j in vrows}
    anchors=set(rk)|set(sk)
    for bi in set(blk[x] for x in X): anchors.add(st[bi][1][0][0])
    cands=[]
    for x in Xp:
        if not NOROT: cands+=[('rot',x,1),('rot',x,2)]
        for y in anchors: cands+=[('mv',x,y,False),('mv',x,y,True)]
    random.shuffle(cands)
    tried=[(c,) for c in cands]
    loc=set(sk)|set(rk); lvl={x:0 for x in loc}
    for L_ in (1,2):
        for x in [y for y in loc if lvl[y]==L_-1]:
            for j in w.part[x]:
                if j in vrows and j not in loc: loc.add(j); lvl[j]=L_
    byb=collections.defaultdict(list)
    for x in loc: byb[blk[x]].append(x)
    perms=[]
    for bi,L in byb.items():
        p={e[0]:q for q,e in enumerate(st[bi][1])}
        core=[x for x in L if lvl[x]==0]
        if not core: continue
        cpos=[p[x] for x in core]
        L=sorted(L,key=lambda x:(lvl[x],min(abs(p[x]-c) for c in cpos)))
        L2=sorted(L[:PERMN],key=lambda x:p[x])
        if len(L2)<2: continue
        for perm in itertools.permutations(range(len(L2))):
            if perm!=tuple(range(len(L2))): perms.append((('perm',bi,set(L2),perm),))
    # wide singles: every local row (2 levels) to every place in its block
    wide=[]
    for x in loc:
        ts=st[blk[x]][1]
        for e in ts[::max(1,len(ts)//150)]:
            if e[0]!=x: wide.append((('mv',x,e[0],False),))
    random.shuffle(wide)
    best=None; nev=0; scored=[]
    for si,stage in enumerate((tried,perms,wide,'beam')):
        if stage=='beam':
            scored.sort(key=lambda q:q[0],reverse=True); top=[m for o2,m in scored[:BEAM]]
            stage=[]
            for m in top:
                pool=tried+wide
                stage+=[m+c for c in random.sample(pool,min(len(pool),BEAMW))]
        for mvs in stage:
            s2,chg=seqmv(st,mvs)
            if s2 is None: continue
            o2,pos,rot,E,comps,fs2=evaluate(s2,chg); nev+=1
            if si<3 and len(mvs)==1 and o2[0]==o[0] and o2!=o: scored.append((o2,mvs))
            if o2>o and (best is None or o2>best[0] or (RANDPICK and random.random()<0.3)):
                if foreign_ok(pos,rot,E,comps): best=(o2,s2,pos,rot,E,fs2,mvs)
        if best is not None: break
    if best is None:
        print('stuck',o,round(time.time()-t0),'evals',nev,flush=True); break
    o,st,cur_pos,cur_rot,cur_E,fs,mv=best
    ok=full(st); lost=len(okall0-ok)
    print(round(time.time()-t0),'obj',o,'full',len(ok),'lost',lost,'evals',nev,str(mv)[:150],flush=True)
    pickle.dump(st,open(out+'_last.pkl','wb'))
    if lost==0 and len(ok)>best_n: best_n=len(ok); pickle.dump(st,open(out+'_noloss.pkl','wb'))
print('end',o,best_n)
