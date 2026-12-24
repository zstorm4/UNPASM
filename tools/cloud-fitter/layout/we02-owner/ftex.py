# ftex.py delta.pkl...: lampN's "all texels" proxy (texpts.npz) on pasm r54-b's maps, map 1 changed by the deltas
import sys,pickle,numpy as np
sys.path.insert(0,'/mnt/project-files/lm-task-inputs'); import score
na,nb,T,I,tris=score.read('/home/user/pasm/bakes/we02multi02/r54-b/we02multi02.lmv')
B=[np.frombuffer(I[na+m],dtype=np.uint8).astype(float).reshape(T[na+m][1],T[na+m][0],3) for m in range(nb)]
for d in sys.argv[1:]:
    for (x,y),dv in pickle.load(open(d,'rb')).items(): B[1][y,x]=np.clip(B[1][y,x]+np.array(dv),0,255)
D=np.load('/home/user/work/we02/swarm/lampN/texpts.npz'); MB=D['MB']; IDX=D['IDX']; W=D['W']; RET=D['RET']
ours=np.zeros_like(RET,dtype=float)
for m in range(nb):
    s=MB==m; ours[s]=(B[m].reshape(-1,3)[IDX[s]]*W[s][:,:,None]).sum(1)
print('all texels proxy %.4f'%np.sqrt(((ours-RET)**2).mean(0)).mean())
