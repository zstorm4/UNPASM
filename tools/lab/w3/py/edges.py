# edges.py <pieces .wld> <volume> <material of its segment> <tri>...: each edge's sharers in the volume (pasm links by places within a hundredth), in the triangles' order
import sys,struct; sys.path.insert(0,'D:/unpasm-source/Output/meshwork/w5/py'); import wldsrc
S=wldsrc.load(sys.argv[1]); v=int(sys.argv[2]); s=next(x for x in S if x.name.startswith('vol%02d'%v)); P=[struct.unpack('<3f',x) for x in s.pos]; T=[]
for m,t in enumerate(s.mats):
	for n in range(t.num//3): T.append((m,n,[P[i] for i in s.ix[t.first+3*n:t.first+3*n+3]]))
near=lambda a,b:all(abs(a[c]-b[c])<.01 for c in range(3))
def nrm(p):
	a=[p[1][c]-p[0][c] for c in range(3)]; b=[p[2][c]-p[0][c] for c in range(3)]; n=[a[1]*b[2]-a[2]*b[1],a[2]*b[0]-a[0]*b[2],a[0]*b[1]-a[1]*b[0]]; l=sum(x*x for x in n)**.5 or 1; return [round(x/l,3) for x in n]
for q in sys.argv[4:]:
	x=next(t for t in T if t[0]==int(sys.argv[3]) and t[1]==int(q)); print(q,[tuple(round(c,2) for c in p) for p in x[2]],nrm(x[2]))
	for e in range(3):
		a,b=x[2][e],x[2][(e+1)%3]; print('   edge',e,[('%d.%d'%(t[0],t[1]),nrm(t[2])) for t in T if t is not x and any(near(a,p) for p in t[2]) and any(near(b,p) for p in t[2])])
