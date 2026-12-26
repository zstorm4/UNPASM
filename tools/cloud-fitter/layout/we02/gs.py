# gs.py vol out minutes [init.pkl..]: greedy frontier search on one volume's material orders (fronts, backs, turn forms).
# objective (other volumes keep their counts, first chart off retail's place, triangles at place); keeps the best-total state too.
# env: WIN (position window, default 6), TURN=1 (try turn forms of two-sided fronts), SEQ (retail sequence pickle)
import sys,os,pickle,copy,time,random; sys.path.insert(0,os.path.dirname(os.path.abspath(__file__)))
from eng import *
V=int(sys.argv[1]); out=sys.argv[2]; budget=float(sys.argv[3])*60
e=Eng(); b=e.b; st=dict(b.state)
for p in sys.argv[4:]: st.update(pickle.load(open(p,'rb')))
WIN=int(os.environ.get('WIN','6')); TURN=os.environ.get('TURN')=='1'
S,C=pickle.load(open(os.environ.get('SEQ','tools/rseq_v%d.pkl'%V),'rb')); vt=[t for t in b.T if t['vol']==V]
RL=[[(vt[i]['mat'],vt[i]['id'][0],vt[i]['id'][1]) for i in c['g']] for c in S]
# volumes coupled through partner components
cs=set(e.comp[fastnb.gid(t)] for t in b.T if t['vol']==V)
OV=sorted(set(t['vol'] for t in b.T if e.comp[fastnb.gid(t)] in cs)-{V}); print('coupled vols',OV,flush=True)
r0,_,_=e.evaluate(st,OV,strict=False); REF=dict(r0); print('ref',REF,flush=True)
CV={}
for t in b.T: CV.setdefault(e.comp[fastnb.gid(t)],set()).add(t['vol'])
def cvols(m,t):
    c=set()
    for bk in (False,True):
        g=(V,m,t,bk)
        if g in e.comp: c|=CV.get(e.comp[g],set())
    return tuple(sorted(c-{V}))
GV=e.gvol(); EG0=[None]
def score(s,ov=()):
    T=b.build(s); eg=e.EG(T)
    if EG0[0] is None: EG0[0]=eg
    diff=np.any(eg!=EG0[0],axis=1); ov=tuple(sorted(set(GV[diff].tolist())-{V}))
    r,d,T=e.evaluate(s,(V,)+tuple(ov),strict=os.environ.get("NOSTRICT")!="1")
    OV=ov
    if any(r[v]<REF[v] for v in OV): return (-1,0,0),d,T,r
    if r[V]<0: return (-1,0,r[V]),d,T,r
    f=d[V][0]
    if os.environ.get('OBJ')=='dist' and f is not None:
        ch=d[V][1]; RS=[set(x) for x in RL[max(0,f-3):f+8]]; dist=0
        for k in range(f,min(f+3,len(ch))):
            o=set((T[i]['mat'],T[i]['id'][0],T[i]['id'][1]) for i in ch[k])
            dist+=min((len(o^x) for x in RS),default=len(o))
        return (f,-dist,r[V]),d,T,r
    return (f if f is not None else 10**6, r[V]),d,T,r
cur,d,T,r=score(st); print('obj',cur); best_tot=(r[V],copy.copy(st)); print('start',cur,flush=True)
T0=time.time(); it=0
def save():
    dd={k:x for k,x in st.items() if x is not b.state[k]}; pickle.dump(dd,open(out+'.pkl','wb'))
    dd={k:x for k,x in best_tot[1].items() if x is not b.state[k]}; pickle.dump(dd,open(out+'_tot.pkl','wb'))
def lab(i): t=T[i]; return (t['mat'],t['id'][0],t['id'][1])
while time.time()-T0<budget:
    it+=1; first,ch,per=d[V]
    if first is None: print('volume complete',flush=True); break
    fr=[]
    NF=int(os.environ.get("NF","3"))
    for n in range(first,min(first+NF,len(ch))): fr+= [lab(i) for i in ch[n]]
    for n in range(first,min(first+NF,len(RL))): fr+= RL[n]
    ours=set(frozenset(lab(i) for i in ch[k]) for k in range(first))
    miss=[j for j in range(min(first+3,len(RL))) if frozenset(RL[j]) not in ours]
    for j in miss[:3]:
        if len(RL[j])<=int(os.environ.get('MAXMISS','1000')): fr+=RL[j]
    if os.environ.get('MAXCAND'): fr=fr[:int(os.environ['MAXCAND'])]
    if os.environ.get('PART')=='1':
        for i in ch[first]:
            for g in e.nb.cand.get(fastnb.gid(T[i]),()):
                if g[0]==V: fr.append((g[1],g[2],g[3]))
    seen=set(); cand=[x for x in fr if not (x in seen or seen.add(x))]
    # positions of frontier triangles in their materials
    moves=[]
    for (m,t,bk) in cand:
        s0=st[(V,m)]
        # a turned front shows as its back id (bk True) in the fronts list
        if t in s0['F'] and (not bk or s0.get('form',{}).get(t) or not s0['B']):
            L=s0['F']; p0=L.index(t); key='F'
        elif s0['B'] and any(x[0]==t for x in s0['B']):
            L=[x[0] for x in s0['B']]; p0=L.index(t); key='B'
        else: continue
        ps=set()
        for (m2,t2,bk2) in cand:
            if m2!=m: continue
            if t2 in L:
                q=L.index(t2)
                for dq in range(-WIN,WIN+1): ps.add(q+dq)
        ps.update((0,len(L)-1)); ps={p for p in ps if 0<=p<len(L) and p!=p0}
        for p in ps: moves.append((m,key,p0,p))
        if TURN and s0['B'] and t in s0['F']: moves.append((m,'turn',t,None))
    # block moves: our first-off chart (and the retail chart at that index) as a block, to other positions
    for blkl in ([lab(i) for i in ch[first]], RL[first] if first<len(RL) else []):
        bym={}
        for (m,t,bk) in blkl:
            if t in st[(V,m)]['F']: bym.setdefault(m,[]).append(t)
        for m,ts in bym.items():
            L=st[(V,m)]['F']; n=len(L)-len(ts)
            ps=set(range(0,n+1,max(1,n//40)))
            q=min(L.index(t) for t in ts); ps.update(range(max(0,q-30),min(n,q+60)))
            for p in ps: moves.append((m,'blk',tuple(ts),p))
    if TURN:
        ts={}
        for n in range(first,min(first+3,len(RL))):
            for (m,t,bk) in RL[n]:
                if st[(V,m)]['B']: ts.setdefault(m,set()).add(t)
        for m,S in ts.items(): moves.append((m,'turnset',tuple(sorted(S)),None))
    bestm=None; bv=cur
    random.shuffle(moves)
    for (m,key,a,p) in moves:
        s0=st[(V,m)]; s=copy.deepcopy(s0)
        if key=='F':
            x=s['F'].pop(a); s['F'].insert(p,x)
            if s0['B'] and not s0.get('exp') and s0['B']==[(t,0) for t in s0['F']]: s['B']=[(t,0) for t in s['F']]
        elif key=='B':
            x=s['B'].pop(a); s['B'].insert(p,x); s['exp']=True
        elif key=='blk':
            ts=set(a); blk=[t for t in s['F'] if t in ts]; rest=[t for t in s['F'] if t not in ts]
            s['F']=rest[:p]+blk+rest[p:]
            if s0['B'] and not s0.get('exp'): s['B']=[(t,0) for t in s['F']]
        elif key=='turn':
            fm=dict(s.get('form',{})); fm[a]=0 if fm.get(a) else 1; fm={k:v for k,v in fm.items() if v}; s['form']=fm
        else:
            fm=dict(s.get('form',{}))
            for x in a: fm[x]=0 if fm.get(x) else 1
            fm={k:v for k,v in fm.items() if v}; s['form']=fm
        tt=a if key=='turn' else a[0] if key in ('turnset','blk') else (s0['F'][a] if key=='F' else s0['B'][a][0])
        st2=dict(st); st2[(V,m)]=s; v,dd,TT,rr=score(st2,cvols(m,tt))
        if v>bv:
            bv=v; bestm=(m,s,dd,TT,rr)
            if os.environ.get('FIRSTIMP')=='1' and v[0]>cur[0]: break
    if bestm is None:
        print('stuck',cur,'moves',len(moves),round(time.time()-T0),flush=True); break
    m,s,d,T,r=bestm; st[(V,m)]=s; cur=bv; EG0[0]=e.EG(b.build(st))
    if r[V]>best_tot[0]: best_tot=(r[V],dict(st))
    print('it',it,cur,'best total',best_tot[0],round(time.time()-T0),flush=True)
    if it%5==0: save()
save(); print('END',cur,'best total',best_tot[0])
