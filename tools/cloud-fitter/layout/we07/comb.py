# comb.py out.pkl vol:state.pkl ...  -> base state with each named volume's blocks taken from its state
import sys,pickle; sys.path.insert(0,'/home/user/work/we07/swarm/agentC/tools')
from s7 import *
w=pickle.load(open('/home/user/work/we07/swarm/agentC/w_base.pkl','rb'))
st=base_state(w)
for a in sys.argv[2:]:
    v,p=a.split(':'); v=int(v); s2=pickle.load(open(p,'rb'))
    d={k:ts for k,ts in s2}
    st=[(k,d[k] if k[0]==v else ts) for k,ts in st]
pickle.dump(st,open(sys.argv[1],'wb'))
S,R=w.seq(st); E=w.neighbours(S,R); print([w.score(S,R,E,u)[0] for u in range(7)])
