# mkvr.py: map vrcolors rows (grader's vertex-lit measure, r52-c) to vertex samples: within 0.02 by position, the sample whose pasm r52-c colour is closest to the row's
import numpy as np,csv
from scipy.spatial import cKDTree
vp=np.load('/home/user/work/we02/swarm/lampH/vpos.npy')
r=list(csv.DictReader(open('/home/user/work/grade4/out/vr_we02multi02_r52-c.csv')))
P=np.array([[float(x[c]) for c in 'xyz'] for x in r]); a=np.array([[int(x['a'+c]) for c in 'RGB'] for x in r]); b=np.array([[int(x['b'+c]) for c in 'RGB'] for x in r])
vpas=np.array([[float(x) for x in row[6:9]] for row in list(csv.reader(open('/home/user/work/we02/swarm/lampN/vpasm52.csv')))[1:]])
t=cKDTree(vp); cnt=t.query_ball_point(P,0.025); m=np.full(len(P),-1); err=np.full(len(P),np.nan)
for k,c in enumerate(cnt):
    if c:
        e=[np.abs(vpas[j]-b[k]).sum() for j in c]; j=int(np.argmin(e)); m[k]=c[j]; err[k]=e[j]
ok=m>=0
print('matched',ok.sum(),'of',len(P),'; |b - pasm sample| sum-rgb: median %.1f, 90%% %.1f, max %.1f'%tuple(np.percentile(err[ok],[50,90,100])))
print('measure', np.abs(a-b).mean(), 'matched part', np.abs(a-b)[ok].sum()/len(P)/1)
np.savez('/home/user/work/we02/swarm/lampN/vrmap.npz',m=m,a=a,b=b)
