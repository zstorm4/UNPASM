import pickle,numpy as np
from load13 import *
from PIL import Image
BK='/home/user/pasm/bakes/we06multi06/r33-c/'
A,Bt,T=lmvload(BK+'we06multi06.lmv')
U=[np.array(Image.open(BK+'tga/%s6multi06.tga'%n).convert('RGB')).astype(float) for n in ('001','002','003','004')]
rows=pickle.load(open('rows33.pkl','rb'))
def parts(D):
    out=[]
    for m in range(4):
        h,w,_=D[m].shape; bm=D[m].reshape(h//4,4,w//4,4,3).mean((1,3)); dc=np.repeat(np.repeat(bm,4,0),4,1)
        out.append((dc,D[m]-dc))
    return out
for lab,D in (('compressed',[Bt[i]-A[i] for i in range(4)]),('uncompressed',[U[i]-A[i] for i in range(4)])):
    P=parts(D); edc=0;eac=0;et=0
    for r in rows:
        for s in r['S']:
            m=r['b']; tb=s['tb']
            dc=sum(w*P[m][0][y,x] for y,x,w in tb); ac=sum(w*P[m][1][y,x] for y,x,w in tb)
            edc+=(dc**2).sum(); eac+=(ac**2).sum(); et+=((dc+ac)**2).sum()
    print('%s: block-mean (4x4 DC) part %.1f%%, within-block part %.1f%% (of total %.0f; cross %.1f%%)'%(lab,100*edc/et,100*eac/et,et,100*(et-edc-eac)/et))
# texel usage weight concentration
W=[np.zeros(a.shape[:2]) for a in A]
for r in rows:
    for s in r['S']:
        for y,x,w in s['tb']: W[r['b']][y,x]+=w
allw=np.concatenate([w.ravel() for w in W]); allw=allw[allw>0]; allw.sort()
print('texels used by score points',len(allw),' top 10%% of texels carry %.1f%% of point weight'%(100*allw[-len(allw)//10:].sum()/allw.sum()))
