# greedy chart-prefix search for one volume, moves within material blocks + corner rotations.
# usage: gs.py vol state_in(or base) out_prefix seconds seed [norot]
import sys,pickle,time,random,copy; sys.path.insert(0,'/home/user/work/we07/swarm/agentC/tools')
from s7 import *
D='/home/user/work/we07/swarm/agentC/'
w=pickle.load(open(D+'w_base.pkl','rb')); RET=pickle.load(open(D+'ret2.pkl','rb'))
v=int(sys.argv[1]); st=base_state(w) if sys.argv[2]=='base' else pickle.load(open(sys.argv[2],'rb'))
out=sys.argv[3]; TL=float(sys.argv[4]); random.seed(int(sys.argv[5])); NOROT=len(sys.argv)>6
RT=[c[0] for c in RET[v]]
vrows=set(int(i) for i in np.nonzero(w.vol==v)[0]); sub=set(vrows)
for r in vrows: sub|=set(w.part[r])
base0=base_state(w); S0,R0=w.seq(base0); E0=w.neighbours(S0,R0)
b_ok,_,_,_,_,_,b_rows=w.score(S0,R0,E0,v,True); b_rows=set(b_rows)
def subseq(st):
    S=[];R=[]
    for key,ts in st:
        for row,r in ts:
            if row in sub: S.append(row); R.append(r)
    return S,R
def obj(st):
    S,R=subseq(st); E=w.neighbours(S,R); ch=w.charts(S,R,E,v)
    k=0
    while k<min(len(ch),len(RT)) and frozenset(S[x] for x in ch[k][1])==RT[k]: k+=1
    sk=frozenset(S[x] for x in ch[k][1]) if k<len(ch) else frozenset()
    rk=RT[k] if k<len(RT) else frozenset()
    return (k,-len(sk^rk)),S,ch
def full(st):
    S,R=w.seq(st); E=w.neighbours(S,R); ok,first,ch,B,pl,pg,rows=w.score(S,R,E,v,True); rows=set(rows)
    return ok,len(b_rows-rows),pg
blk={}
for bi,(key,ts) in enumerate(st):
    for q,(row,r) in enumerate(ts): blk[row]=bi
o,S,ch=obj(st); f=full(st); print('start',o,f,'base',b_ok,flush=True)
best_f=f; t0=time.time(); stuck=0
def apply(st,mv):
    s2=[(k,[list(e) for e in ts]) for k,ts in st]
    if mv[0]=='rot':
        x,d=mv[1],mv[2]; ts=s2[blk[x]][1]
        for e in ts:
            if e[0]==x: e[1]=(e[1]+d)%3
    else:
        x,y,after=mv[1],mv[2],mv[3]
        if blk[x]!=blk[y] or x==y: return None
        ts=s2[blk[x]][1]; i=[e[0] for e in ts].index(x); e=ts.pop(i)
        j=[e2[0] for e2 in ts].index(y); ts.insert(j+(1 if after else 0),e)
    return s2
PAIRS=1200
def apply2(s2,mv):
    global st
    keep=st; st=s2
    try: return apply(s2,mv)
    finally: st=keep
while time.time()-t0<TL:
    k=o[0]
    if k>=len(RT): break
    sk=frozenset(S[x] for x in ch[k][1]) if k<len(ch) else frozenset()
    X=set(sk)|set(RT[k])|(set(RT[k+1]) if k+1<len(RT) else set())
    Xp=set(X)
    for x in X: Xp|={j for j in w.part[x] if j in vrows}
    seed=S[ch[k][1][0]] if k<len(ch) else None
    anchors=set(RT[k])|({seed} if seed is not None else set())|set(sk)
    for bi in set(blk[x] for x in X): anchors.add(st[bi][1][0][0])
    cands=[]
    for x in Xp:
        if not NOROT: cands+=[('rot',x,1),('rot',x,2)]
        for y in anchors: cands+=[('mv',x,y,False),('mv',x,y,True)]
    random.shuffle(cands); cands=cands[:400]
    best=None
    for mv in cands:
        s2=apply(st,mv)
        if s2 is None: continue
        o2,S2,ch2=obj(s2)
        if o2>o and (best is None or o2>best[0]): best=(o2,s2,S2,ch2,mv)
    if best is None:
        allc=[c for c in cands]
        for it in range(int(PAIRS)):
            m1=random.choice(allc); m2=random.choice(allc)
            s2=apply(st,m1)
            if s2 is None: continue
            st_save=st; 
            s3=apply2(s2,m2)
            if s3 is None: continue
            o2,S2,ch2=obj(s3)
            if o2>o and (best is None or o2>best[0]): best=(o2,s3,S2,ch2,(m1,m2))
    if best is None:
        print('stuck',o,round(time.time()-t0),flush=True); break
    o,st,S,ch,mv=best
    f=full(st)
    print(round(time.time()-t0),'obj',o,'full',f,mv,flush=True)
    pickle.dump(st,open(out+'_last.pkl','wb'))
    if (f[0]-f[1]*0, -f[1])>(best_f[0],-best_f[1]) : pass
    if f[0]>best_f[0]: best_f=f; pickle.dump(st,open(out+'_best.pkl','wb'))
    if f[1]==0 and f[0]>b_ok: pickle.dump(st,open(out+'_noloss.pkl','wb'))
print('end',o,best_f)
