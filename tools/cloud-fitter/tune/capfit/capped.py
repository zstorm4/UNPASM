import pickle,numpy as np
from PIL import Image
BK='/home/user/pasm/bakes/we06multi06/r33-c/'
TG=[np.array(Image.open(BK+'tga/%s6multi06.tga'%n).convert('RGB')).astype(float) for n in ('001','002','003','004')]
rows=pickle.load(open('rows33.pkl','rb')); E=np.load('E.npy'); e2=(E**2).sum(1); tot=e2.sum()
for thr in (250,230,200):
    flag=[]
    for r in rows:
        for s in r['S']:
            flag.append(any(TG[r['b']][y,x].max()>=thr for y,x,w in s['tb'] if w>0.01))
    flag=np.array(flag); print('points touching texels with max ch >= %d: %.1f%% of points, %.1f%% of error, mean err ours-ret %s'%(thr,100*flag.mean(),100*e2[flag].sum()/tot,E[flag].mean(0).round(2)))
# brightness bins of retail value
R=np.array([s['r'] for r in rows for s in r['S']])
mx=R.max(1)
for lo,hi in ((0,32),(32,64),(64,128),(128,192),(192,256)):
    s=(mx>=lo)&(mx<hi); print('retail max %3d-%3d: points %.1f%% error %.1f%% rms %s mean %s'%(lo,hi,100*s.mean(),100*e2[s].sum()/tot,np.sqrt((E[s]**2).mean(0)).round(1),E[s].mean(0).round(2)))
