# spotgrid.py <in> <lamp> <out> : variants of a spot: tilts and offsets
import sys,math
o=open(sys.argv[1]).read().splitlines(); L=[l for l in o if l.startswith(sys.argv[2]+' ')][0].split(); r=[l for l in o if not l.startswith(sys.argv[2]+' ')]; x,y,z=map(float,L[2:5])
def add(n,dx,dy,dz,tx,tz):
    f=L[:]; f[0]=n; f[2]='%.3f'%(x+dx); f[3]='%.3f'%(y+dy); f[4]='%.3f'%(z+dz); k=math.sqrt(max(0,1-tx*tx-tz*tz)); f[5:8]=['%.5f'%tx,'%.5f'%-k,'%.5f'%tz]; r.append(' '.join(f))
S=[i*.04 for i in range(-7,8)]
for a in S:
    for b in S: add('V_t_%.2f_%.2f'%(a,b),0,0,0,a,b)
for a in range(-6,7):
    for b in range(-6,7):
        if a or b: add('V_o_%.1f_%.1f'%(a*.6,b*.6),a*.6,0,b*.6,0,0)
open(sys.argv[3],'w').write('\n'.join(r)+'\n')
