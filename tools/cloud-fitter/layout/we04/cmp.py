# cmp.py state.pkl... : gained / lost at-place triangles vs base, per vol (fsim flags, keyed by geometry id)
import sys,pickle,collections; sys.path.insert(0,'tools')
from fsim2 import *; import fastnb
b=Base2('committed/pkx.csv','committed/store/we04multi04.txt'); fastnb.install(b)
f0={}; evaluate(b,b.build(b.state),(1,3,4,5),flags=f0)
st=dict(b.state)
for p in sys.argv[1:]: st.update(pickle.load(open(p,'rb')))
f1={}; r,d=evaluate(b,b.build(st),(1,3,4,5),flags=f1)
g=collections.Counter(); l=collections.Counter()
for k in f0:
    if f1[k] and not f0[k]: g[k[0]]+=1
    if f0[k] and not f1[k]: l[k[0]]+=1
print(r,sum(r.values()),'gained',dict(g),'lost',dict(l))
