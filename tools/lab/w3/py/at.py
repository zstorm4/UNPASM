# at.py <pieces .wld> x,y,z [r]: every triangle with a corner there, by volume and material
import sys,struct,math; sys.path.insert(0,'D:/unpasm-source/Output/meshwork/w5/py'); import wldsrc
v=[float(c) for c in sys.argv[2].split(',')]; r=float(sys.argv[3]) if len(sys.argv)>3 else .06
for s in wldsrc.load(sys.argv[1]):
	if s.name=='kinds': continue
	P=[struct.unpack('<3f',x) for x in s.pos]
	for m,t in enumerate(s.mats):
		for n in range(t.num//3):
			ix=s.ix[t.first+3*n:t.first+3*n+3]
			if any(math.dist(P[i],v)<r for i in ix): print(s.name,m,t.raw[8:24].split(b'\0')[0].decode(),'sh',t.shader,n,[tuple(round(c,2) for c in P[i]) for i in ix],['%.3f,%.3f'%struct.unpack('<2f',s.uv[i][:8]) for i in ix],['%.2f'%s.rgba[i][3] for i in ix])
