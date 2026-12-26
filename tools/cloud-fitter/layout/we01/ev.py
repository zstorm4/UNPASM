import sys,pickle; sys.path.insert(0,'tools')
from fsim2 import *; import fastnb
b=Base2('committed/pkp.csv','committed/store/we01multi01.txt'); fastnb.install(b)
st=dict(b.state)
for p in sys.argv[1:]: st.update(pickle.load(open(p,'rb')))
r,d=evaluate(b,b.build(st),(1,3,4,5)); print(r,sum(r.values()),{v:d[v][0] for v in d})
