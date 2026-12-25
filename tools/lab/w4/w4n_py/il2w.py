# il2w.py <whole .wld> <pieces .wld> <segment> <interleave file> <out .wld>: the pieces' new order in a volume given to the whole triangles
import sys,struct; sys.path.insert(0,'D:/unpasm-source/Output/meshwork/w5/py'); import wldsrc
a,p,seg,il,out=sys.argv[1:6]; A=wldsrc.load(a)[0]; S=[s for s in wldsrc.load(p) if s.name==seg][0]; f=bytearray(open(a,'rb').read()); base=A.voff+188*A.nv
import math
F=lambda t:[struct.unpack('<3f',b) for b in t]
def inside(T,p):
	sub=lambda a,b:[a[i]-b[i] for i in range(3)]; crs=lambda a,b:[a[1]*b[2]-a[2]*b[1],a[2]*b[0]-a[0]*b[2],a[0]*b[1]-a[1]*b[0]]; dot=lambda a,b:sum(x*y for x,y in zip(a,b))
	n=crs(sub(T[1],T[0]),sub(T[2],T[0])); l=math.sqrt(dot(n,n)) or 1; n=[x/l for x in n]
	if abs(dot(sub(p,T[0]),n))>.02: return False
	for i in range(3):
		e=sub(T[(i+1)%3],T[i]); el=math.sqrt(dot(e,e)) or 1
		if dot(crs(e,sub(p,T[i])),n)/el<-.03: return False
	return True
tx=lambda m:m.raw[8:24].split(b'\0')[0].lower()
T=lambda s,m:[[s.pos[i] for i in s.ix[q:q+3]] for q in range(m.first,m.first+m.num,3)]
for l in open(il):
	q=[int(v) for v in l.split()]; m=S.mats[q[0]]; O=q[1:]; P=T(S,m); best=None
	for k,w in enumerate(A.mats):
		if tx(w)!=tx(m): continue
		D={}; [D.setdefault(tuple(sorted(t)),n) for n,t in enumerate(T(A,w))]; h=[D.get(tuple(sorted(t))) for t in P]; c=sum(x is not None for x in h)
		if best is None or c>best[0]: best=(c,k,h)
	c,k,h=best; w=A.mats[k]; WT=[F(t) for t in T(A,w)]; h=[x if x is not None else next((n for n,t in enumerate(WT) if all(inside(t,p) for p in F(P[z]))),None) for z,x in enumerate(h)]; c=sum(x is not None for x in h); new=list(dict.fromkeys(h[o] for o in O if h[o] is not None)); slots=sorted(new); ix={n:A.ix[w.first+3*n:w.first+3*n+3] for n in slots}
	if '-cut' in sys.argv:
		import collections; U={n for n,t in enumerate(T(A,w)) if tuple(sorted(t)) in {tuple(sorted(x)) for x in P}}; print(','.join(str(z) for z,x in enumerate(h) if x not in U)); continue
	print('material',q[0],tx(m).decode(),len(P),'in kind',k,c,'moved',sum(x!=y for x,y in zip(slots,new)))
	for s,n in zip(slots,new):
		for e in range(3): struct.pack_into('<I',f,base+20*(w.first+3*s+e),ix[n][e])
open(out,'wb').write(f)
