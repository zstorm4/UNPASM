import sys,pickle; sys.path.insert(0,'tools')
from eng import *
e=Eng(); st=dict(e.b.state)
vols=[int(x) for x in sys.argv[1].split(',')]
for p in sys.argv[2:]: st.update(pickle.load(open(p,'rb')))
r,d,T=e.evaluate(st,vols,strict=False); print(r,sum(r.values()),{v:d[v][0] for v in vols})
