# kdist.py: each lamp's distance to the nearest lightmapped triangle (scorer's triangles), in units and in move steps -> lampdist.txt
import sys,pickle,numpy as np
sys.path.insert(0,'/home/user/work/we02/swarm/lampK/scripts'); from jlib import *
S=pickle.load(open(J+'scorer_r46b.pkl','rb'))
T=np.array([np.array(t[2][3:12]).reshape(3,3) for t in S.T])
def ptri(p,T):
    a,b,c=T[:,0],T[:,1],T[:,2]; ab=b-a; ac=c-a; ap=p-a
    # project to plane then clamp via barycentric fallback to edges
    n=np.cross(ab,ac); nn=np.linalg.norm(n,axis=1); ok=nn>1e-12; n=n/np.maximum(nn,1e-12)[:,None]
    d=(ap*n).sum(1); q=p-d[:,None]*n
    v0=ab;v1=ac;v2=q-a; d00=(v0*v0).sum(1);d01=(v0*v1).sum(1);d11=(v1*v1).sum(1);d20=(v2*v0).sum(1);d21=(v2*v1).sum(1)
    den=d00*d11-d01*d01; den=np.where(np.abs(den)<1e-12,1e-12,den); v=(d11*d20-d01*d21)/den; w=(d00*d21-d01*d20)/den; u=1-v-w
    inside=(u>=0)&(v>=0)&(w>=0)&ok
    def seg(p,x,y):
        e=y-x; t=np.clip(((p-x)*e).sum(1)/np.maximum((e*e).sum(1),1e-12),0,1); return np.linalg.norm(p-(x+t[:,None]*e),axis=1)
    de=np.minimum(np.minimum(seg(p,a,b),seg(p,b,c)),seg(p,c,a))
    return np.where(inside,np.abs(d),de)
out=[]
for l in open('/home/user/src/data/Worlds/we02multi02.txt').read().split('\n')[1:]:
    if not l.strip() or l.startswith('#'): continue
    f=l.split(' ')
    if f[1] not in ('0','1'): continue
    p=np.array(f[2:5],float); r=float(f[8]); st=min(1.5,max(0.1,0.03*r)); d=ptri(p,T); k=int(np.argmin(d))
    out.append((f[0],d[k],d[k]/st,S.pts[k][0]))
out.sort(key=lambda o:o[2])
open(J+'lampdist.txt','w').write('\n'.join('%s %.4f %.3f %d'%o for o in out)+'\n')
for o in out[:40]: print('%-10s dist %.4f = %.3f steps (map %d)'%o)
