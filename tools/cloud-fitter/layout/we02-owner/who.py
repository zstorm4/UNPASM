# who.py tri...: per triangle (map 1), its texels: retail, pasm, sim raw total and the top lights
import sys, numpy as np, collections; sys.path.insert(0,'/home/user/work/we02/swarm/map1P/s'); import shared_lite as SL, math
sys.path.insert(0,'/mnt/project-files/lm-task-inputs'); import score
na,nb,T,I,tris=score.read('/home/user/pasm/bakes/we02multi02/r54-b/we02multi02.lmv'); w,h=T[1]
RET=np.frombuffer(I[1],np.uint8).reshape(h,w,3); OUR=np.frombuffer(I[na+1],np.uint8).reshape(h,w,3)
names=open('/home/user/work/we02/swarm/map1P/s/base.ld').readline().split()[2:]
def cov(t):
    a,b,g,ua,ub=tris[t]; u=[ub[0]*w,ub[2]*w,ub[4]*w]; v=[ub[1]*h,ub[3]*h,ub[5]*h]; S=set()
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
want={}
for t in map(int,sys.argv[1:]):
    for xy in cov(t): want.setdefault(xy,[]).append(t)
got={}
for line in open('/home/user/work/we02/swarm/map1P/s/base.ld'):
    if not line.startswith('0012'): continue
    p=line.split(); xy=(int(p[1]),int(p[2]))
    if xy in want: got[xy]=p[6:]
for t in map(int,sys.argv[1:]):
    g=tris[t][2]; print('== tri',t,[tuple(round(c,2) for c in g[3+3*j:6+3*j]) for j in range(3)],'n',tuple(round(c,2) for c in g[:3]))
    agg=collections.Counter(); d=[]
    for xy in sorted(cov(t)):
        if xy not in got: continue
        r=RET[xy[1],xy[0]].astype(int); o=OUR[xy[1],xy[0]].astype(int); d.append(o-r)
        for it in got[xy]:
            j,c=it.split(':'); agg[names[int(j)]]+=sum(map(float,c.split('/')))/3
    d=np.array(d); n=len(d)
    print('  %d texels; pasm-retail mean %s, rms %s'%(n,d.mean(0).round(1) if n else '-',np.sqrt((d**2).mean(0)).round(1) if n else '-'))
    print('  lights (mean grey per texel):',', '.join('%s %.1f'%(k,v/max(1,n)) for k,v in agg.most_common(6)))
