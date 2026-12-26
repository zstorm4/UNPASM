# turns.py vol out.pkl [init.pkl..]: turn every two-sided front whose back retail packs first (retail sequence order)
import sys,os,pickle,copy; sys.path.insert(0,os.path.dirname(os.path.abspath(__file__)))
from eng import *
V=int(sys.argv[1]); e=Eng(); b=e.b; st=dict(b.state)
for p in sys.argv[3:]: st.update(pickle.load(open(p,'rb')))
S,C=pickle.load(open(os.environ.get('SEQ','tools/rseq_v%d.pkl'%V),'rb')); vt=[t for t in b.T if t['vol']==V]
first={}
for n,c in enumerate(S):
    for i in c['g']: first.setdefault((vt[i]['mat'],vt[i]['id'][0],vt[i]['id'][1]),n)
new={}
for (v,m),s0 in st.items():
    if v!=V or not s0['B']: continue
    tu={t for t in s0['F'] if first.get((m,t,True),1e9)<first.get((m,t,False),1e9)}
    s=copy.deepcopy(s0); s['form']={t:1 for t in tu}; new[(v,m)]=s; print(m,'turn',sorted(tu))
r0,d0,_=e.evaluate(st,(V,),strict=False); st.update(new); r,d,_=e.evaluate(st,(V,),strict=False)
print('before',r0,d0[V][0],'after',r,d[V][0])
dd={k:x for k,x in st.items() if x is not b.state[k]}; pickle.dump(dd,open(sys.argv[2],'wb'))
