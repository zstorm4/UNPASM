import sys,pickle; sys.path.insert(0,'tools')
from fsim2 import *; import fastnb
b=Base2('committed/pkx.csv','committed/store/we02multi02.txt'); fastnb.install(b)
st=dict(b.state)
for p in sys.argv[1:]: st.update(pickle.load(open(p,'rb')))
r,d=evaluate(b,b.build(st),tuple(range(1,13))); print(r,sum(r.values()),{v:d[v][0] for v in d})
