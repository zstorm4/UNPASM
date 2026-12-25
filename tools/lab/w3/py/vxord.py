# vxord.py <gate tag> <world> <mesh number> : where a volume mesh's vertex buffers hold the same vertices as retail's in another order: index, place, retail's | ours
import sys,struct; sys.path.insert(0,'D:/unpasm-source/Output/meshwork/a3w/work'); import wm
t,w,n=sys.argv[1:4]; G='D:/unpasm-source/Output/meshwork/wld/'; f='/%s_v%03d.ape'%(w,int(n)); A,B=wm.load(G+'vol_ret'+f),wm.load(G+'vol_'+t+f)
for k,(x,y) in enumerate(zip(A.vbs,B.vbs)):
	r=lambda m,v:[m.a[v['o']+v['st']*i:v['o']+v['st']*(i+1)] for i in range(v['n'])]
	X,Y=r(A,x),r(B,y); D=[i for i in range(min(len(X),len(Y))) if X[i]!=Y[i]]; print('buffer',k,'differ at',len(D),'of',len(X))
	for i in D[:20]: print('  ',i,*[[round(q,3) for q in struct.unpack('<3f',v[:12])] for v in (X[i],Y[i])],sep=' | ')
