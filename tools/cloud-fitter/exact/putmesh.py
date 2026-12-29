# putmesh.py <scene in> <mesh name> <local triangles: 9 numbers a line> <scene out>: a placed mesh with another shape, any number of triangles, in its own place in pasm's order
import sys,struct,os,shutil
import numpy as np
a=sys.argv[1:]; d=open(a[0],'rb').read(); nT,nCut,nC=struct.unpack_from('<3i',d,0); o=12+60*nC
dt=np.dtype([('p','<f4',9),('n','<f4',9),('e','<i4',3),('vol','<i4'),('chart','<i4'),('ray','<i4'),('thru','<f4'),('obj','<i4')]); T=np.frombuffer(d,dt,nT,o)
S=np.loadtxt(a[2]).reshape(-1,3,3); n=len(S); parts=[]; at=0; objs=[l.split() for l in open(a[0]+'.objs')]; mv=np.zeros(nT+1,'i8')
FN=np.cross(S[:,1]-S[:,0],S[:,2]-S[:,0]); FN/=np.linalg.norm(FN,axis=1)[:,None]
pl=[]
for v,m,q in objs:
    if m!=a[1].lower(): continue
    k=np.where(T['vol']==int(v))[0]; assert len(k) and k[-1]-k[0]==len(k)-1; pl.append((k[0],k[-1]+1,int(v),np.array([float(x) for x in q.split(',')])))
for b,e,v,q in sorted(pl,key=lambda z:z[0]):
    M=q[3:].reshape(3,3); parts.append(T[at:b]); N=np.zeros(n,dt); N['p']=(S.reshape(-1,3)@M+q[:3]).reshape(-1,9); N['n']=np.repeat((FN@M)/np.linalg.norm(M[0]),3,axis=0).reshape(-1,9); N['e']=-1; N['vol']=v; N['chart']=-1; N['ray']=1; N['obj']=1; parts.append(N); at=e; mv[e:]+=n-(e-b)
parts.append(T[at:]); R=np.concatenate(parts).copy(); E=R['e']; g=E>=0; E[g]+=mv[E[g]].astype('i4'); R['e']=E
open(a[3],'wb').write(struct.pack('<3i',len(R),nCut,nC)+d[12:o]+R.tobytes()); shutil.copy(a[0]+'.objs',a[3]+'.objs'); print(len(pl),'placements of',n,'triangles,',len(R),'in all')
