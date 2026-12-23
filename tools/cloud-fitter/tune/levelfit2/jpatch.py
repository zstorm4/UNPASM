# jpatch.py <in> <out> name:field=value ... : set one field (index in the line) of named lamp lines
import sys
L=open(sys.argv[1],'rb').read().split(b'\n')
for a in sys.argv[3:]:
    n,fv=a.split(':'); f,v=fv.split('=')
    for i,l in enumerate(L):
        g=l.split(b' ')
        if g[0]==n.encode() and not l.startswith(b'#'): g[int(f)]=v.encode(); L[i]=b' '.join(g)
open(sys.argv[2],'wb').write(b'\n'.join(L))
