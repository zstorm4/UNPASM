# w05.py: write states into a copy of the we05 data file: "#! order" tokens of each changed material (fronts take the
# material's first token positions in the new order, one twin each, then the other twins), and "#! backs" lines.
import sys,os,collections
CT='/home/user/work/we01/sim/ct_retail.txt'
def _exp(tok):
    a=tok.split('+'); v,m,c,i=a[0].split('.'); n=int(a[1]) if len(a)>1 else 1
    return ['%s.%s.%s.%d'%(v,m,c,int(i)+k) for k in range(n)]
def _compress(toks):
    out=[]
    for t in toks:
        v,m,c,i=t.split('.')
        if out:
            pv,pn=out[-1]; a=pv.split('.')
            if a[:3]==[v,m,c] and int(a[3])+pn==int(i): out[-1]=(pv,pn+1); continue
        out.append((t,1))
    return ['%s+%d'%(t,n) if n>1 else t for t,n in out]
_ct=None
def ctgeo():
    global _ct
    if _ct is None:
        _ct={}
        for l in open(CT):
            if l.startswith('CT '):
                a=l.split(); _ct[a[1]]=[tuple(int(c) for c in p.split(',')) for p in a[2].split('|')]
    return _ct
_cm=None
def cmat(v,m,base=None):
    global _cm
    if _cm is None:
        import pickle; _cm=pickle.load(open(os.path.join(os.path.dirname(os.path.abspath(__file__)),'cmat.pkl'),'rb'))
    return _cm[(v,str(m))]
def match(P,g):
    pts=[tuple(round(x*1000) for x in P[3*c:3*c+3]) for c in range(3)]
    return all(any(all(abs(p[q]-h[q])<=3 for q in range(3)) for h in g) for p in pts) and all(any(all(abs(p[q]-h[q])<=3 for q in range(3)) for p in pts) for h in g)
def twins(base,v,m,L):
    """front id -> list of token strings (its twins); and the material's token positions"""
    pre=cmat(v,m)+'.'; toks=[]; ct=ctgeo()
    for k,l in enumerate(L):
        if l.startswith('#! order'):
            for t in l.split()[2:]:
                if t.startswith(pre): toks+=_exp(t)
    F0=base.state[(v,m)]['F']; tw={}
    for t in F0:
        P=base.front[(v,m,t)]['P']
        tw[t]=[x for x in toks if match(P,ct[x])]
    # identical-geometry fronts share their twin lists: split them by position, in base order
    pos={x:p for p,x in enumerate(toks)}; grp=collections.defaultdict(list)
    for t in F0: grp[tuple(tw[t])].append(t)
    for key,fs in grp.items():
        if len(fs)>1 and len(key)>=len(fs) and len(key)%len(fs)==0:
            ks=sorted(key,key=lambda x:pos[x]); n=len(fs)
            for j,t in enumerate(fs): tw[t]=ks[j::n]
    return toks,tw
def check(base,v,m,L):
    toks,tw=twins(base,v,m,L); pos={x:p for p,x in enumerate(toks)}
    F0=base.state[(v,m)]['F']
    bad=[t for t in F0 if not tw[t]]
    ordr=sorted(F0,key=lambda t:min(pos[x] for x in tw[t]) if tw[t] else 1e9)
    return bad,ordr==list(F0),collections.Counter(len(x) for x in tw.values()),len(toks)
def write(base,state,path,log=print):
    L=list(base.src)
    for (v,m),st in sorted(state.items()):
        b0=base.state[(v,m)]
        if st is b0 or (st['F']==b0['F'] and st['B']==b0['B'] and not st.get('form')): continue
        if st.get('form'):
            import pickle as _p
            um=_p.load(open(os.path.join(os.path.dirname(os.path.abspath(__file__)),'umap.pkl'),'rb'))
            assert all(c==1 for c in st['form'].values()),'only turns'
            grp=collections.defaultdict(list)
            for t in st['form']:
                u=um[(v,m,t)]; assert len(u)==1,(v,m,t,u); grp[u[0][0]].append(u[0][1])
            j=max(k for k,l in enumerate(L) if l.startswith('#! apetris'))
            for mu in sorted(grp,key=int):
                L.insert(j+1,'#! apetris -turn vol%02d %s %s'%(v,mu,','.join(str(x) for x in sorted(grp[mu])))); j+=1
            log('turns %d.%s: %d'%(v,m,len(st['form'])))
        if st['F']==b0['F'] and st['B']==b0['B']: continue
        if st['F']!=b0['F']:
            toks,tw=twins(base,v,m,L)
            assert all(len(tw[t])>=1 for t in st['F']) and sum(len(tw[t]) for t in st['F'])==len(toks),(v,m)
            n=len(st['F']); first=[tw[t][0] for t in st['F']]; rest=[x for t in st['F'] for x in tw[t][1:]]
            new=first+rest; it=iter(new); pre=cmat(v,m)+'.'
            for k,l in enumerate(L):
                if not l.startswith('#! order'): continue
                parts=l.split(); out=parts[:2]; ch=False
                for t in parts[2:]:
                    if t.startswith(pre):
                        e=_exp(t); nw=[next(it) for _ in e]
                        if nw==e: out.append(t)
                        else: out.extend(nw); ch=True
                    else: out.append(t)
                if ch: L[k]=' '.join(out)
            log('order %d.%s: %d fronts reordered'%(v,m,sum(1 for a,c in zip(st['F'],b0['F']) if a!=c)))
        seg='vol%02d'%v; nb='%s %s'%(seg,m)
        L=[l for l in L if not l.startswith('#! backs '+nb+' ')]
        dflt=[(t,0) for t in st['F']]
        if st['B'] and (st['exp'] or st['B']!=dflt):
            idx={t:p for p,t in enumerate(st['F'])}
            j=max(k for k,l in enumerate(L) if l.startswith('#! order'))
            L.insert(j+1,'#! backs %s %s'%(nb,','.join('%d.%d'%(idx[t],r) if r else '%d'%idx[t] for t,r in st['B'])))
            log('backs %s written'%nb)
    os.makedirs(os.path.dirname(path),exist_ok=True); open(path,'w').write('\n'.join(L))
