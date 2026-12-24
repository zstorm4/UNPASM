# padwho.py <cand.ld>: which lights change the texels read by score points within 12 units of each placed object (base -> cand)
import sys,pickle,numpy as np
sys.path.insert(0,'/home/user/work/we02/swarm/lampN/scripts'); from jlib import *
S=pickle.load(open(J+'scorer_r52c.pkl','rb')); B=LD(J+'runs/base.ld'); N=LD(sys.argv[1]); nm=names(J+'runs/base.ld')
BW=np.array([(1/3,1/3,1/3),(2/3,1/6,1/6),(1/6,2/3,1/6),(1/6,1/6,2/3)])
for pi,p in enumerate(PADS):
    tex=set()
    for i,t in enumerate(S.T):
        pts=BW@np.array(t[2][3:12]).reshape(3,3)
        for q in range(4):
            if np.linalg.norm(pts[q]-p)<12:
                for y,x,w in S.pts[i][1][q]:
                    for dy in (-2,-1,0,1,2):
                        for dx in (-2,-1,0,1,2): tex.add((S.pts[i][0],y+dy,x+dx))
    def per(L):
        m=np.array([(int(a),int(b),int(c)) in tex for a,b,c in L.E[:,:3]]); d={}
        for e in L.E[m]: k=(int(e[3]),int(e[0]),int(e[1]),int(e[2])); d[k]=e[4:7]
        return d
    a=per(B); b=per(N); ch={}
    for k in set(a)|set(b):
        v=np.abs(b.get(k,0)-a.get(k,0)).max(); ch[k[0]]=max(ch.get(k[0],0),v)
    print('pad',pi,[(nm[j],round(v,2)) for j,v in sorted(ch.items(),key=lambda x:-x[1])[:10] if v>0.05])
