import sys,pickle,math,numpy as np; sys.path.insert(0,'/home/user/work/we02/swarm/ownQ/s'); import fc
S=pickle.load(open('/home/user/work/we02/swarm/ownQ/ld/single%s.pkl'%fc.R,'rb'))
PADS=np.array([(-31.5,-7.6,78.2),(-226.8,-2.4,-17.3)])
def nearpad(per):
    for i in per:
        c=np.array(fc.T[i][2][3:12]).reshape(3,3)
        for p in PADS:
            if np.linalg.norm(c-p,axis=1).min()<14 or np.linalg.norm(c.mean(0)-p)<14: return i
    return None
moves=[]; used=set(); cur=fc.forecast([]); base=cur['bytri']
import os
SKIP={7153}
S2=sorted(S,key=lambda x:x[0]+(x[1]-2.2927)*float(os.environ.get('FC_PXW','0')))
for d,px,a,b,n,g,nc,maps,per in S2[:int(os.environ.get('FC_TOP','70'))]:
    if b in SKIP: continue
    if a in used or b in used: continue
    r=fc.forecast(moves+[(a,b)])
    np_=nearpad(r['per'])
    if np_ is not None: print('skip near pad',a,b,np_); continue
    if (r['bytri']<cur['bytri']-0.0003 and r['proxy']<=cur['proxy']+0.0001) or (r['bytri']<=cur['bytri']+0.00002 and r['proxy']<cur['proxy']-0.0002):
        moves.append((a,b)); used|={a,b}; cur=r
        print('add %5d before %5d: by triangle %.4f proxy %.4f'%(b,a,r['bytri'],r['proxy']))
pickle.dump(moves,open('/home/user/work/we02/swarm/ownQ/ld/greedy%s.pkl'%fc.R,'wb'))
print('final',len(moves),cur['bytri'],cur['proxy'])
