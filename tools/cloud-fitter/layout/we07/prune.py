# prune.py in.pkl out.pkl : undo corner turns that the at-place set doesn't need (all volumes checked)
import sys,pickle; sys.path.insert(0,'/home/user/work/we07/swarm/agentC/tools')
from s7 import *
w=pickle.load(open('/home/user/work/we07/swarm/agentC/w_base.pkl','rb'))
st=pickle.load(open(sys.argv[1],'rb'))
def okset(st):
    S,R=w.seq(st); E=w.neighbours(S,R); ok=set()
    for u in range(7): ok|=set(w.score(S,R,E,u,True)[6])
    return ok
ref=okset(st); print('start',len(ref))
rots=[(bi,q) for bi,(k,ts) in enumerate(st) for q,e in enumerate(ts) if e[1]]
print('rotations',len(rots)); kept=0
for bi,q in rots:
    old=st[bi][1][q][1]; st[bi][1][q][1]=0
    if okset(st)>=ref: print('undo',st[bi][1][q][0])
    else: st[bi][1][q][1]=old; kept+=1
print('kept',kept,'final',len(okset(st)))
pickle.dump(st,open(sys.argv[2],'wb'))
