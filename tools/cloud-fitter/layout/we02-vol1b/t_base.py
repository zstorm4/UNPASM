import sys,time; sys.path.insert(0,'tools')
from fsim2 import *; import fastnb, fsim
b=Base2('committed/pkx.csv','committed/store/we02multi02.txt')
t=time.time(); nb=fastnb.install(b); print('nb',time.time()-t)
V=tuple(range(16))
for S in (False,True):
    fsim.STRICT=S; t=time.time(); r,d=evaluate(b,b.build(b.state),V); print('strict',S,r,sum(max(x,0) for x in r.values()),{v:d[v][0] for v in d},time.time()-t)
