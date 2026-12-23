import sys,time; sys.path.insert(0,'tools')
from fsim2 import *; import fastnb
t=time.time(); b=Base2('committed/pkp.csv','committed/store/we08multi08.txt'); print('load',time.time()-t)
t=time.time(); nb=fastnb.install(b); print('nb',time.time()-t)
t=time.time(); r,d=evaluate(b,b.build(b.state),(1,2,3,4)); print(r,sum(r.values()),time.time()-t)
for v in d: print(v,d[v][0],len(d[v][1]))
