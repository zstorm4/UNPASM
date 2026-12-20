import pickle,numpy as np
rows=pickle.load(open('rows33.pkl','rb'))
lum=[]
for r in rows:
    if r['area']<4: continue
    S=r['S']; 
    # world vs texel between sample 1 and 2
    p1,p2=S[1]['p'],S[2]['p']
    import math
    ta=S[1]['ta'];tb=S[2]['ta']
lum=[]
from load13 import *
A,Bt,T=lmvload('/home/user/pasm/bakes/we06multi06/r33-c/we06multi06.lmv')
for a,b,pos,ua,ub in T:
    h,w=A[a].shape[:2]; P=np.array(pos[3:]).reshape(3,3); U=np.array(ua).reshape(3,2)*[w,h]
    for i in range(3):
        dw=np.linalg.norm(P[i]-P[(i+1)%3]); dt=np.linalg.norm(U[i]-U[(i+1)%3])
        if dt>3: lum.append(dw/dt)
print('lumel median %.2f p10 %.2f p90 %.2f'%tuple(np.percentile(lum,[50,10,90])))
E=np.load('E.npy'); EU=np.load('EU.npy')
O=[];R=[];Uu=[]
for r in rows:
    for s in r['S']: O.append(s['o']); R.append(s['r']); Uu.append(s['u'])
O=np.array(O);R=np.array(R);Uu=np.array(Uu); C=O-Uu
def sc(X): return np.sqrt((X**2).mean(0)).mean()
print('mean ours_unc-ret_dec',EU.mean(0).round(2),' mean ours_dec-ret_dec',E.mean(0).round(2),' mean C (ours dec-unc)',C.mean(0).round(2))
# bias by level
bins=np.arange(0,264,8); bias=np.zeros((len(bins),3))
for c in range(3):
    k=np.digitize(Uu[:,c],bins)-1
    for j in range(len(bins)):
        s=k==j
        if s.sum()>20: bias[j,c]=C[s,c].mean()
Bv=np.stack([bias[np.digitize(Uu[:,c],bins)-1,c] for c in range(3)],1)
EUd=EU+Bv; Cn=C-Bv
print('score: compressed %.3f  uncompressed %.3f  uncompressed debiased(+our mean DXT bias by level) %.3f  our DXT noise %.3f (debiased %.3f)'%(sc(E),sc(EU),sc(EUd),sc(C),sc(Cn)))
d2=(EUd**2).mean(0)-(Cn**2).mean(0)
print('est. true uncompressed difference (debiased minus retail-side noise): %.3f'%np.sqrt(np.maximum(d2,0)).mean())
# where uncompressed nearly equal, how big is compressed error
for t in (1,2,4,8):
    s=(np.abs(EUd)<t).all(1); print('points with |debiased unc diff|<%d in all ch: %.1f%%, their share of compressed sq err %.1f%%'%(t,100*s.mean(),100*(E[s]**2).sum()/(E**2).sum()))
# blocks: decompose texel-level compressed error per 4x4 block DC vs AC (score-point weighted)
