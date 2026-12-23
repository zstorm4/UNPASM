# pert.py <lights> <out> <names,...> [dpos] : only the named lamps, each with copies moved +dpos in x/y/z and radius x1.1 (q<name>_<p>)
import sys
src,out,names=sys.argv[1],sys.argv[2],sys.argv[3].split(','); DP=float(sys.argv[4]) if len(sys.argv)>4 else 0.5
o=[open(src).readline().rstrip('\n')]
for L in open(src):
    a=L.split()
    if L.startswith('#') or len(a)<13 or a[0] not in names: continue
    o.append(L.rstrip('\n')); f=[float(x) for x in a[2:13]]
    dp=min(DP,0.1*f[6])
    for i,p in enumerate('xyz'):
        ff=f[:]; ff[i]+=dp; o.append(' '.join(['q%s_%s'%(a[0],p),a[1]]+['%.6g'%x for x in ff]))
    ff=f[:]; ff[6]*=1.1; o.append(' '.join(['q%s_r'%a[0],a[1]]+['%.6g'%x for x in ff]))
open(out,'w').write('\n'.join(o)+'\n')
