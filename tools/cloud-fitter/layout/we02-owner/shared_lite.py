import pickle, math, numpy as np, sys
sys.argv_save=sys.argv
out,info=pickle.load(open('/home/user/work/we02/swarm/map1P/s/shared.pkl','rb'))
import importlib.util
src=open('/home/user/work/we02/swarm/map1P/s/shared.py').read()
# reuse lights/direct/val from shared.py without rerunning its main loop
ns={}; exec(src.split('cov=collections.defaultdict')[0].replace("na,nb,T,I,tris=score.read","na,nb,T,I,tris=score.read"),ns)
lights=ns['lights']; direct=ns['direct']
def val(i,x,y):
    P,N,u,v,A=info[i]; px,py=x+.5,y+.5
    w1=((px-u[0])*(v[2]-v[0])-(u[2]-u[0])*(py-v[0]))/A; w2=((u[1]-u[0])*(py-v[0])-(px-u[0])*(v[1]-v[0]))/A; w0=1-w1-w2
    p=np.array([w0*P[0][k]+w1*P[1][k]+w2*P[2][k] for k in range(3)])
    s=min(1,max(0,w1)); t=min(1,max(0,w2)); r=min(1,max(0,1-s-t))
    n=np.array([r*N[0][k]+s*N[1][k]+t*N[2][k] for k in range(3)]); n/=np.linalg.norm(n)
    return direct(p,n)
def cov_of(i):
    P,N,u,v,A=info[i]; S=set()
    for y in range(math.floor(min(v)),math.floor(max(v))+1):
        xmin,xmax=1e9,-1e9
        for k in range(3):
            ax,ay,bx,by=u[k],v[k],u[(k+1)%3],v[(k+1)%3]
            if y<=ay<=y+1: xmin=min(xmin,ax); xmax=max(xmax,ax)
            for yc in (y,y+1):
                if (ay-yc)*(by-yc)<0: xc=ax+(bx-ax)*(yc-ay)/(by-ay); xmin=min(xmin,xc); xmax=max(xmax,xc)
        if xmin>xmax: continue
        for x in range(math.floor(xmin),math.floor(xmax)+1): S.add((x,y))
    return S
