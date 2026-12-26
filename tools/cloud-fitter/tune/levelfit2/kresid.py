# kresid.py <cand.ld>: where the remaining by-triangle error sits (predicted state), clustered by 8-unit cells, with mean sign and the
# lamps that light the cell most (base sim) - evidence for a missing or a wrong lamp
import sys,pickle,numpy as np
sys.path.insert(0,'/home/user/work/we02/swarm/lampK/scripts'); from jlib import *
C=Ctx(); B=LD(J+'runs/base.ld'); N=LD(sys.argv[1]); R=measures(C,B,N,verbose=False); nm=names(sys.argv[1])
BWm=np.array([(1/3,1/3,1/3),(2/3,1/6,1/6),(1/6,2/3,1/6),(1/6,1/6,2/3)])
cen=np.array([np.array(t[2][3:12]).reshape(3,3).mean(0) for t in C.S.T])
e=(R['new']-C.allr)  # (tri,4,3) pred - retail
sq=(e**2).sum((1,2)); sg=e.mean((1,2)); cell=np.floor(cen/8).astype(int)
keys,inv=np.unique(cell,axis=0,return_inverse=True); inv=inv.ravel()
tot=np.bincount(inv,weights=sq); sgn=np.bincount(inv,weights=sg)/np.bincount(inv); cnt=np.bincount(inv)
mb=C.mb; print('total sq',sq.sum())
for k in np.argsort(-tot)[:15]:
    tr=np.flatnonzero(inv==k); maps=np.bincount(mb[tr]).argmax()
    # lamps lighting these tris' texels
    tex={(C.S.pts[t][0],y,x) for t in tr for tp in C.S.pts[t][1] for y,x,w in tp}
    m=np.array([(int(a),int(b),int(c)) in tex for a,b,c in N.E[:,:3]]); s=np.bincount(N.E[m,3].astype(int),weights=N.E[m,4:7].sum(1),minlength=len(nm))
    top=[(nm[j],round(s[j]/len(tex)/3,1)) for j in np.argsort(-s)[:4]]
    print('cell %s share %.1f%% tris %d map %d mean(pred-retail) %+.1f lamps %s'%(keys[k]*8,100*tot[k]/sq.sum(),cnt[k],maps,sgn[k],top))
