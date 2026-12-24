# shared.py: map-1 texels that two or more triangles rasterize (pasm owner = first in source order); the no-shadow direct light
# under each, and which one retail's and pasm's final texels look like. Writes s/shared.pkl
import sys, math, pickle, collections, numpy as np
sys.path.insert(0,'/mnt/project-files/lm-task-inputs'); import score
D='/home/user/work/we02/swarm/map1P/s/'
na,nb,T,I,tris=score.read('/home/user/pasm/bakes/we02multi02/r54-b/we02multi02.lmv')
M=int(sys.argv[1]); w,h=T[M]; RET=np.frombuffer(I[M],np.uint8).reshape(h,w,3).astype(float); OUR=np.frombuffer(I[na+M],np.uint8).reshape(h,w,3).astype(float)
# vertex normals from normdump (vol 1, lightmapped), by corner set
key=lambda P:tuple(sorted(tuple(round(c*4)/4 for c in p) for p in P))
L=[l.rstrip('\n').split('\t') for l in open(D+'ndall.txt')]; L=[l for l in L if l[0]==str(M) and l[3]=='L']
NM={}
for i in range(0,len(L),3):
    g=L[i:i+3]; P=[tuple(map(float,x[4].split(','))) for x in g]; N=[tuple(map(float,x[5].split(','))) for x in g]
    NM.setdefault(key(P),[]).append((P,N))
lights=[]
for l in open(D+'cur.lights'):
    if l.startswith('#'): continue
    t=l.split(); ty=int(t[1])
    if ty not in (0,1): continue
    x,y,z,dx,dy,dz,rad,r,g,b,it=map(float,t[2:13]); pr=rad if 1/(rad*rad)>1e-5 else 500
    att=2.85*pr*(20 if ty==0 else 1); co=ci=0
    if ty==0: co=math.cos(float(t[14])*.5); ci=math.cos(float(t[13])*.5)
    lights.append((t[0],ty,np.array([x,y,z]),np.array([dx,dy,dz]),att,np.array([r*it,g*it,b*it]),co,(1/(ci-co) if ci!=co else 1e30)))
def direct(p,n):
    tot=np.zeros(3)
    for (nm,ty,lp,ld,att,col,co,isp) in lights:
        v=lp-p
        if np.abs(v).max()>=2*att: continue
        r=math.sqrt(v@v); c=(v@n)/r
        if c<=0: continue
        f=c/(math.pi*r*r)
        if ty==0:
            a=-(v@ld)/r; S=(a-co)*isp
            if a<=0 or S<=0: continue
            f*=min(1,S)
        tot+=f*att*col*255
    return tot
cov=collections.defaultdict(list); info={}
for i,(a,b,g,ua,ub) in enumerate(tris):
    if b!=M or a!=M: continue
    P=[g[3:6],g[6:9],g[9:12]]; cand=NM.get(key(P))
    if not cand: continue
    # corner order of the normdump entry -> normals in lmv corner order
    Pn,Nn=min(cand,key=lambda e:sum(min(sum((q[k]-p[k])**2 for k in range(3)) for q in e[0]) for p in P)); N=[]
    for p in P:
        j=min(range(3),key=lambda j:sum((Pn[j][k]-p[k])**2 for k in range(3))); N.append(Nn[j])
    u=[ub[0]*w,ub[2]*w,ub[4]*w]; v=[ub[1]*h,ub[3]*h,ub[5]*h]
    A=(u[1]-u[0])*(v[2]-v[0])-(u[2]-u[0])*(v[1]-v[0])
    if abs(A)<1e-9: continue
    info[i]=(P,N,u,v,A)
    for y in range(max(0,math.floor(min(v))),min(h-1,math.floor(max(v)))+1):
        xmin,xmax=1e9,-1e9
        for k in range(3):
            ax,ay,bx,by=u[k],v[k],u[(k+1)%3],v[(k+1)%3]
            if y<=ay<=y+1: xmin=min(xmin,ax); xmax=max(xmax,ax)
            for yc in (y,y+1):
                if (ay-yc)*(by-yc)<0: xc=ax+(bx-ax)*(yc-ay)/(by-ay); xmin=min(xmin,xc); xmax=max(xmax,xc)
        if xmin>xmax: continue
        for x in range(max(0,math.floor(xmin)),min(w-1,math.floor(xmax))+1): cov[(x,y)].append(i)
def val(i,x,y):
    P,N,u,v,A=info[i]; px,py=x+.5,y+.5
    w1=((px-u[0])*(v[2]-v[0])-(u[2]-u[0])*(py-v[0]))/A; w2=((u[1]-u[0])*(py-v[0])-(px-u[0])*(v[1]-v[0]))/A; w0=1-w1-w2
    p=np.array([w0*P[0][k]+w1*P[1][k]+w2*P[2][k] for k in range(3)])
    s=min(1,max(0,w1)); t=min(1,max(0,w2)); r=min(1,max(0,1-s-t))
    n=np.array([r*N[0][k]+s*N[1][k]+t*N[2][k] for k in range(3)]); n/=np.linalg.norm(n)
    return direct(p,n)
out=[]
for (x,y),L2 in cov.items():
    if len(L2)<2: continue
    vals={i:val(i,x,y) for i in L2}
    vs=list(vals.values()); spread=max(np.abs(a-b).max() for a in vs for b in vs)
    if spread<12: continue
    out.append(((x,y),L2,vals,RET[y,x],OUR[y,x]))
pickle.dump((out,{i:info[i] for i in info}),open(D+'shared%d.pkl'%M,'wb'))
print(len(cov),'texels;',sum(1 for v in cov.values() if len(v)>1),'shared;',len(out),'shared with a spread of 12+')
