# kwho.py <base.ld> <cand.ld> tri [tri...]: per-light raw change (cand - base) on the texels read by the given triangles' score points
import sys,pickle,numpy as np
sys.path.insert(0,'/home/user/work/we02/swarm/lampK/scripts'); from jlib import *
S=pickle.load(open(J+'scorer_r46b.pkl','rb')); B=LD(sys.argv[1]); N=LD(sys.argv[2]); nb=names(sys.argv[1]); nn=names(sys.argv[2])
for t in map(int,sys.argv[3:]):
    b=S.pts[t][0]; tex={(b,y,x) for tp in S.pts[t][1] for y,x,w in tp}
    def per(L,nm):
        m=np.array([(int(a),int(c),int(d)) in tex for a,c,d in L.E[:,:3]]); d={}
        for e in L.E[m]: d[nm[int(e[3])]]=d.get(nm[int(e[3])],0)+e[4:7]
        return d
    a=per(B,nb); c=per(N,nn); ch=sorted(((k,(c.get(k,0)-a.get(k,0))/len(tex)) for k in set(a)|set(c)),key=lambda kv:-np.abs(kv[1]).max())
    print('tri',t,'map',b,[(k,np.round(v,1).tolist()) for k,v in ch[:6]])
