import sys,math
src,lamp,out,mode=sys.argv[1:5]; o=open(src).read().splitlines(); L=[l for l in o if l.startswith(lamp+' ')][0].split(); r=[l for l in o if not l.startswith(lamp+' ')]; x,y,z=map(float,L[2:5])
def add(n,dx,dy,dz,tx,tz,k=1):
    f=L[:]; f[0]=n; f[2]='%.3f'%(x+dx); f[3]='%.3f'%(y+dy); f[4]='%.3f'%(z+dz)
    if tx is not None: q=math.sqrt(max(0,1-tx*tx-tz*tz)); f[5:8]=['%.5f'%tx,'%.5f'%-q,'%.5f'%tz]
    f[12]='%g'%(float(L[12])*k); r.append(' '.join(f))
if mode=='tilt':
    for a in range(-6,7):
        for b in range(-12,5): add('V_t_%.2f_%.2f'%(a*.035,b*.035),0,0,0,a*.035,b*.035)
else:
    for a in range(-4,5):
        for b in range(-4,5):
            for c in range(-3,4): add('V_o_%.1f_%.1f_%.1f'%(a*.7,c*.8,b*.7),a*.7,c*.8,b*.7,None,None)
open(out,'w').write('\n'.join(r)+'\n')
