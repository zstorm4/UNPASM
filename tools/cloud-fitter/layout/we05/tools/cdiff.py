# cdiff.py v state.pkl|- : charts of ours not in retail and retail not in ours
import sys,pickle; sys.path.insert(0,'tools')
from fsim2 import *; import rep,fastnb
v=int(sys.argv[1]); b=Base2('committed/pkp.csv','committed/store/we05multi05.txt'); fastnb.install(b)
st=dict(b.state)
if sys.argv[2]!='-': st.update(pickle.load(open(sys.argv[2],'rb')))
RET=[frozenset(lab) for n,lab,*_ in pickle.load(open('rchart_v%d.pkl'%v,'rb'))]
lab=lambda t:(t['mat'],t['id'][0],'b' if t['id'][1] else 'f')
T=b.build(st); E=rep.neighbours(T); ch=[frozenset(lab(T[i]) for i in C) for C in rep.charts(T,E,v)]
f=lambda c:' '.join('%s:%d%s'%x for x in sorted(c,key=lambda x:(x[0],x[2],x[1])))
S=set(ch); R=set(RET)
print('ours only:',' | '.join('[%d] %s'%(n,f(c)) for n,c in enumerate(ch) if c not in R))
print('retail only:',' | '.join('[%d] %s'%(n,f(c)) for n,c in enumerate(RET) if c not in S))
