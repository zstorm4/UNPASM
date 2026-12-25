# overcut.py <wld> : items of one kind that together make one larger triangle (a parent the finder left in pieces): two that share an edge, lie in one plane, and one of whose shared corners lies on the line of the other two edges
import sys,struct,math,collections; sys.path.insert(0,'D:/unpasm-source/Output/meshwork/w5/py'); import wldsrc
s=wldsrc.load(sys.argv[1])[0]; sub=lambda a,b:[a[i]-b[i] for i in range(3)]
crs=lambda a,b:[a[1]*b[2]-a[2]*b[1],a[2]*b[0]-a[0]*b[2],a[0]*b[1]-a[1]*b[0]]; ln=lambda a:math.sqrt(sum(x*x for x in a))
eps=float(sys.argv[2]) if len(sys.argv)>2 else .004
def unit(a): l=ln(a) or 1; return [x/l for x in a]
for k,m in enumerate(s.mats):
	T=[[struct.unpack('<3f',s.pos[i]) for i in s.ix[m.first+3*n:m.first+3*n+3]] for n in range(m.num//3)]; g=collections.defaultdict(list); q=lambda p:tuple(int(math.floor(x/.02)) for x in p)
	for n,t in enumerate(T):
		for e in range(3): g[q(t[e])].append((n,e))
	near=lambda p:[x for d in ((a,b,c) for a in(-1,0,1) for b in(-1,0,1) for c in(-1,0,1)) for x in g.get(tuple(u+v for u,v in zip(q(p),d)),[])]
	for n,t in enumerate(T):
		for e in range(3):
			# t's corner p: on the line from t's next corner a to u's corner b (u has p, and t's third corner)
			p=t[e]
			for a,c in ((t[(e+1)%3],t[(e+2)%3]),(t[(e+2)%3],t[(e+1)%3])):
				for z,f in near(p):
					if z<=n: continue
					u=T[z]
					if math.dist(u[f],p)>.012: continue
					o=[u[(f+1)%3],u[(f+2)%3]]; 
					for b,d in (o,o[::-1]):
						if math.dist(d,c)>.012: continue
						l=math.dist(a,b)
						if l<.05 or math.dist(a,p)<.02 or math.dist(b,p)<.02 or sum(x*y for x,y in zip(sub(a,p),sub(b,p)))>=0: continue
						off=ln(crs(unit(sub(b,a)),sub(p,a)))
						if off<eps: print(k,m.raw[8:24].split(b'\0')[0].decode(),n,z,'off %.4f'%off,'(%.3f,%.3f,%.3f)'%p)
