# w02.py: we02 writer = w08.write (order tokens by geometry twins; untouched tokens byte-identical) with the compiled material of
# each lmpack material found by geometry, plus "#! apetris -turn volNN <m> <pre-order idx>" lines for turned fronts (premap.pkl).
import sys,os,pickle,collections; sys.path.insert(0,os.path.dirname(os.path.abspath(__file__)))
import w08
D=os.path.join(os.path.dirname(os.path.abspath(__file__)),'..')
_cm={}
def cmat_geo(base):
    if _cm: return _cm
    ct=w08.ctgeo(); idx=collections.defaultdict(list)
    for k,g in ct.items(): idx[tuple(sorted(g))].append(k)
    tally=collections.defaultdict(collections.Counter)
    for (v,m,t),f in base.front.items():
        pts=tuple(sorted(tuple(round(x*1000) for x in f['P'][3*c:3*c+3]) for c in range(3)))
        for k in idx.get(pts,()): tally[(v,m)]['.'.join(k.split('.')[:2])]+=1
    ncm=collections.Counter('.'.join(k.split('.')[:2]) for k in ct)
    nl=collections.Counter((t['vol'],t['mat']) for t in base.T)
    for k,c in tally.items():
        ok=[p for p,_ in c.most_common() if ncm[p]==nl[k]]
        _cm[k]=ok[0] if ok else c.most_common(1)[0][0]
    return _cm
_tw0=w08.twins
def twins_d(base,v,m,L):
    toks,tw=_tw0(base,v,m,L)
    grp=collections.defaultdict(list); pos={x:p for p,x in enumerate(toks)}; F0=base.state[(v,m)]['F']; fp={t:p for p,t in enumerate(F0)}
    for t,x in tw.items(): grp[tuple(sorted(x))].append(t)
    for x,ts in grp.items():
        xs=sorted(x,key=lambda q:pos[q]); ts=sorted(ts,key=lambda t:fp[t])
        if len(ts)>1 and len(x)%len(ts)==0:
            k=len(x)//len(ts)
            if k==1:
                for n,t in enumerate(ts): tw[t]=[xs[n]]
            else:
                for n,t in enumerate(ts): tw[t]=xs[n*k:(n+1)*k]
        elif len(ts)>1 and len(x)<len(ts):
            # fewer tokens than copies: the copy whose base place has no token keeps none
            got=set()
            for t in ts:
                q=[y for y in xs if pos[y]==fp[t]]
                if q: tw[t]=q; got.add(q[0])
                else: tw[t]=[]
            rest=[y for y in xs if y not in got]
            for t in ts:
                if not tw[t] and rest: tw[t]=[rest.pop(0)]
    return toks,tw
w08.twins=twins_d
def write(base,state,path,log=print):
    cm=cmat_geo(base); w08.cmat=lambda v,m: cm[(v,m)]
    pm=pickle.load(open(os.path.join(D,'premap2.pkl'),'rb')); tmat={}
    st2={}; turns={}
    for (v,m),st in state.items():
        fm=st.get('form',{})
        assert all(f==1 for f in fm.values())
        if fm:
            ms=set(pm[(v,m,t)][0][0] for t in fm); assert len(ms)==1,(v,m,ms); tmat[(v,m)]=ms.pop()
            assert all(len(pm[(v,m,t)])==1 for t in fm),(v,m)
            turns[(v,m)]=sorted(pm[(v,m,t)][0][1] for t in fm)
        s=dict(st); s['form']={}
        if s['B'] and not s.get('exp'): s['B']=base.state[(v,m)]['B'] if s['F']==base.state[(v,m)]['F'] else [(t,0) for t in s['F']]
        st2[(v,m)]=s
    for (v,m),s in list(st2.items()):
        b0=base.state[(v,m)]
        if s['F']==b0['F']: continue
        toks,tw=w08.twins(base,v,m,base.src)
        if sum(len(tw[t]) for t in s['F'])!=len(toks):
            log('SKIP %d.%s: order tokens do not map (%d tokens, %d twins)'%(v,m,len(toks),sum(len(tw[t]) for t in s['F'])))
            st2[(v,m)]=b0; turns.pop((v,m),None)
    b2=base; L0=list(base.src)
    tmp=path+'.tmp'; os.makedirs(os.path.dirname(path),exist_ok=True)
    w08.write(base,st2,tmp,log); L=open(tmp).read().split('\n'); os.remove(tmp)
    for (v,m),idx in turns.items():
        line='#! apetris -turn vol%02d %d %s'%(v,int(tmat[(v,m)]),','.join(map(str,idx)))
        k=next(i for i,l in enumerate(L) if l.startswith('#! sha256'))+1
        L.insert(k,line); log(line)
    open(path,'w').write('\n'.join(L))
