# w04.py: we04 writer = w08.write plus two-sided turns ("#! apetris -turn volNN <m-1> <pre-order idx>", toggled against the
# existing line) and "#! backs volNN <m-1> ..." lines (inserted before the first "#! order" line). apemap.pkl maps F id -> apetris idx.
import sys,os,pickle,copy; sys.path.insert(0,os.path.dirname(os.path.abspath(__file__)))
import w08
D=os.path.join(os.path.dirname(os.path.abspath(__file__)),'..')
def write(base,state,path,log=print):
    am=pickle.load(open(os.path.join(D,'apemap.pkl'),'rb'))
    L=list(base.src); st2={}
    turns={}
    for (v,m),st in state.items():
        b0=base.state[(v,m)]
        fm=st.get('form',{})
        assert all(f in (1,2,3,4) for f in fm.values()),'form 5 not supported'
        FLIP[(v,m)]=set(t for t,f in fm.items() if f in (1,2))
        if fm: turns[(v,m)]=(sorted(am[(v,m)][t] for t,f in fm.items() if f in (1,3)),sorted(am[(v,m)][t] for t,f in fm.items() if f in (2,3,4)),sorted(am[(v,m)][t] for t,f in fm.items() if f==4))
        s=dict(st); s['form']={}; st2[(v,m)]=s
    # order lines (fronts) via w08 with forms stripped; backs handled here
    st3={}
    for (v,m),s in st2.items():
        s=dict(s); s['B']=base.state[(v,m)]['B'] if not s['B'] else [(t,0) for t in s['F']]; s['exp']=False; st3[(v,m)]=s
    class B2: pass
    b2=copy.copy(base); b2.src=L
    tmp=path+'.tmp'; w08.write(b2,st3,tmp,log); L=open(tmp).read().split('\n'); os.remove(tmp)
    late=[]
    for (v,m),(idx,fl,lt) in turns.items():
        seg='vol%02d'%v; mm=int(m)-1; pre='#! apetris -turn %s %d '%(seg,mm)
        if fl: late.append('#! apetris -flip %s %d %s'%(seg,mm,','.join(map(str,fl))))
        if lt: late.append('#! apetris -turn %s %d %s'%(seg,mm,','.join(map(str,lt))))
        old=[l for l in L if l.startswith(pre)]
        cur=set(int(x) for x in old[0][len(pre):].split(',')) if old else set()
        new=sorted(cur.symmetric_difference(idx))
        if old:
            k=L.index(old[0])
            if new: L[k]=pre+','.join(map(str,new))
            else: del L[k]
        elif new:
            k=next(i for i,l in enumerate(L) if l.startswith('#! apetris') or l.startswith('#! from'))
            L.insert(k,pre+','.join(map(str,new)))
        log('turn %s %d: %s'%(seg,mm,new))
    if late:
        k=max(i for i,l in enumerate(L) if l.startswith('#! apetris') or l.startswith('#! sha256'))+1
        L[k:k]=late; log('late lines: %s'%late)
    for (v,m),st in state.items():
        if not st['B']: continue
        dflt=[(t,0) for t in st['F']]
        if st['B']==dflt and not st.get('exp'): continue
        if st['B']==dflt: continue
        idx={t:p for p,t in enumerate(st['F'])}
        nb='vol%02d %s'%(v,m)
        L=[l for l in L if not l.startswith('#! backs '+nb+' ')]
        j=next(i for i,l in enumerate(L) if l.startswith('#! order'))
        L.insert(j,'#! backs %s %s'%(nb,','.join('%d.%d'%(idx[t],r) if r else '%d'%idx[t] for t,r in st['B'])))
        log('backs %s written'%nb)
    os.makedirs(os.path.dirname(path),exist_ok=True); open(path,'w').write('\n'.join(L))

# unfolded ("#! nofold") materials: a face and its reversed twin share corners; keep the token whose compiled corner order is a
# rotation of the face's (compiled order keeps winding)
_twins0=w08.twins
WIND=False
FLIP={}
def _rot(P,g):
    pts=[tuple(round(x*1000) for x in P[3*c:3*c+3]) for c in range(3)]
    perm=tuple(min(range(3),key=lambda k:sum(abs(p[q]-g[k][q]) for q in range(3))) for p in pts)
    return perm in ((0,1,2),(1,2,0),(2,0,1))
def twins_w(base,v,m,L):
    toks,tw=_twins0(base,v,m,L); ct=w08.ctgeo()
    if WIND:
        for t in tw:
            if len(tw[t])>1:
                P=base.front[(v,m,t)]['P']; fl=t in FLIP.get((v,m),())
                tw[t]=sorted(tw[t],key=lambda x:_rot(P,ct[x])==fl)
    if sum(len(x) for x in tw.values())>len(toks):
        for t in tw:
            if len(tw[t])>1:
                P=base.front[(v,m,t)]['P']; k=[x for x in tw[t] if _rot(P,ct[x])]
                if k: tw[t]=k
    return toks,tw
w08.twins=twins_w
