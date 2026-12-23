# jdiag.py <mats> <sol> <cand.ld> [N|lamps]: linear vs simulated change per point, by map, and the worst disagreements
import sys,pickle,numpy as np
sys.path.insert(0,'/home/user/work/we02/swarm/lampK/scripts'); from jlib import *
Z=pickle.load(open(sys.argv[1],'rb')); S=pickle.load(open(sys.argv[2],'rb')); x=S['x'].copy()
if len(sys.argv)>4:
    a=sys.argv[4]; sel=set(S['rank'][:int(a)]) if a.isdigit() else set(a.split(','))
    x=np.array([v if l[0] in sel else 0 for v,l in zip(x,S['labels'])])
C=Ctx(); R=measures(C,LD('/home/user/work/we02/swarm/lampK/runs/base.ld'),LD(sys.argv[3]),verbose=False)
lin=np.stack([Z['A_tri'][c]@x for c in range(3)],1).reshape(-1,4,3); act=R['new']-C.pas
mb=C.mb
for m in range(16):
    k=mb==m; e0=((C.allr-C.pas)[k]**2).mean(); el=((C.allr-C.pas-lin)[k]**2).mean(); ea=((C.allr-R['new'])[k]**2).mean()
    print('map %2d mse base %.2f lin %.2f sim %.2f | lin-sim rms %.2f'%(m,e0,el,ea,np.sqrt(((lin-act)[k]**2).mean())))
d=np.abs(lin-act).reshape(len(mb),-1).max(1); o=np.argsort(-d)[:25]
for i in o: print(' tri %5d map %2d retail %s pasm %s lin %s sim %s'%(i,mb[i],C.allr[i].mean(0).round(),C.pas[i].mean(0).round(),(C.pas[i]+lin[i]).mean(0).round(),R['new'][i].mean(0).round()))
