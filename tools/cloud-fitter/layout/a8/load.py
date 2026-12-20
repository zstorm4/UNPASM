import sys,math,numpy as np,collections
src=open('/mnt/project-files/light-fitter-cloud/pasm-setup/lmv_score.py').read().split('\nfor p in sys.argv')[0]
ns={};exec(src,ns)
B=ns['B']
def arr(T):
    w,h,px=T; return np.frombuffer(px,np.uint8).reshape(h,w,3).astype(float)
def taps(shape,u,v):
    h,w=shape[:2]; X=u*w-.5; Y=v*h-.5; x0=math.floor(X); y0=math.floor(Y); fx=X-x0; fy=Y-y0; out=[]
    for dy in (0,1):
        for dx in (0,1):
            XX=min(max(x0+dx,0),w-1); YY=min(max(y0+dy,0),h-1); out.append((YY,XX,(fx if dx else 1-fx)*(fy if dy else 1-fy)))
    return out
def samp(M,tp): return sum(w*M[y,x] for y,x,w in tp)
def load(p):
    A,Bt,T=ns['load'](p)
    return [arr(t) for t in A],[arr(t) for t in Bt],T
def points(T):
    P=[]
    for ti,(a,b,pos,ua,ub) in enumerate(T):
        for w in B:
            u1=sum(w[k]*ua[2*k] for k in range(3)); v1=sum(w[k]*ua[2*k+1] for k in range(3))
            u2=sum(w[k]*ub[2*k] for k in range(3)); v2=sum(w[k]*ub[2*k+1] for k in range(3))
            P.append((ti,a,b,u1,v1,u2,v2))
    return P
