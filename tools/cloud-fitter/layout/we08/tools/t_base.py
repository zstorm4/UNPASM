import sys,time; sys.path.insert(0,'tools')
from fsim2 import *; import fastnb
b=Base2('base/pkp.csv','base/store/we08multi08.txt')
t=time.time(); r,d=evaluate(b,b.build(b.state),(1,3,4,5)); print(r,{v:d[v][0] for v in d},time.time()-t)
nb=fastnb.install(b); t=time.time(); r,d=evaluate(b,b.build(b.state),(3,4)); print(r,{v:d[v][0] for v in d},time.time()-t)
