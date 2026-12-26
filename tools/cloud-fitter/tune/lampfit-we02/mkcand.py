# mkcand.py <out data file> name=x,y,z,radius,intensity ... : the data file with only those lamp lines' fields changed (others byte-identical)
import sys
src=open('/home/user/src/data/Worlds/we02multi02.txt','rb').read()
lines=src.split(b'\n'); ch={}
for a in sys.argv[2:]:
    n,v=a.split('='); ch[n]=v.split(',')
for k,l in enumerate(lines):
    f=l.split(b' ')
    nm=f[0].decode('latin1')
    if nm in ch and not l.startswith(b'#'):
        x,y,z,r,i=ch.pop(nm)
        if x: f[2]=x.encode()
        if y: f[3]=y.encode()
        if z: f[4]=z.encode()
        if r: f[8]=r.encode()
        if i: f[12]=i.encode()
        lines[k]=b' '.join(f)
assert not ch, ch
open(sys.argv[1],'wb').write(b'\n'.join(lines))
