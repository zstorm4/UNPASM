import sys,pickle,itertools; sys.path.insert(0,'/home/user/work/we07/swarm/agentC/tools')
from s7 import *
from fast7 import Fast
D='/home/user/work/we07/swarm/agentC/'
w=pickle.load(open(D+'w_base.pkl','rb')); RET=pickle.load(open(D+'ret2.pkl','rb')); F=Fast(w)
def posrot(st):
    pos={};rot={};p=0
    for key,ts in st:
        for row,r in ts: pos[row]=p; rot[row]=r; p+=1
    return pos,rot
def ev(st,v):
    pos,rot=posrot(st); E=F.all_E(pos,rot)
    VR=sorted([int(r) for r in np.nonzero(w.vol==v)[0]],key=lambda r:pos[r])
    k,fs,_=F.charts(VR,rot,E,v,[c[0] for c in RET[v]]); return k,fs,E,pos,rot
