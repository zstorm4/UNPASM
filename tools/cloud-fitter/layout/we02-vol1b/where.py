import sys,pickle; sys.path.insert(0,'tools')
from eng import *
e=Eng(); st=dict(e.b.state); V=int(sys.argv[1]); want=sys.argv[2].split(',')
for p in sys.argv[3:]: st.update(pickle.load(open(p,'rb')))
r,d,T=e.evaluate(st,[V],strict=False); f,ch,per=d[V]; fsim.pack(T,ch,V); WH=fsim.pack.wh
for k,c in enumerate(ch):
    l=['%s:%d'%(T[i]['mat'],T[i]['id'][0]) for i in c]
    if any(w in l for w in want): print(k,per[k],WH[k],' '.join(l)[:200])
