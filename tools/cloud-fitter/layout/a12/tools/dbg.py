import sys,pickle; sys.path.insert(0,'tools')
from fsim2 import *; from init2 import retail_state
import rep, fastnb
def lab(t): return '%d.%s:%d%s'%(t['vol'],t['mat'],t['id'][0],'b' if t['id'][1] else 'f')
def show(b,st,targets):
    T=b.build(st); E=rep.neighbours(T); L={lab(t):i for i,t in enumerate(T)}
    nb=fastnb.NB(b.build(b.state)) if not hasattr(b,'_nb') else b._nb; b._nb=nb
    for g in targets:
        i=L[g]; t=T[i]
        cands=sorted((L[lab(T[j])] for j in []),)
        print(g,'idx',i,'N',[round(x,2) for x in t['N']],'E',[(lab(T[j]) if j>=0 else '-') for j in E[i]],
              'cand',sorted(((idx,lab(T[idx])) for idx in [L.get('%d.%s:%d%s'%(c[0],c[1],c[2],'b' if c[3] else 'f')) for c in nb.cand.get((t['vol'],t['mat'])+tuple(t['id']),())] if idx is not None)))
if __name__=='__main__':
    b=Base2('committed/pkp.csv','committed/store/we06multi06.txt'); fastnb.install(b)
    st=dict(b.state)
    if len(sys.argv)>2: st.update(pickle.load(open(sys.argv[2],'rb')))
    else:
        for vm in [(2,'25'),(3,'43'),(3,'44')]: st[vm]=retail_state(b,*vm)
    show(b,st,sys.argv[1].split(','))
