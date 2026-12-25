# lord.py <tag> <mesh>: each list's triangles by corners, where ours part from retail's
import sys,struct
sys.path.insert(0,'D:/unpasm-source/Output/meshwork/a3w/work'); import wm
T,n=sys.argv[1:3]; W='D:/unpasm-source/Output/meshwork/wld/'
r=wm.load(W+'vol_ret/%s.ape'%n); l=wm.load(W+'vol_%s/%s.ape'%(T,n))
for mi,(x,y) in enumerate(zip(r.mats,l.mats)):
	for ci in range(max(len(x.cl),len(y.cl))):
		a=[tuple(tuple(round(v,2) for v in wm.pos(r,x.cl[ci].vb,i)) for i in t) for t in wm.tris(r,x.cl[ci])] if ci<len(x.cl) else []
		b=[tuple(tuple(round(v,2) for v in wm.pos(l,y.cl[ci].vb,i)) for i in t) for t in wm.tris(l,y.cl[ci])] if ci<len(y.cl) else []
		if a==b: continue
		k=next((i for i,(p,q) in enumerate(zip(a,b)) if p!=q),min(len(a),len(b)))
		rk=lambda t:min(t,t[1:]+t[:1],t[2:]+t[:2]); same=sorted(map(rk,a))==sorted(map(rk,b))
		print('%d.%d %s: %d/%d triangles, first other at %d, same set %s, strips %d/%d'%(mi,ci,x.layers,len(a),len(b),k,same,len(x.cl[ci].strips),len(y.cl[ci].strips)))
		if '-v' in sys.argv: print('   ret order in ours:',[ [rk(q) for q in b].index(rk(p)) if rk(p) in [rk(q) for q in b] else -1 for p in a][:60])
