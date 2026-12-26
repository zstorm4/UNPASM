# evalv.py vol pkl... : for each state, that volume's blocks on the base state: at-place count of the volume and losses vs base (all volumes)
import sys,pickle,glob; sys.path.insert(0,'/home/user/work/we07/swarm/agentC/tools')
from s7 import *
w=pickle.load(open('/home/user/work/we07/swarm/agentC/w_base.pkl','rb'))
b=base_state(w)
def okset(st):
    S,R=w.seq(st); E=w.neighbours(S,R); ok=set()
    for u in range(7): ok|=set(w.score(S,R,E,u,True)[6])
    return ok
ref=okset(b); v=int(sys.argv[1]); res=[]
for p in sys.argv[2:]:
    try: s2=pickle.load(open(p,'rb'))
    except Exception: continue
    d={k:ts for k,ts in s2}; st=[(k,d[k] if k[0]==v else ts) for k,ts in b]
    ok=okset(st); nv=sum(1 for r in ok if w.vol[r]==v); lost=len(ref-ok)
    res.append((lost==0,nv,-lost,p))
for r in sorted(res,reverse=True)[:6]: print(r)
