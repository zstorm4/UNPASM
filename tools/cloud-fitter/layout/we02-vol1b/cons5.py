# cons.py vol out.pkl minutes [init.pkl..]: constructive frontier search. At our first chart off retail's place (f), the next
# chart must be a retail group whose box the skyline (after our charts 0..f-1, all at place) puts at its retail spot.
# For each such group G and each member s of G in the seed material (material of the first untaken triangle), move s
# (variant a: alone; b: with G's other members of that material in a row after it) to the current seed's position;
# keep the trial with the best (first off, count). Retail groups from tools/rseq_v<vol>.pkl (the group list C, any order).
import sys,os,pickle,copy,time,collections; sys.path.insert(0,os.path.dirname(os.path.abspath(__file__)))
from eng import *
from numpy.lib.stride_tricks import sliding_window_view as swv
V=int(sys.argv[1]); out=sys.argv[2]; budget=float(sys.argv[3])*60
e=Eng(); b=e.b; st=dict(b.state)
for p in sys.argv[4:]: st.update(pickle.load(open(p,'rb')))
S,C=pickle.load(open(os.environ.get('SEQ','tools/rseq_v%d.pkl'%V),'rb')); vt=[t for t in b.T if t['vol']==V]
G=[dict(lab=frozenset((vt[i]['mat'],vt[i]['id'][0],vt[i]['id'][1]) for i in c['g']),U=c['U'],V=c['V'],ph=c['ph']) for c in C]
W,H=fsim.PAGE[V]; L=fsim.LUM[V]; INV=f32(1/L)
def lab(T,i): t=T[i]; return (t['mat'],t['id'][0],t['id'][1])
def box(T,Cm):
    Lo=[min(T[i]['P'][3*c+k] for i in Cm for c in range(3)) for k in range(3)]
    Hi=[max(T[i]['P'][3*c+k] for i in Cm for c in range(3)) for k in range(3)]
    S=[]
    for k in range(3):
        lo=f32(L*math.floor(fsim.rnd(Lo[k])*INV)); hi=f32(L*math.ceil(fsim.rnd(Hi[k])*INV)); S.append(int((hi-lo)*INV)+5)
    ax=fsim.axis(T[Cm[0]]['N']); au=1 if ax==0 else 0; av=1 if ax==2 else 2
    return min(max(S[au],6),W),min(max(S[av],6),H)
def _geo(t): return tuple(sorted(tuple(round(x,2) for x in t['P'][3*c:3*c+3]) for c in range(3)))
_gof={((t['vol'],t['mat'])+t['id']):_geo(t) for t in b.T}
def okgeo(s):
    fl={}; ds=e.dupstrict; e.dupstrict=False; e.evaluate(s,(V,),flags=fl,strict=False); e.dupstrict=ds
    r,d,T=e.evaluate(s,(V,),strict=False)
    return collections.Counter(_gof[k] for k,ok in fl.items() if ok),r,d,T
KEEP=os.environ.get('KEEP')=='1'
if KEEP: G0,_,_,_=okgeo(b.state)
def sc(s):
    if KEEP:
        c,r,d,T=okgeo(s)
        if any(c.get(k,0)<n for k,n in G0.items()): return (-1,r[V]),d,T
    else: r,d,T=e.evaluate(s,(V,),strict=False)
    f=d[V][0]
    return (f if f is not None else 10**6, r[V]),d,T
cur,d,T=sc(st); print('start',cur,flush=True); T0=time.time(); it=0
best_tot=(cur[1],dict(st)); hist=[]
def save():
    pickle.dump({k:x for k,x in st.items() if x is not b.state[k]},open(out,'wb'))
while time.time()-T0<budget:
    it+=1; f,ch,per=d[V]
    if f is None: print('volume complete',flush=True); break
    Top=np.zeros(W,dtype=np.int64)
    for k in range(f):
        w,h=box(T,ch[k]); m=swv(Top,w).max(1); x=int(np.argmin(m)); Top[x:x+w]=int(m[x])+h
    taken=set(i for k in range(f) for i in ch[k]); tl=set(lab(T,i) for i in taken)
    li={lab(T,i):i for i,t in enumerate(T) if t['vol']==V}
    vi=[i for i,t in enumerate(T) if t['vol']==V]; seed=next(i for i in vi if i not in taken); M0=T[seed]['mat']
    cands=[]
    for g in G:
        if g['lab']&tl: continue
        mem=[li[x] for x in g['lab'] if x in li]
        if not any(T[i]['mat']==M0 for i in mem): continue
        w,h=box(T,sorted(mem)); m=swv(Top,w).max(1); x=int(np.argmin(m)); y=int(m[x])
        if g['ph'] or (x==g['U'] and y==g['V']): cands.append((g,mem))
    cands.sort(key=lambda c:c[0]['ph'])
    s0=st[(V,M0)]; F=list(s0['F']); trials=[]
    inback=T[seed]['back'] and s0['B'] and not (T[seed]['id'][0] in s0.get('form',{}) and False)
    sl=b.mats[(V,M0)]; secB=sl.index(seed)>=len(F) if s0['B'] else False
    for g,mem in cands:
        m0=[i for i in sorted(mem) if T[i]['mat']==M0]
        if not secB:
            # front section: every M0 member becomes a front slot; a back label means the front turned
            fm=dict(s0.get('form',{})); ids=[]
            for i in m0:
                t,bk=T[i]['id']
                if s0['B']:
                    want=1 if bk else 0
                    if fm.get(t,0)!=want: fm[t]=want
                    if (sl.index(i)>=len(F)):   # it sits in the back section now: needs the turn to move up
                        pass
                elif bk: continue
                ids.append(t)
            fm={k:v for k,v in fm.items() if v}
            p=F.index(T[seed]['id'][0])
            for s in ids:
                for var in ('a','b'):
                    blk=[s] if var=='a' else [s]+[x for x in ids if x!=s]
                    rest=[x for x in F if x not in blk]; q=p-sum(1 for x in F[:p] if x in blk)
                    nF=rest[:q]+blk+rest[q:]
                    if nF==F and fm==s0.get('form',{}): continue
                    trials.append(('F',nF,fm,g['ph']))
        else:
            B=list(s0['B']); p=[x[0] for x in B].index(T[seed]['id'][0])
            ids=[T[i]['id'][0] for i in m0 if sl.index(i)>=len(F)]
            for s in ids:
                for var in ('a','b'):
                    blk=[s] if var=='a' else [s]+[x for x in ids if x!=s]
                    rest=[x for x in B if x[0] not in blk]; q=p-sum(1 for x in B[:p] if x[0] in blk)
                    nB=rest[:q]+[x for x in B if x[0] in blk and x[0]==s]+[x for x in B if x[0] in blk and x[0]!=s]+rest[q:]
                    if var=='b': nB=rest[:q]+[next(x for x in B if x[0]==bb) for bb in blk]+rest[q:]
                    if nB==B: continue
                    trials.append(('B',nB,None,g['ph']))
    seen=set(); bestv=cur; bestst=None
    for kind,nX,fm,ph in trials:
        if ph and bestv[0]>cur[0]: break
        k=(kind,tuple(nX),tuple(sorted(fm.items())) if fm is not None else None)
        if k in seen: continue
        seen.add(k)
        s=copy.deepcopy(s0)
        if kind=='F':
            s['F']=nX; s['form']=fm
            if s0['B'] and not s0.get('exp'): s['B']=[(t,0) for t in nX]
        else:
            s['B']=nX; s['exp']=True
        st2=dict(st); st2[(V,M0)]=s; v,dd,TT=sc(st2)
        if v>bestv: bestv=v; bestst=(st2,dd,TT)
    if bestst is None and os.environ.get('FREE','1')=='1':
        # free trials: untaken M0 triangles whose texels (any master copy) sit just above the skyline, as seed (at p) or mate (p+1)
        sl=b.mats[(V,M0)]; secB=s0['B'] and sl.index(seed)>=len(s0['F'])
        pos=[]
        for i in sl:
            if i in taken: continue
            t=T[i]; kk=(t['vol'],t['mat'])+t['id']; best=None
            for mu in e.alt.get(kk,[b.retail[kk]]):
                u0=min(p_[0] for p_ in mu.values()); v0=min(p_[1] for p_ in mu.values())
                xx=int(max(0,min(W-1,math.floor(u0)))); dv=v0-Top[max(0,xx-3):xx+1].min()
                if 0<=dv<int(os.environ.get('DV','30')): best=dv if best is None else min(best,dv)
            if best is not None: pos.append((best,i))
        pos.sort(); F=list(s0['F'])
        for _,i in pos[:int(os.environ.get('NFREE','60'))]:
            t,bk=T[i]['id']
            if not secB:
                if sl.index(i)>=len(F) and not s0['B']: continue
                fm=dict(s0.get('form',{}))
                if s0['B']:
                    if sl.index(i)>=len(F): fm[t]=0 if fm.get(t) else 1
                fm={k:v for k,v in fm.items() if v}
                p=F.index(T[seed]['id'][0])
                for off in (0,1):
                    rest=[x for x in F if x!=t]; q=p-sum(1 for x in F[:p] if x==t)+off
                    nF=rest[:q]+[t]+rest[q:]
                    if nF==F and fm==s0.get('form',{}): continue
                    k=('F',tuple(nF),tuple(sorted(fm.items())))
                    if k in seen: continue
                    seen.add(k); s=copy.deepcopy(s0); s['F']=nF; s['form']=fm
                    if s0['B'] and not s0.get('exp'): s['B']=[(x,0) for x in nF]
                    st2=dict(st); st2[(V,M0)]=s; v,dd,TT=sc(st2)
                    if v>bestv: bestv=v; bestst=(st2,dd,TT)
            else:
                B=list(s0['B']); p=[x[0] for x in B].index(T[seed]['id'][0])
                if sl.index(i)<len(F): continue
                for off in (0,1):
                    it_=next(x for x in B if x[0]==t); rest=[x for x in B if x[0]!=t]; q=p-sum(1 for x in B[:p] if x[0]==t)+off
                    nB=rest[:q]+[it_]+rest[q:]
                    if nB==B: continue
                    k=('B',tuple(nB),None)
                    if k in seen: continue
                    seen.add(k); s=copy.deepcopy(s0); s['B']=nB; s['exp']=True
                    st2=dict(st); st2[(V,M0)]=s; v,dd,TT=sc(st2)
                    if v>bestv: bestv=v; bestst=(st2,dd,TT)
        if bestst is not None: print('free move',flush=True)
    if bestst is None and os.environ.get('FIX','1')=='1':
        # fix-chart trials: make a real candidate group G the next chart: seed + G's M0 members in a row at p, then push
        # extra flood members to the end of their material and pull missing members right after the block (a few rounds)
        def gk_(t): 
            pts=[tuple(round(t['P'][3*c+q],2) for q in range(3)) for c in range(3)]; o=sorted(range(3),key=lambda j:pts[j])
            return (tuple(pts[j] for j in o),tuple(o) in ((0,1,2),(1,2,0),(2,0,1)))
        sl=b.mats[(V,M0)]; secB=s0['B'] and sl.index(seed)>=len(s0['F'])
        for g,mem in [c for c in cands if not c[0]['ph']][:6]:
            if secB: break
            Gk=collections.Counter(gk_(T[i]) for i in mem)
            m0=[T[i]['id'][0] for i in sorted(mem) if T[i]['mat']==M0 and not T[i]['id'][1]]
            for sd in m0[:4]:
                cst=dict(st); F0=list(s0['F']); p=F0.index(T[seed]['id'][0])
                blk=[sd]+[x for x in m0 if x!=sd]; rest=[x for x in F0 if x not in blk]; q=p-sum(1 for x in F0[:p] if x in blk)
                cF={M0:rest[:q]+blk+rest[q:]}
                for rnd_ in range(int(os.environ.get('FIXR','6'))):
                    for mm,FF in cF.items():
                        s=copy.deepcopy(cst[(V,mm)]); s['F']=FF
                        if s['B'] and not s.get('exp'): s['B']=[(x,0) for x in FF]
                        cst[(V,mm)]=s
                    v,dd,TT=sc(cst)
                    if v>bestv: bestv=v; bestst=(dict(cst),dd,TT)
                    if v[0]>f: break
                    ch2=dd[V][1]
                    if f>=len(ch2): break
                    got=collections.Counter(gk_(TT[i]) for i in ch2[f])
                    extra=[i for i in ch2[f] if got[gk_(TT[i])]>Gk.get(gk_(TT[i]),0)]
                    if not extra: break
                    for i in extra:
                        t_=TT[i]; mm=t_['mat']; x=t_['id'][0]
                        if t_['id'][1] and cst[(V,mm)]['B'] and not cst[(V,mm)].get('form',{}).get(x): continue
                        FF=list(cF.get(mm,cst[(V,mm)]['F'])); FF.remove(x); FF.append(x); cF[mm]=FF
        if bestst is not None: print('fix move',flush=True)
    if bestst is None:
        print('stuck at',cur,'cands',len(cands),'trials',len(seen),'seed',lab(T,seed),'ours',sorted(lab(T,i) for i in ch[f])[:10],flush=True); break
    st,d,T=bestst; cur=bestv
    if cur[1]>best_tot[0]: best_tot=(cur[1],dict(st))
    print('it',it,cur,'cands',len(cands),'trials',len(seen),round(time.time()-T0),flush=True)
    if it%10==0: save()
save(); print('END',cur)
