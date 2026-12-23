# jrevert.py <in> <out> <lamp,lamp,...>: put the named lamps' lines back as they are in the current data file
import sys
O={l.split(b' ')[0]:l for l in open('/home/user/src/data/Worlds/we02multi02.txt','rb').read().split(b'\n') if l and not l.startswith(b'#')}
L=open(sys.argv[1],'rb').read().split(b'\n'); names=set(n.encode() for n in sys.argv[3].split(',')); n=0
for i,l in enumerate(L):
    k=l.split(b' ')[0]
    if not l.startswith(b'#') and k in names and l!=O[k]: L[i]=O[k]; n+=1
open(sys.argv[2],'wb').write(b'\n'.join(L)); print(n,'lines put back')
