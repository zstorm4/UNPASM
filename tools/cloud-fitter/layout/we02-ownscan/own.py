# own.py: lmv triangles <-> the sim's visit orders (-orderdump), each map's rasterized coverage (pasm's conservative rows),
# and the first toucher of every shared texel under each order. import: O=Own(bake, [orderdump files])
import sys,math,numpy as np,collections
sys.path.insert(0,'/home/user/work/we02/swarm/lampH/scripts'); from simlib import load_lmv
def key(c): return tuple(sorted(tuple(round(c[3*k+j]*100) for j in range(3)) for k in range(3)))
class Own:
    def __init__(s,bake,ods):
        s.A,s.B,s.T=load_lmv('/home/user/pasm/bakes/we02multi02/%s/we02multi02.lmv'%bake)
        s.pos=[]; s.rank=[]
        for od in ods:
            byk=collections.defaultdict(list)
            for l in open(od):
                i,tex,r,c=l.rstrip('\n').split('\t'); c=[float(x) for x in c.split(',')]; byk[key(c)].append((int(i),int(r)))
            P={};R={}
            for t,(a,b,g,ua,ub) in enumerate(s.T):
                L=byk.get(key(g[3:12]))
                if L: P[t],R[t]=L.pop(0)
            s.pos.append(P); s.rank.append(R)
        s.cov=collections.defaultdict(list); s.tcov={}
        for t,(a,b,g,ua,ub) in enumerate(s.T):
            h,w=s.B[b].shape[:2]; u=[ub[0]*w,ub[2]*w,ub[4]*w]; v=[ub[1]*h,ub[3]*h,ub[5]*h]
            A=(u[1]-u[0])*(v[2]-v[0])-(u[2]-u[0])*(v[1]-v[0])
            if abs(A)<1e-9: s.tcov[t]=[]; continue
            out=[]
            for y in range(max(0,math.floor(min(v))),min(h-1,math.floor(max(v)))+1):
                xmin,xmax=1e9,-1e9
                for k in range(3):
                    ax,ay,bx,by=u[k],v[k],u[(k+1)%3],v[(k+1)%3]
                    if y<=ay<=y+1: xmin=min(xmin,ax); xmax=max(xmax,ax)
                    for yc in (y,y+1):
                        if (ay-yc)*(by-yc)<0: xc=ax+(bx-ax)*(yc-ay)/(by-ay); xmin=min(xmin,xc); xmax=max(xmax,xc)
                if xmin>xmax: continue
                for x in range(max(0,math.floor(xmin)),min(w-1,math.floor(xmax))+1): out.append((b,x,y)); s.cov[(b,x,y)].append(t)
            s.tcov[t]=out
    def owner(s,xy,k):
        L=[t for t in s.cov[xy] if t in s.pos[k]]
        return min(L,key=lambda t:s.pos[k][t]) if L else None
