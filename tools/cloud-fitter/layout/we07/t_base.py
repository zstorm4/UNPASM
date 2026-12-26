import sys,time,pickle; sys.path.insert(0,'/home/user/work/we07/swarm/agentC/tools')
from s7 import *
t=time.time(); w=World(sys.argv[1]); print('load',round(time.time()-t,1)); pickle.dump(w,open(sys.argv[2],'wb'))
st=base_state(w); S,R=w.seq(st); t=time.time(); E=w.neighbours(S,R); print('nb',round(time.time()-t,2))
tot=0
for v in range(7):
    t=time.time(); ok,first,pg=w.score(S,R,E,v); tot+=ok; print(v,ok,first,pg,round(time.time()-t,2), 'base_ok',int(w.base_ok[w.vol==v].sum()))
print('total',tot)
