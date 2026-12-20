import pickle,numpy as np
from capsim import *
rows=pickle.load(open('rows33.pkl','rb')); E=np.load('E.npy'); e2=(E**2).sum(1); tot=e2.sum()
sh=[np.zeros((h,w)) for h,w in SIZES]; rt=[np.maximum(raw[m].sum(2),1) for m in range(4)]
for nm in ('lmfit001','lmfit002'):
    for m,v,u,x in per[nm]: sh[m][v,u]+=x.sum()
fr=[sh[m]/rt[m] for m in range(4)]
f=np.array([sum(w*fr[r['b']][y,x] for y,x,w in s['tb']) for r in rows for s in r['S']])
for t in (0.2,0.5,0.8):
    s=f>t; print('points where fitted suns give >%.0f%% of raw light: %.1f%% of points, %.1f%% of error, mean err %s rms %s'%(100*t,100*s.mean(),100*e2[s].sum()/tot,E[s].mean(0).round(2),np.sqrt((E[s]**2).mean(0)).round(2)))
np.save('sunfrac.npy',f)
