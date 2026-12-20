import pickle,numpy as np
from scipy.spatial import cKDTree
rows=pickle.load(open('rows33.pkl','rb'))
pts=np.load('pts.npy');E=np.load('E.npy');EU=np.load('EU.npy');N=np.load('N.npy');TI=np.load('TI.npy')
e2=(E**2).sum(1); tot=e2.sum()
tree=cKDTree(pts); R=30
loc=np.array([e2[l].sum() for l in tree.query_ball_point(pts,R)])
used=np.zeros(len(pts),bool); out=[]
order=np.argsort(-loc)
for i in order:
    if len(out)>=12: break
    if used[i]: continue
    l=np.array(tree.query_ball_point(pts[i],R)); l=l[~used[l]]
    if len(l)==0: continue
    c=(pts[l]*e2[l,None]).sum(0)/e2[l].sum()
    l=np.array(tree.query_ball_point(c,R)); l=l[~used[l]]
    used[l]=True
    tris=sorted(set(TI[l]))
    ns=N[l]; nm=(ns*e2[l,None]).sum(0); nm/=np.linalg.norm(nm)
    maps=sorted(set(rows[t]['b'] for t in tris))
    smal=sum(rows[t]['area']<1 for t in tris)
    out.append((e2[l].sum()/tot,c,len(tris),E[l].mean(0),EU[l].mean(0),np.sqrt((E[l]**2).mean(0)),nm,maps,smal,tris))
for k,(sh,c,nt,me,meu,rm,nm,maps,smal,tris) in enumerate(out):
    worst=sorted(tris,key=lambda t:-rows[t]['e'].sum())[:4]
    print('C%d share %.1f%% centre (%.1f,%.1f,%.1f) tris %d (<1 texel %d) maps %s mean ours-ret %s unc %s rms %s normal %s worst tris %s'%(k,100*sh,*c,nt,smal,maps,me.round(1),meu.round(1),rm.round(1),nm.round(2),worst))
print('top10 total %.1f%%'%(100*sum(o[0] for o in out[:10])))
pickle.dump(out,open('clusters.pkl','wb'))
