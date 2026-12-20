# gen.py base.txt out.txt : base lights + perturbed copies (q<j>_<p>) for finite differences in lmbake -ldump
import sys, math
src, out = sys.argv[1], sys.argv[2]
DPOS, KRAD, KCONE, DANG, DSUN = 4.0, 1.15, 1.10, 0.05, 0.02
lines = open(src).read().splitlines()
def perp(d):
    dx,dy,dz=d; n=math.sqrt(dx*dx+dy*dy+dz*dz); dx,dy,dz=dx/n,dy/n,dz/n
    a=(0,1,0) if abs(dy)<0.9 else (1,0,0)
    u=(a[1]*dz-a[2]*dy,a[2]*dx-a[0]*dz,a[0]*dy-a[1]*dx); nu=math.sqrt(sum(x*x for x in u)); u=tuple(x/nu for x in u)
    v=(dy*u[2]-dz*u[1],dz*u[0]-dx*u[2],dx*u[1]-dy*u[0])
    return (dx,dy,dz),u,v
def rot(d,axis,t):
    d,u,v=perp(d); w=u if axis==0 else v
    return tuple(d[i]*math.cos(t)+w[i]*math.sin(t) for i in range(3))
o=[]; j=0
for L in lines:
    o.append(L)
    if L.startswith('#'): continue
    a=L.split()
    if len(a)<13: continue
    t=int(a[1])
    if t==3: j+=1; continue
    f=[float(x) for x in a[2:13]]; cone=[float(x) for x in a[13:15]] if t==0 and len(a)>=15 else []
    def emit(p,ff,cc):
        o.append(' '.join([f"q{j}_{p}",a[1]]+[f"{x:.6g}" for x in ff]+[f"{x:.6g}" for x in cc]))
    if t in (0,1):
        dp=max(0.1,min(DPOS,0.2*f[6]))
        for i,p in enumerate('xyz'):
            ff=f[:]; ff[i]+=dp; emit(p,ff,cone)
        ff=f[:]; ff[6]*=KRAD; emit('r',ff,cone)
    if t==0 and cone:
        emit('i',f,[min(cone[0]*KCONE,cone[1]),cone[1]])
        emit('o',f,[cone[0],cone[1]*KCONE])
    if t in (0,2):
        dd=DANG if t==0 else DSUN
        for ax in (0,1):
            ff=f[:]; nd=rot(f[3:6],ax,dd); ff[3:6]=nd; emit('d%d'%ax,ff,cone)
    j+=1
open(out,'w').write('\n'.join(o)+'\n')
