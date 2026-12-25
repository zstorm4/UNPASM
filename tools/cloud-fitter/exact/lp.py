import sys,numpy as np
from scipy.optimize import linprog
from scipy.sparse import lil_matrix,hstack,identity,vstack
# lp.py <dump> <params> <in lights> <out lights> <largest step> [margin]: smallest sum of colour misses within a step, by linear programming
from link import *
f=open(sys.argv[1]); names=f.readline().split(); pr=sys.argv[2]; TB={}
import os
if os.path.exists(os.environ.get('TOLF','')):
    for t in open(os.environ['TOLF']): _a,_l,_h=t.split(); _o=TB.get(_a,(-9,9)); TB[_a]=(max(_o[0],float(_l)),min(_o[1],float(_h)))
rows=[l.split() for l in f]+([w for w in (l.split() for l in open(sys.argv[8])) if w[0][1:] in TB] if len(sys.argv)>8 else []); n=len(names)*len(pr); m=len(rows); mx=float(sys.argv[5]); mg=float(sys.argv[6]) if len(sys.argv)>6 else .004
J=lil_matrix((m,n)); r=np.zeros(m)
for i,w in enumerate(rows):
    r[i]=float(w[1])
    for t in w[2:]: a,b=t.split(':'); J[i,int(a)]=float(b)
J=J.tocsr(); print(m,'colours,',n,'numbers; now missing by',np.maximum(abs(r)-.5,0).sum(),'in',(abs(r)>.5).sum())
I=identity(m); tx=np.array([w[0][0]=='T' for w in rows]); hu=np.array([TB[w[0][1:]][1] if w[0][0]=='T' else .5-mg for w in rows]); hd=np.array([-TB[w[0][1:]][0] if w[0][0]=='T' else .5-mg for w in rows])
# x = p - q
A=vstack([hstack([J,-J,-I]),hstack([-J,J,-I])]).tocsr(); b=np.r_[r+hu,-r+hd]
BX={}
if len(sys.argv)>7:
    for t in open(sys.argv[7]): _a,_b=t.split(); BX[_a]=float(_b)
if len(sys.argv)>9:
    CU=[l.split() for l in open(sys.argv[9])]; CU=[w for w in CU if w[0] in names]
    if CU:
        Q=lil_matrix((len(CU),n))
        for i,w in enumerate(CU):
            for j in range(3): Q[i,names.index(w[0])*len(pr)+j]=float(w[1+j])
        A=vstack([A,hstack([Q,-Q,lil_matrix((len(CU),m))])]).tocsr(); b=np.r_[b,np.array([float(w[4]) for w in CU])]
c=np.r_[np.full(2*n,.02),np.where(tx,3,1)]; bd=[(0,mx*BX.get(names[k//len(pr)],1)*(.2 if pr[k%len(pr)]=='i' else 1)) for k in range(n)]*2+[(0,None)]*m
R=linprog(c,A_ub=A,b_ub=b,bounds=bd,method='highs'); x=R.x[:n]-R.x[n:2*n]; q=r-J@x
print(R.message[:140],'left',R.x[2*n:].sum(),'in',((abs(q)>.5)&~tx).sum(), 'texels moved', np.abs(q[tx]).max() if tx.any() else 0,'largest move',abs(x).max())
for i in np.argsort(-abs(q))[:12]:
    if abs(q[i])>.5: print(rows[i][0],round(q[i],3))
L=load(sys.argv[3])
for k,nm in enumerate(names):
    for l in L:
        if l['name']==nm:
            for j,p in enumerate(pr):
                d=x[k*len(pr)+j]
                if p=='i': l['i']+=d
                else: l['pos']['xyz'.index(p)]+=d
save(sys.argv[4],L)

if os.environ.get('DUAL'):
    w=-R.ineqlin.marginals; o=np.argsort(-w)[:140]
    for i in o:
        if w[i]<(.05 if i<2*m else .0005): continue
        if i<2*m: print('DUAL %.2f row %s %s r %.3f'%(w[i],rows[i%m][0],'+' if i<m else '-',r[i%m]))
        else:
            c_=CU[i-2*m]; g=np.linalg.norm([float(z) for z in c_[1:4]]); print('DUAL %.2f cut %s at %.4f dir %s'%(w[i],c_[0],1/g,[round(float(z)/g,2) for z in c_[1:4]]), i-2*m)

if os.environ.get('BIND') and len(sys.argv)>9 and CU:
    X=np.r_[R.x]; g=b[2*m:]-A.tocsr()[2*m:]@X
    for i,w in enumerate(CU):
        if g[i]<1e-7: print('BIND',' '.join(w))
