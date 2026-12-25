# byobj.py <whole .wld> <labels> <order> <out .wld>: each kind's triangles by object, then by their number in it, begun at the object's first corner
import sys,struct; sys.path.insert(0,'D:/unpasm-source/Output/meshwork/w5/py'); import wldsrc
a,lb,od,out=sys.argv[1:5]; pos={o:n for n,o in enumerate(open(od).read().split())}; f=bytearray(open(a,'rb').read()); s,=wldsrc.load(a); base=s.voff+188*s.nv; K={}
for l in open(lb): q=l.rstrip('\n').split('\t'); K.setdefault(int(q[0]),[]).append((pos.get(q[3],99999),int(q[4]),int(q[2]),q[5]))
for k,L in K.items():
	t=s.mats[k]; assert len(L)==t.num//3; L.sort()
	for n,(p,i,z,c) in enumerate(L):
		ix=s.ix[t.first+3*z:t.first+3*z+3]; c=[float(v) for v in c.split(' ')[:3]]; P=[struct.unpack('<3f',s.pos[j]) for j in ix]; r=min(range(3),key=lambda r:sum(abs(P[r][e]-c[e]) for e in range(3))); ix=ix[r:]+ix[:r]
		for e in range(3): struct.pack_into('<I',f,base+20*(t.first+3*n+e),ix[e])
open(out,'wb').write(f)
