import numpy as np,pickle
from scipy.spatial import cKDTree
pts=np.load('pts.npy');E=np.load('E.npy');EU=np.load('EU.npy');N=np.load('N.npy');TI=np.load('TI.npy')
tree=cKDTree(pts)
def sm(X,sig):
    S=np.zeros_like(X)
    for i,l in enumerate(tree.query_ball_point(pts,3*sig)):
        l=np.array(l); d2=((pts[l]-pts[i])**2).sum(1); w=np.exp(-d2/(2*sig*sig))*((N[l]@N[i])>0.9)
        S[i]=(w[:,None]*X[l]).sum(0)/w.sum()
    return S
for s in (2,4):
    np.save('S%d.npy'%s,sm(E,8.8*s))
