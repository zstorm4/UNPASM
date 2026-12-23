# dg2.py vol [state.pkl..]: as dg.py, with the engine (duplicate master copies counted)
import sys,pickle,os; sys.path.insert(0,'tools')
from eng import *
e=Eng(); b=e.b; V=int(sys.argv[1]); st=dict(b.state)
for p in sys.argv[2:]: st.update(pickle.load(open(p,'rb')))
r,d,T=e.evaluate(st,(V,),strict=False); first,ch,per=d[V]
print('count',r,'first off',first,'charts',len(ch))
S,C=pickle.load(open(os.environ.get('SEQ','tools/rseq_v%d.pkl'%V),'rb')); vt=[t for t in b.T if t['vol']==V]
lab=lambda t:'%s:%d%s'%(t['mat'],t['id'][0],'b' if t['id'][1] else '')
R=[sorted(lab(vt[i]) for i in c['g']) for c in S]
A=int(os.environ.get('A',max(0,(first or 0)-3))); N=int(os.environ.get('N',12))
for k in range(A,min(A+N,max(len(ch),len(R)))):
    o=[lab(T[i]) for i in ch[k]] if k<len(ch) else []
    print(k,'ok' if k<len(per) and per[k] else '--','OUR',' '.join(o[:14]),'| RET',' '.join(R[k][:14]) if k<len(R) else '')
