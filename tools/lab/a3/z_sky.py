import sys;sys.argv=['x'];exec(open('py/dome.py').read().split("if __name__")[0])
m=wm.load('../ret_raw/gomp12_sky.ape')
def T(mi): x=m.mats[mi];return [tuple(wm.pos(m,c.vb,i) for i in t) for c in x.cl for t in wm.tris(m,c)],struct.unpack('<3f',x.avg)
def av(L):
	sm=[0.0]*3
	for t in L:
		for p in t: sm=[g(sm[k]+p[k]) for k in range(3)]
	i=g(1.0/(3*len(L)));return [g(q*i) for q in sm]
def rank(res,want): res.sort(key=lambda b:(-sum(b[0][k]==want[k] for k in range(3)),sum(abs(b[0][k]-want[k]) for k in range(3))));print(want);[print('  ',sum(b[0][k]==want[k] for k in range(3)),b) for b in res[:4]]
t,w=T(2);C=comps(t);res=[]
for pm in((0,1),(1,0)):
	for a in orders(C[pm[0]]):
		for b in orders(C[pm[1]]): res.append((av(a[1]+b[1]),pm,a[0],b[0]))
rank(res,w)
t,w=T(0);O=orders(t);res=[]
r=lambda q,j:q[j:]+q[:j]
for tag,F in O:
	for c in range(3):
		for d in range(3):
			for e in range(3):
				res.append((av([r(q,c) if i<22 else r(q,d if i%2==0 else e) for i,q in enumerate(F)]),tag,c,d,e))
rank(res,w)
