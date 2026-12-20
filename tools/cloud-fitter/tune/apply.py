# apply.py base.txt rep scale kinds out : apply only the listed kinds (a,x,y,z,r,i,o,d0,d1) from a solve .rep, scaled
import sys,math
base,rep,scale,kinds,out=sys.argv[1],sys.argv[2],float(sys.argv[3]),sys.argv[4].split(','),sys.argv[5]
ch={}
for L in open(rep):
    a=L.split()
    if not a: continue
    ch[a[0]]={t.split('=')[0]:float(t.split('=')[1]) for t in a[1:]}
def rot(d,axis,t):
    dx,dy,dz=d; n=math.sqrt(dx*dx+dy*dy+dz*dz); dx,dy,dz=dx/n,dy/n,dz/n
    a=(0,1,0) if abs(dy)<0.9 else (1,0,0)
    u=(a[1]*dz-a[2]*dy,a[2]*dx-a[0]*dz,a[0]*dy-a[1]*dx); nu=math.sqrt(sum(q*q for q in u)); u=tuple(q/nu for q in u)
    v=(dy*u[2]-dz*u[1],dz*u[0]-dx*u[2],dx*u[1]-dy*u[0]); w=u if axis==0 else v
    return tuple((dx,dy,dz)[i]*math.cos(t)+w[i]*math.sin(t) for i in range(3))
o=[]
for L in open(base).read().splitlines():
    a=L.split()
    if L.startswith('#') or len(a)<13 or a[0] not in ch: o.append(L); continue
    c={k:v*scale for k,v in ch[a[0]].items() if k in kinds}
    if not c: o.append(L); continue
    t=int(a[1]); nums=[float(q) for q in a[2:13]]; cone=[float(q) for q in a[13:15]] if t==0 and len(a)>=15 else []
    rest=a[15:] if cone else a[13:]
    nums[10]*=math.exp(c.get('a',0))
    for i,p in enumerate('xyz'): nums[i]+=c.get(p,0)
    nums[6]*=math.exp(c.get('r',0))
    if cone: cone[0]*=math.exp(c.get('i',0)); cone[1]*=math.exp(c.get('o',0)); cone[0]=min(cone[0],cone[1])
    for ax in (0,1):
        if c.get('d%d'%ax): nums[3:6]=list(rot(nums[3:6],ax,c['d%d'%ax]))
    o.append(' '.join([a[0],a[1]]+[f"{q:.6g}" for q in nums]+[f"{q:.6g}" for q in cone]+rest))
open(out,'w').write('\n'.join(o)+'\n')
