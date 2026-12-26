# x9.py tri before_tri statefiles: move tri right before before_tri in mat 14 (canonical twins), show charts 344-366
import sys,pickle; sys.path.insert(0,'tools')
from eng import *
import canon
e=Eng(); b=e.b; st=dict(b.state); V=1; M='14'
x=int(sys.argv[1]); y=int(sys.argv[2])
for p in sys.argv[3:]: st.update(pickle.load(open(p,'rb')))
F=[z for z in st[(V,M)]['F'] if z!=x]; q=F.index(y); F=canon.canonF(b,V,M,F[:q]+[x]+F[q:])
s2=dict(st); s2[(V,M)]=dict(st[(V,M)],F=F); r,d,T=e.evaluate(s2,[V],strict=False); f,ch,per=d[V]; fsim.pack(T,ch,V); WH=fsim.pack.wh
print(r,f)
for k in range(344,min(len(ch),367)): print(k,per[k],WH[k],' '.join('%s:%d'%(T[i]['mat'],T[i]['id'][0]) for i in ch[k])[:150])
pickle.dump({(V,M):s2[(V,M)]},open('runs/x9.pkl','wb'))
