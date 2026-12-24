# padlamps.py: each lamp's direct light (base sim) on the lightmap texels read by score points within 12 units of a placed object (gom_jpad00)
import sys,pickle,numpy as np
sys.path.insert(0,'/home/user/work/we02/swarm/lampN/scripts'); from jlib import *
S=pickle.load(open(J+'scorer_r52c.pkl','rb')); L=LD(J+'runs/base.ld'); nm=names(J+'runs/base.ld')
BW=np.array([(1/3,1/3,1/3),(2/3,1/6,1/6),(1/6,2/3,1/6),(1/6,1/6,2/3)])
tex=set()
for i,t in enumerate(S.T):
    pts=BW@np.array(t[2][3:12]).reshape(3,3)
    for q in range(4):
        if (np.linalg.norm(PADS-pts[q],axis=1)<12).any():
            b=S.pts[i][0]
            for y,x,w in S.pts[i][1][q]:
                for dy in (-2,-1,0,1,2):
                    for dx in (-2,-1,0,1,2): tex.add((b,y+dy,x+dx))
E=L.E; key=set(tex); m=np.array([(int(e0),int(e1),int(e2)) in key for e0,e1,e2 in E[:,:3]])
J_=E[m,3].astype(int); mx={}
for j,v in zip(J_,E[m,4:7].max(1)): mx[j]=max(mx.get(j,0),v)
out=sorted(((nm[j],v) for j,v in mx.items()),key=lambda x:-x[1])
print([(n,round(v,2)) for n,v in out])
open(J+'padfreeze.txt','w').write(','.join(n for n,v in out if v>0.8 and n!='bounce'))
print('freeze:',open(J+'padfreeze.txt').read())
