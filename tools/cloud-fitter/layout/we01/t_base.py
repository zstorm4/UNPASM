import sys,time; sys.path.insert(0,'tools')
from fsim2 import *; import fastnb
t0=time.time(); b=Base2('committed/pkp.csv','committed/store/we01multi01.txt'); nb=fastnb.install(b); print('load',time.time()-t0)
t0=time.time(); r,d=evaluate(b,b.build(b.state),tuple(sorted(PAGE))); print(r,sum(r.values()),time.time()-t0)
