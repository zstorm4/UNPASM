# w05.py: write states into a copy of the we05 data file: "#! order" tokens of each changed material (fronts take the
# material's first token positions in the new order, one twin each, then the other twins), and "#! backs" lines.
import sys,os,collections
CT='/home/user/work/we02/swarm/agentF/ct_retail.txt'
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
def cmat(v,m): return '%d.%d'%(v-1,int(m)-1)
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
        if st is b0 or (st['F']==b0['F'] and st['B']==b0['B'] and not st.get('form') and not st.get('force')): continue
        assert not st.get('form'), 'forms not supported here'
        if st['F']!=b0['F'] or st.get('force'):
            toks,tw=twins(base,v,m,L)
            assert sum(len(tw[t]) for t in st['F'])==len(toks),(v,m)
            if not all(len(tw[t])>=1 for t in st['F']): log('note %d.%s: %d fronts have no order token'%(v,m,sum(1 for t in st['F'] if not tw[t])))
            n=len(st['F']); first=[tw[t][0] for t in st['F'] if tw[t]]; rest=[x for t in st['F'] if tw[t] for x in tw[t][1:]]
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
        _bm=dict(x.split(':') for x in os.environ.get('BACKSMAT','').split(',') if x); L=[l for l in L if not l.startswith('#! backs %s %s '%(seg,_bm.get(str(m),m)))]
        dflt=[(t,0) for t in st['F']]
        if st['B'] and (st['exp'] or st['B']!=dflt):
            idx={t:p for p,t in enumerate(st['F'])}
            j=L.index('#! turnfold') if '#! turnfold' in L else max(k for k,l in enumerate(L) if l.startswith('#! sha256') or l.startswith('#! apetris') or l.startswith('#! backs'))
            bm=dict(x.split(':') for x in os.environ.get('BACKSMAT','').split(',') if x)
            nb2='%s %s'%(seg,bm.get(str(m),m))
            L.insert(j+1,'#! backs %s %s'%(nb2,','.join('%d.%d'%(idx[t],r) if r else '%d'%idx[t] for t,r in st['B'])))
            log('backs %s written'%nb)
    os.makedirs(os.path.dirname(path),exist_ok=True); open(path,'w').write('\n'.join(L))
