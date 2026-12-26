# mktex.py: lmmap's "all texels" points from the r52-c .lmv: retail texel centres half a texel inside every edge (retail UVs, deduped per map),
# else the 4 lmcompare points of a tiny triangle; ours read bilinearly at the same barycentrics in our UVs. Saves texpts.npz.
import sys,pickle,math,numpy as np
sys.path.insert(0,'/home/user/work/we02/swarm/lampH/scripts'); from simlib import load_lmv
A,B,T=load_lmv('/home/user/pasm/bakes/we02multi02/r52-c/we02multi02.lmv')
TRI=[];MB=[];W=[];RET=[];IDX=[]
done=[set() for _ in A]
def bil(h,w,u,v):
    X=u*w-.5;Y=v*h-.5;x0=np.floor(X);y0=np.floor(Y);fx=X-x0;fy=Y-y0;ids=[];ws=[]
    for dy in (0,1):
        for dx in (0,1):
            ids.append((np.clip(y0+dy,0,h-1)*w+np.clip(x0+dx,0,w-1)).astype(np.int64)); ws.append((fx if dx else 1-fx)*(fy if dy else 1-fy))
    return np.stack(ids,1),np.stack(ws,1)
for i,(a,b,pos,ua,ub) in enumerate(T):
    h,w=A[a].shape[:2]; u=np.array(ua[0::2])*w; vv=np.array(ua[1::2])*h
    f2=(u[1]-u[0])*(vv[2]-vv[0])-(u[2]-u[0])*(vv[1]-vv[0])
    E=[math.hypot(u[(k+1)%3]-u[(k+2)%3],vv[(k+1)%3]-vv[(k+2)%3]) for k in range(3)]  # edge opposite vertex k
    pts=[]
    if abs(f2)>1e-12:
        xs=np.arange(max(0,math.floor(u.min())),min(w-1,math.ceil(u.max()))+1); ys=np.arange(max(0,math.floor(vv.min())),min(h-1,math.ceil(vv.max()))+1)
        X,Y=np.meshgrid(xs,ys); px=X+.5; py=Y+.5
        w0=((u[1]-px)*(vv[2]-py)-(u[2]-px)*(vv[1]-py))/f2; w1=((u[2]-px)*(vv[0]-py)-(u[0]-px)*(vv[2]-py))/f2; w2=1-w0-w1
        fA=abs(f2); ok=(w0*fA/max(E[0],1e-9)>=.5)&(w1*fA/max(E[1],1e-9)>=.5)&(w2*fA/max(E[2],1e-9)>=.5)
        for x,y,b0,b1,b2 in zip(X[ok],Y[ok],w0[ok],w1[ok],w2[ok]):
            k=y*w+x
            if k in done[a]: continue
            done[a].add(k); pts.append((b0,b1,b2,A[a][y,x]))
        added=ok.sum()
    else: added=0
    if added==0:
        for bw in [(1/3,1/3,1/3),(2/3,1/6,1/6),(1/6,2/3,1/6),(1/6,1/6,2/3)]:
            uu=sum(bw[k]*ua[2*k] for k in range(3)); v2=sum(bw[k]*ua[2*k+1] for k in range(3))
            ids,ws=bil(h,w,np.array([uu]),np.array([v2])); c=(A[a].reshape(-1,3)[ids[0]]*ws[0][:,None]).sum(0)
            pts.append((bw[0],bw[1],bw[2],np.round(c)))
    if not pts: continue
    P=np.array([p[:3] for p in pts]); R=np.array([p[3] for p in pts])
    hb,wb=B[b].shape[:2]; uo=P@np.array(ub[0::2]); vo=P@np.array(ub[1::2]); ids,ws=bil(hb,wb,uo,vo)
    TRI.append(np.full(len(P),i)); MB.append(np.full(len(P),b)); IDX.append(ids); W.append(ws); RET.append(R)
TRI=np.concatenate(TRI);MB=np.concatenate(MB);IDX=np.concatenate(IDX);W=np.concatenate(W);RET=np.concatenate(RET)
np.savez('/home/user/work/we02/swarm/lampN/texpts.npz',TRI=TRI,MB=MB,IDX=IDX,W=W,RET=RET)
ours=np.zeros_like(RET)
for m in range(16):
    s=MB==m; ours[s]=(B[m].reshape(-1,3)[IDX[s]]*W[s][:,:,None]).sum(1)
print(len(TRI),'points; all texels',np.sqrt(((ours-RET)**2).mean(0)).mean(), np.sqrt(((np.round(ours)-RET)**2).mean(0)).mean())
