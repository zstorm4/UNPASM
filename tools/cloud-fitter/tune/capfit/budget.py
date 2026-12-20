import sys,math,numpy as np,pickle
sys.path.insert(0,'.')
from load13 import *
from PIL import Image
BK='/home/user/pasm/bakes/we06multi06/r33-c/'
A,Bt,T=lmvload(BK+'we06multi06.lmv')
U=[np.array(Image.open(BK+'tga/%s6multi06.tga'%n).convert('RGB')).astype(float) for n in ('001','002','003','004')]
for i in range(4): print('map',i,'TGA vs dec rms %.3f'%np.sqrt(((U[i]-Bt[i])**2).mean()))
rows=[]
for ti,(a,b,pos,ua,ub) in enumerate(T):
    P=np.array(pos[3:]).reshape(3,3); nrm=-np.array(pos[:3])
    h,w=A[a].shape[:2]
    pa=np.array(ua).reshape(3,2)*[w,h]; pb=np.array(ub).reshape(3,2)*[w,h]
    d1=pa[1]-pa[0];d2=pa[2]-pa[0];area=abs(d1[0]*d2[1]-d1[1]*d2[0])/2
    # min width in texels: 2*area / longest edge
    L=max(np.linalg.norm(pa[i]-pa[(i+1)%3]) for i in range(3)); width=2*area/max(L,1e-9)
    off=np.abs(pa-pb).max()
    S=[]
    for wt in B:
        u1,v1=(np.array(wt)@np.array(ua).reshape(3,2)); u2,v2=(np.array(wt)@np.array(ub).reshape(3,2))
        ta=taps(A[a].shape,u1,v1); tb=taps(Bt[b].shape,u2,v2)
        r=samp(A[a],ta); o=samp(Bt[b],tb); un=samp(U[b],tb)
        S.append(dict(r=r,o=o,u=un,p=np.array(wt)@P,ta=ta,tb=tb))
    e=sum((s['o']-s['r'])**2 for s in S); eu=sum((s['u']-s['r'])**2 for s in S); ec=sum((s['o']-s['u'])**2 for s in S)
    rows.append(dict(ti=ti,a=a,b=b,area=area,width=width,off=off,e=e,eu=eu,ec=ec,S=S,n=nrm,c=P.mean(0),P=P))
pickle.dump(rows,open('rows33.pkl','wb'))
N=len(rows)*4
E=np.array([r['e'] for r in rows]); EU=np.array([r['eu'] for r in rows]); EC=np.array([r['ec'] for r in rows])
tot=E.sum()
print('score %.4f  uncompressed-vs-retail %.4f  ours dec vs ours tga %.4f'%(np.sqrt(E.sum(0)/N).mean(),np.sqrt(EU.sum(0)/N).mean(),np.sqrt(EC.sum(0)/N).mean()))
m=np.array([r['a'] for r in rows]); ar=np.array([r['area'] for r in rows]); wd=np.array([r['width'] for r in rows]); off=np.array([r['off'] for r in rows])
for k in range(4): print('map',k,'tris',(m==k).sum(),'share %.1f%%'%(100*E[m==k].sum()/tot),'unc share %.1f%%'%(100*EU[m==k].sum()/EU.sum()))
print('off place (>0.5 texel):',(off>0.5).sum(),'share %.2f%%'%(100*E[off>0.5].sum()/tot))
bins=[0,0.25,0.5,1,2,4,8,16,64,1e9]
for lo,hi in zip(bins,bins[1:]):
    s=(ar>=lo)&(ar<hi); print('area %g-%g texels: tris %d share %.1f%% unc %.1f%% mean e/tri %.0f'%(lo,hi,s.sum(),100*E[s].sum()/tot,100*EU[s].sum()/EU.sum(),E[s].sum()/max(s.sum(),1)))
for lo,hi in zip([0,0.5,1,2,4,1e9][:-1],[0.5,1,2,4,1e9]):
    s=(wd>=lo)&(wd<hi); print('width %g-%g: tris %d share %.1f%%'%(lo,hi,s.sum(),100*E[s].sum()/tot))
