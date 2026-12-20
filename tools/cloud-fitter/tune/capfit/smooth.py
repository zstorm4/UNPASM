import sys,pickle,numpy as np
from scipy.spatial import cKDTree
rows=pickle.load(open('rows33.pkl','rb'))
# lumel per tri
lum=[]
for r in rows:
    P=r['P']; S=r['S']
    # use texel coords from taps? recompute from points: world dist between sample 1 and 2 vs texel dist
    lum.append(None)
pts=[];E=[];EU=[];N=[];TI=[];D=[]
for r in rows:
    for s in r['S']:
        pts.append(s['p']); E.append(s['o']-s['r']); EU.append(s['u']-s['r']); N.append(r['n']/np.linalg.norm(r['n'])); TI.append(r['ti'])
pts=np.array(pts); E=np.array(E); EU=np.array(EU); N=np.array(N); TI=np.array(TI)
tot=(E**2).sum(); totu=(EU**2).sum()
print('points',len(pts),'tot',tot)
tree=cKDTree(pts)
LUM=8.8
for name,X,T0 in (('compressed',E,tot),('uncompressed',EU,totu)):
  for sig_t in (1,2,4,8):
    sig=sig_t*LUM
    S=np.zeros_like(X)
    nb=tree.query_ball_point(pts,3*sig)
    for i,l in enumerate(nb):
        l=np.array(l); d2=((pts[l]-pts[i])**2).sum(1); w=np.exp(-d2/(2*sig*sig))*((N[l]@N[i])>0.9)
        S[i]=(w[:,None]*X[l]).sum(0)/w.sum()
    res=((X-S)**2).sum()
    print('%s sigma %d texels (%.0f units): smooth part reaches %.1f%%, residual %.1f%%  -> score if smooth removed %.3f'%(name,sig_t,sig,100*(1-res/T0),100*res/T0,np.sqrt(((X-S)**2).sum(0)/len(X)).mean()))
np.save('pts.npy',pts); np.save('E.npy',E); np.save('EU.npy',EU); np.save('N.npy',N); np.save('TI.npy',TI)
