import sys,pickle,numpy as np
sys.path.insert(0,'/home/user/work/we02/swarm/lampH/scripts'); from simlib import Scorer
S=Scorer('/home/user/pasm/bakes/we02multi02/r46-b/we02multi02.lmv')
pickle.dump(S,open('/home/user/work/we02/swarm/lampK/scorer_r46b.pkl','wb'))
A=S.A;B=S.B
print([a.shape for a in A]); print([b.shape for b in B])
sq=np.zeros(3);n=0
for a,b in zip(A,B):
    if a.shape==b.shape: sq+=((a-b)**2).reshape(-1,3).sum(0); n+=a.shape[0]*a.shape[1]
print('all texels', np.sqrt(sq/n).mean(), n)
allr=np.array([p[2] for p in S.pts]); pas=np.array(S.base)
print('by tri', np.sqrt(((pas-allr)**2).reshape(-1,3).mean(0)).mean())
