# mv.py <before> <after>: how each lamp moved and scaled
import sys,math
def rd(f): return {p[0]:p for p in (l.split() for l in open(f)) if len(p)>12 and p[0][0]!='#'}
a,b=rd(sys.argv[1]),rd(sys.argv[2])
for n,p in b.items():
    q=a.get(n,p); d=[float(p[i])-float(q[i]) for i in (2,3,4)]; e=float(p[8])*float(p[12])*(20 if p[1]=='0' else 1); e0=float(q[8])*float(q[12])*(20 if q[1]=='0' else 1)
    print('%-8s (%7.2f %7.2f %7.2f) moved %4.1f (%+.1f %+.1f %+.1f)  E %6.1f -> %6.1f  %s/%s/%s'%(n,*map(float,p[2:5]),math.hypot(*d),*d,e0,e,*[('%.2f'%float(v)) for v in p[9:12]]))
