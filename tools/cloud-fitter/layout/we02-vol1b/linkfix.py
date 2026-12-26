# my/linkfix.py out.pkl rounds state.pkl..: at the first chart off retail, take the retail group it should be (most overlap) and try
# order moves that cut links to extra members or add links to missing ones; keep the best (first off, count); repeat.
import sys,os,pickle,copy,collections,math;sys.path.insert(0,'my')
from ev import *
import canon,rep
from numpy.lib.stride_tricks import sliding_window_view as swv
out=sys.argv[1]; rounds=int(sys.argv[2])
e,b,st=load(*sys.argv[3:]); V=int(os.environ.get('VOL','1'))
S,C=pickle.load(open('tools/rseq_v%d.pkl'%V,'rb')); vt=[t for t in b.T if t['vol']==V]
G=[dict(lab=frozenset('%s:%d'%(vt[i]['mat'],vt[i]['id'][0]) for i in c['g'] if not vt[i]['id'][1]),U=c['U'],V=c['V'],w=c['w'],h=c['h']) for c in C if not c['ph']]
def _geo(t): return tuple(sorted(tuple(round(x,2) for x in t['P'][3*c:3*c+3]) for c in range(3)))
_gof={((t['vol'],t['mat'])+t['id']):_geo(t) for t in b.T}
def okgeo(s):
    fl={}; ds=e.dupstrict; e.dupstrict=False; e.evaluate(s,(V,),flags=fl,strict=False); e.dupstrict=ds
    r,d,T=e.evaluate(s,(V,),strict=False)
    return collections.Counter(_gof[k] for k,ok in fl.items() if ok),r,d,T
G0,_,_,_=okgeo(b.state)
def sc(s):
    c,r,d,T=okgeo(s)
    if any(c.get(k,0)<n for k,n in G0.items()): return (-1,r[V]),d,T
    f=d[V][0]; return (f if f is not None else 10**6, r[V]),d,T
def apply(s,moves):
    s2=dict(s); ch_={}
    for (M,x,op,M2,y) in moves:
        F=list(ch_.get(M,s2[(V,M)]['F']))
        if x not in F: return None
        F.remove(x)
        if op=='end': F.append(x)
        elif op=='start': F.insert(0,x)
        else:
            if y not in F: return None
            q=F.index(y)+(op=='>'); F.insert(q,x)
        ch_[M]=F
    for M,F in ch_.items():
        F=canon.canonF(b,V,M,F); n=dict(s2[(V,M)],F=F)
        if n['B'] and not n.get('exp'): n['B']=[(t,0) for t in F]
        s2[(V,M)]=n
    return s2
def L(T,i): t=T[i]; return '%s:%d'%(t['mat'],t['id'][0])

W,H=fsim.PAGE[V]; LU=fsim.LUM[V]; INV=f32(1/LU)
def box(T,Cm):
    Lo=[min(T[i]['P'][3*c+k] for i in Cm for c in range(3)) for k in range(3)]
    Hi=[max(T[i]['P'][3*c+k] for i in Cm for c in range(3)) for k in range(3)]
    S_=[]
    for k in range(3):
        lo=f32(LU*math.floor(fsim.rnd(Lo[k])*INV)); hi=f32(LU*math.ceil(fsim.rnd(Hi[k])*INV)); S_.append(int((hi-lo)*INV)+5)
    ax=fsim.axis(T[Cm[0]]['N']); au=1 if ax==0 else 0; av=1 if ax==2 else 2
    return min(max(S_[au],6),W),min(max(S_[av],6),H)
def mv(lx,op,ly=None):
    Mx,x=lx.split(':')
    if ly is None: return (Mx,int(x),op,Mx,None)
    My,y=ly.split(':')
    if Mx!=My: return None
    return (Mx,int(x),op,My,int(y))
def fixes(T,d,R):
    f,ch,per=d[V]
    if f is None or f>=len(ch): return []
    E=e.allE(T); idx={L(T,i):i for i,t in enumerate(T) if t['vol']==V and not t['id'][1]}
    mine=set(L(T,i) for i in ch[f] if not T[i]['id'][1]); X=mine-R; Y=R-mine
    cor={}
    def corners(i):
        if i not in cor: cor[i]=[tuple(round(T[i]['P'][3*c+q],2) for q in range(3)) for c in range(3)]
        return cor[i]
    byc=collections.defaultdict(set)
    for i in range(len(T)):
        if T[i]['vol']==V:
            for p in corners(i): byc[p].add(i)
    def edgenb(i):
        c=corners(i); return [[j for j in byc[c[a]]&byc[c[bb]] if j!=i] for a,bb in ((0,1),(1,2),(0,2))]
    tr=[]; sd=L(T,ch[f][0])
    for lx in X:
        x=idx.get(lx)
        if x is None: continue
        for u in ch[f]:
            if x in E[u]:
                lu=L(T,u)
                for nbs in edgenb(u):
                    if x in nbs:
                        for w in nbs:
                            lw=L(T,w)
                            if lw==lx or T[w]['id'][1]: continue
                            tr+=[[t] for t in (mv(lw,'>',lx),mv(lw,'>',lu),mv(lw,'end'),mv(lw,'<',lx)) if t]
                tr+=[[t] for t in (mv(lx,'<',lu),mv(lx,'>',lu),mv(lx,'end'),mv(lu,'>',lx),mv(lu,'end')) if t]
        tr.append([mv(lx,'end')])
    for ly in Y:
        y=idx.get(ly)
        if y is None: continue
        for nbs in edgenb(y):
            for v in nbs:
                lv=L(T,v)
                if T[v]['id'][1]: continue
                tr+=[[t] for t in (mv(ly,'<',lv),mv(ly,'>',lv),mv(lv,'<',ly),mv(lv,'>',ly),mv(lv,'end')) if t]
        tr+=[[t] for t in (mv(ly,'<',sd),mv(ly,'end'),mv(ly,'start')) if t]
    for s_ in R:
        i=idx.get(s_)
        if i is None: continue
        n0=T[i]['N']; ax=rep.axis(n0)
        if all(sum(a*q for a,q in zip(n0,T[idx[w]]['N']))>0.9 and rep.axis(T[idx[w]]['N'])==ax for w in R if w in idx):
            t=mv(s_,'<',sd)
            if t:
                tr.append([t])
                tr+=[[t,mv(lx,'end')] for lx in X if mv(lx,'end')]
    return tr
cur,d,T=sc(st); print('start',cur,flush=True)
for rnd in range(rounds):
    f,ch,per=d[V]
    if f is None: print('complete'); break
    idx={L(T,i):i for i,t in enumerate(T) if t['vol']==V and not t['id'][1]}
    mine=set(L(T,i) for i in ch[f] if not T[i]['id'][1])
    taken=set(L(T,i) for k in range(f) for i in ch[k])
    targets=[]; best=None
    for g in G:
        if g['lab']&taken: continue
        ov=len(g['lab']&mine)
        if ov and (best is None or ov>best[0]): best=(ov,g)
    if best: targets.append((best[1]['lab'],[]))
    Top=np.zeros(W,dtype=np.int64)
    for k in range(f):
        w,h=box(T,ch[k]); m=swv(Top,w).max(1); x=int(np.argmin(m)); Top[x:x+w]=int(m[x])+h
    sd=L(T,ch[f][0]); M0=sd.split(':')[0]
    for g in G:
        if g['lab']&taken or not g['lab']: continue
        mem=[idx[x] for x in g['lab'] if x in idx]
        if len(mem)!=len(g['lab']): continue
        w,h=box(T,sorted(mem)); m=swv(Top,w).max(1); x=int(np.argmin(m)); y=int(m[x])
        if (x,y)!=(g['U'],g['V']): continue
        for s_ in g['lab']:
            if s_.split(':')[0]!=M0: continue
            n0=T[idx[s_]]['N']; ax=rep.axis(n0)
            if all(sum(a*q for a,q in zip(n0,T[i]['N']))>0.9 and rep.axis(T[i]['N'])==ax for i in mem):
                t=mv(s_,'<',sd)
                if t: targets.append((g['lab'],[t]))
    print('round',rnd,'chart',f,'targets',len(targets),flush=True)
    seen=set(); bv=cur; bs=None
    def tryit(tr):
        global bv,bs
        k=tuple(tr)
        if k in seen: return None
        seen.add(k); s2=apply(st,tr)
        if s2 is None: return None
        v,dd,TT=sc(s2)
        if v>bv: bv=v; bs=(s2,dd,TT,tr)
        return s2,dd,TT
    for R,pre in targets:
        if pre:
            r_=tryit(pre)
            if r_ is None: continue
            s1,d1,T1=r_
        else: s1,d1,T1=st,d,T
        if d1[V][0] is not None and d1[V][0]>f: continue
        for fx in fixes(T1,d1,R): tryit(pre+fx)
    if bs is None: print('stuck',cur,'trials',len(seen),flush=True); break
    st,d,T,tr=bs; cur=bv; print(' ->',cur,tr,flush=True)
    pickle.dump({k:x for k,x in st.items() if x is not b.state[k]},open(out,'wb'))
pickle.dump({k:x for k,x in st.items() if x is not b.state[k]},open(out,'wb'))
print('END',cur)
