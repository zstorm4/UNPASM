# false.py <whole .wld> <pieces .wld>: corners that may be cuts and not the art's: all triangles round one lie in one plane and go all the way round it (or half round, on a straight edge) and it lies on cells' planes (where the pieces have a cut vertex in line)
import sys,struct,math,collections; sys.path.insert(0,'D:/unpasm-source/Output/meshwork/w5/py'); import wldsrc
s=wldsrc.load(sys.argv[1])[0]; sub=lambda a,b:[a[c]-b[c] for c in range(3)]; dot=lambda a,b:sum(x*y for x,y in zip(a,b)); crs=lambda a,b:[a[1]*b[2]-a[2]*b[1],a[2]*b[0]-a[0]*b[2],a[0]*b[1]-a[1]*b[0]]
def un(a): l=math.sqrt(dot(a,a)) or 1; return [x/l for x in a]
# planes: a coordinate many cut vertices share
Pl=collections.Counter()
for q in wldsrc.load(sys.argv[2]):
	if q.name=='kinds': continue
	for p in {x for x in q.pos}:
		P=struct.unpack('<3f',p)
		for c in range(3): Pl[(c,P[c])]+=1
W=collections.Counter()
for p in {x for x in s.pos}:
	P=struct.unpack('<3f',p)
	for c in range(3): W[(c,P[c])]+=1
planes={k for k,n in Pl.items() if n>=W[k]+4}
for k,t in enumerate(s.mats):
	V=collections.defaultdict(list)
	for z in range(t.num//3):
		ix=s.ix[t.first+3*z:t.first+3*z+3]; P=[struct.unpack('<3f',s.pos[i]) for i in ix]; n=un(crs(sub(P[1],P[0]),sub(P[2],P[0])))
		for c in range(3):
			a,b=un(sub(P[(c+1)%3],P[c])),un(sub(P[(c+2)%3],P[c])); V[tuple(round(x,2) for x in P[c])].append((z,n,math.degrees(math.acos(max(-1,min(1,dot(a,b)))))))
	for p,L in V.items():
		if len(L)<2: continue
		n=L[0][1]; F=[x for x in L if dot(x[1],n)>.99999]
		if len(F)!=len(L): continue
		A=sum(x[2] for x in L); on=[c for c in range(3) if any(abs(p[c]-q)<.006 for cc,q in planes if cc==c)]
		if on and (abs(A-360)<.2 or abs(A-180)<.2): print('kind',k,t.raw[8:24].split(b'\0')[0].decode(),p,'round %.1f'%A,'on planes of',on,'items',[x[0] for x in L])
