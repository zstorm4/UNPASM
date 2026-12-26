# show.py v state.pkl|- [n]: our chart seq vs retail around the first mismatch
import sys,pickle; sys.path.insert(0,'tools')
from fsim2 import *; import rep,fastnb
v=int(sys.argv[1]); b=Base2('committed/pkp.csv','committed/store/we08multi08.txt'); fastnb.install(b)
st=dict(b.state)
if sys.argv[2]!='-': st.update(pickle.load(open(sys.argv[2],'rb')))
RET=[frozenset(lab) for n,lab,*_ in pickle.load(open('rchart_v%d.pkl'%v,'rb'))]
lab=lambda t:(t['mat'],t['id'][0],'b' if t['id'][1] else 'f')
T=b.build(st); E=rep.neighbours(T); ch=[frozenset(lab(T[i]) for i in C) for C in rep.charts(T,E,v)]
k=0
while k<len(ch) and ch[k]==RET[k]: k+=1
n=int(sys.argv[3]) if len(sys.argv)>3 else 20
f=lambda c:' '.join('%s:%d%s'%x for x in sorted(c,key=lambda x:(x[0],x[2],x[1])))
print('prefix',k,'ours',len(ch),'retail',len(RET),'in retail set',sum(c in set(RET) for c in ch))
print('OURS  :',' | '.join(f(c) for c in ch[max(0,k-2):k+n]))
print('RETAIL:',' | '.join(f(c) for c in RET[max(0,k-2):k+n]))
