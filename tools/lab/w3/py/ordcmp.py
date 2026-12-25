# ordcmp.py <ours whole> <kind> <reference> <vol> <refkind> <x,y,z> <r>: the kind's triangles near a place with ours' and the reference's places
import sys,struct,math; sys.path.insert(0,'D:/unpasm-source/Output/meshwork/w5/py'); import wldsrc
a,k,b,v,j,c,r=sys.argv[1:8]; c=tuple(map(float,c.split(','))); r=float(r)
def L(s,t): return [[struct.unpack('<3f',s.pos[i]) for i in s.ix[t.first+3*z:t.first+3*z+3]] for z in range(t.num//3)]
s=wldsrc.load(a)[0]; A=L(s,s.mats[int(k)]); s2=[q for q in wldsrc.load(b) if q.name==v][0]; B=L(s2,s2.mats[int(j)]); key=lambda P:frozenset(tuple(round(x,1) for x in p) for p in P); R={key(P):(z,P) for z,P in enumerate(B)}
for z,P in enumerate(A):
	m=[sum(p[q] for p in P)/3 for q in range(3)]
	if math.dist(m,c)<r: q=R.get(key(P)); rot=None if not q else next((i for i in range(3) if math.dist(P[0],q[1][i])<.1),None); print(z,'ref',q[0] if q else None,'first corner turned',rot,[round(x,1) for x in m])
