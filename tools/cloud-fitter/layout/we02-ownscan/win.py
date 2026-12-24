# win.py <tri> [pad]: map window around a triangle: pasm R, sim(new) R post, retail R, owner (new order) per texel
import sys,pickle,numpy as np
sys.path.insert(0,'/home/user/work/we02/swarm/ownQ/s'); from own import Own
sys.path.insert(0,'/home/user/work/we02/swarm/lampH/scripts'); from simlib import LD
sys.path.insert(0,'/home/user/src/push/UNPASM-main/tools/cloud-fitter/tune'); from pipe import grow,blur
O=pickle.load(open('/home/user/work/we02/swarm/ownQ/ld/own56.pkl','rb'))
t=int(sys.argv[1]); pad=int(sys.argv[2]) if len(sys.argv)>2 else 2; ldf=sys.argv[3] if len(sys.argv)>3 else '/home/user/work/we02/swarm/ownQ/ld/r56new.ld'
b=O.T[t][1]; xs=[x for (_,x,y) in O.tcov[t]]; ys=[y for (_,x,y) in O.tcov[t]]
X0,X1,Y0,Y1=min(xs)-pad,max(xs)+pad,min(ys)-pad,max(ys)+pad
L=LD(ldf); R=L.raw(maps=[b])[b]; h=L.HAS[b]
r=np.clip(np.round(R+2.55),0,255).astype(np.int64); r[~h]=0; r[h&(r.sum(2)==0)]=[1,0,0]; S=np.maximum(blur(grow(r)),16)
# retail at this triangle: lmv A (retail) uses its own layout; show pasm B and sim S
for nm,img in (('pasm',O.B[b]),('sim ',S),('raw ',r)):
    print(nm)
    for y in range(Y0,Y1+1): print('%4d '%y+' '.join('%3d'%img[y,x,0] for x in range(X0,X1+1)))
print('owner (new order), . = none')
for y in range(Y0,Y1+1): print('%4d '%y+' '.join('%5s'%(O.owner((b,x,y),1) if O.cov.get((b,x,y)) else '.') for x in range(X0,X1+1)))
