import sys,pickle; sys.path.insert(0,'tools')
from fsim2 import *; import fastnb,rep
b=Base2('committed/pkp.csv','committed/store/we08multi08.txt'); nb=fastnb.install(b)
st=dict(b.state)
if len(sys.argv)>3 and sys.argv[3]!='-': st.update(pickle.load(open(sys.argv[3],'rb')))
T=b.build(st); E=rep.neighbours(T); idx={fastnb.gid(t):i for i,t in enumerate(T)}
m=sys.argv[1]; V=int(m.split(':')[0]); mm=m.split(':')[1]
for t in [int(x) for x in sys.argv[2].split(',')]:
    i=idx[(V,mm,t,False)]; n0=T[i]['N']
    print('tri',mm,t,'pos',i,'N',[round(x,3) for x in n0],'axis',rep.axis(n0))
    for e in range(3):
        j=E[i][e]
        if j>=0:
            n=T[j]['N']; print('  e',e,'->',T[j]['mat'],T[j]['id'][0],'pos',j,'dot',round(sum(a*c for a,c in zip(n0,n)),3),'axis',rep.axis(n))
    cands=[idx[x] for x in nb.cand[fastnb.gid(T[i])] if x in idx]
    print('  cand',[(T[j]['mat'],T[j]['id'][0],j) for j in sorted(cands)])
