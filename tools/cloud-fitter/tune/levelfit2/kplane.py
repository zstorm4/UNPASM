# kplane.py [data file] [out]: per lamp, the smallest distance to the PLANE of a triangle that lies within 3 radii of the lamp (grazing-light
# hazard: a lamp near the plane of a surface it lights changes that surface's light ~ in proportion to its plane distance, so a
# step-sized derivative says nothing about it). Writes "<name> plane_dist steps map tri" per lamp.
import sys,pickle,numpy as np
sys.path.insert(0,'/home/user/work/we02/swarm/lampK/scripts'); from jlib import *
D=sys.argv[1] if len(sys.argv)>1 else '/home/user/src/data/Worlds/we02multi02.txt'; O=sys.argv[2] if len(sys.argv)>2 else J+'lampplane.txt'
S=pickle.load(open(J+'scorer_r46b.pkl','rb'))
T=np.array([np.array(t[2][3:12]).reshape(3,3) for t in S.T]); n=np.cross(T[:,1]-T[:,0],T[:,2]-T[:,0]); nn=np.linalg.norm(n,axis=1); ok=nn>1e-9
n=n/np.maximum(nn,1e-12)[:,None]; cen=T.mean(1); rad=np.linalg.norm(T-cen[:,None],axis=2).max(1)
out=[]
for l in open(D).read().split('\n')[1:]:
    if not l.strip() or l.startswith('#'): continue
    f=l.split(' ')
    if f[1] not in ('0','1'): continue
    p=np.array(f[2:5],float); r=float(f[8]); st=min(1.5,max(0.1,0.03*r))
    near=ok&(np.linalg.norm(cen-p,axis=1)-rad<3*r)
    pd=np.abs(((p-T[:,0])*n).sum(1)); pd[~near]=1e9; k=int(np.argmin(pd))
    out.append((f[0],pd[k],pd[k]/st,S.pts[k][0],k))
out.sort(key=lambda o:o[2]); open(O,'w').write('\n'.join('%s %.4f %.3f %d %d'%o for o in out)+'\n')
for o in out[:45]: print('%-10s plane dist %.4f = %.3f steps (map %d tri %d)'%o)
print(sum(o[2]<1 for o in out),'lamps within 1 step of a plane;',sum(o[2]<0.6 for o in out),'within 0.6')
