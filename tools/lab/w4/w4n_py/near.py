# near.py <wld> <texture> x y z r : triangles of the texture with a corner within r of the point
import sys,struct,math; sys.path.insert(0,'D:/unpasm-source/Output/meshwork/w5/py'); import wldsrc
f,tx=sys.argv[1:3]; p=list(map(float,sys.argv[3:6])); r=float(sys.argv[6])
for s in wldsrc.load(f):
	for k,m in enumerate(s.mats):
		t=m.raw[8:24].split(b'\0')[0].decode().lower()
		if tx not in t: continue
		for n in range(m.num//3):
			ix=s.ix[m.first+3*n:m.first+3*n+3]; P=[struct.unpack('<3f',s.pos[i]) for i in ix]
			lo=[min(q[i] for q in P)-r for i in range(3)]; hi=[max(q[i] for q in P)+r for i in range(3)]
			if all(lo[i]<=p[i]<=hi[i] for i in range(3)) and (len(sys.argv)<8 or min(math.dist(p,q) for q in P)<r): print(s.name,k,t,n,ix,' '.join('(%.4f,%.4f,%.4f)'%q for q in P))
