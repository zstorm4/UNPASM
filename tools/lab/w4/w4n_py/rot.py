# rot.py <in> <out> <kind> <item:r>... : items begun at another corner
import sys,struct; sys.path.insert(0,'D:/unpasm-source/Output/meshwork/w5/py'); import wldsrc
a,o,k=sys.argv[1:4]; s=wldsrc.load(a)[0]; f=bytearray(open(a,'rb').read()); base=s.voff+188*s.nv; m=s.mats[int(k)]
for q in sys.argv[4:]:
	n,r=map(int,q.split(':')); I=s.ix[m.first+3*n:m.first+3*n+3]; I=I[r:]+I[:r]
	for e in range(3): struct.pack_into('<I',f,base+20*(m.first+3*n+e),I[e])
open(o,'wb').write(f)
