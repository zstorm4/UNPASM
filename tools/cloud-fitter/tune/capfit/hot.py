import pickle,numpy as np
from scipy.spatial import cKDTree
rows=pickle.load(open('rows33.pkl','rb')); E=np.load('E.npy'); EU=np.load('EU.npy'); pts=np.load('pts.npy'); TI=np.load('TI.npy'); e2=(E**2).sum(1); tot=e2.sum()
R=np.array([s['r'] for r in rows for s in r['S']]); O=np.array([s['o'] for r in rows for s in r['S']]); U=np.array([s['u'] for r in rows for s in r['S']])
tex=[(rows[t]['b'],)+max(s['tb'],key=lambda q:q[2])[:2] for t in range(len(rows)) for s in rows[t]['S']]
hot=np.where(R.max(1)>=150)[0]
print('hot points',len(hot),'error share %.1f%%'%(100*e2[hot].sum()/tot))
tree=cKDTree(pts[hot]); used=np.zeros(len(hot),bool); cl=[]
for i in np.argsort(-e2[hot]):
    if used[i]: continue
    l=np.array(tree.query_ball_point(pts[hot][i],15)); l=l[~used[l]]; used[l]=True
    g=hot[l]; cl.append((e2[g].sum()/tot,g))
cl.sort(key=lambda c:-c[0])
for sh,g in cl[:10]:
    c=pts[g].mean(0); tx=sorted(set(tex[i] for i in g))[:4]
    print('share %.2f%% at (%.0f,%.0f,%.0f) pts %d ret %s ours %s unc %s texels %s'%(100*sh,*c,len(g),R[g].mean(0).round(0),O[g].mean(0).round(0),U[g].mean(0).round(0),tx))
