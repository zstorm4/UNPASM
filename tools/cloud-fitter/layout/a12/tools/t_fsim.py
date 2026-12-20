import sys,time; sys.path.insert(0,'tools')
from fsim import *
b=Base(sys.argv[1],sys.argv[2])
t=time.time(); T=b.build(b.state); r,d=evaluate(b,T,(1,2,3,4)); print(r,{v:d[v][0] for v in d},time.time()-t)
