p='D:/unpasm-source/Output/meshwork/w4n/py/sib.py'; s=open(p).read()
s=s.replace("yield tx,si,mi,(q-t.first)//3,[P[i] for i in s.ix[q:q+3]]","yield tx,si,mi,(q-t.first)//3,[P[i] for i in s.ix[q:q+3]],[struct.unpack('<2f',s.uv[i][:8]) for i in s.ix[q:q+3]]"); open(p,'w').write(s)
p='D:/unpasm-source/Output/meshwork/w4n/py/sibput.py'; s=open(p).read()
s=s.replace("SB.append((x[0],x[2],x[3],T)); ","SB.append((x[0],x[2],x[3],T,x[5])); ")
i=s.index("def half("); j=s.index("f=bytearray")
s=s[:i]+'''UB=collections.defaultdict(list)
def ukey(U):
	# (the corners' differences: a tile added to the whole does not count)
	return tuple(round((U[(c+1)%3][k]-U[c][k])*50) for c in range(3) for k in range(2))
for i,x in enumerate(SB): UB[(x[0],ukey(x[4]))].append(i)
def half(tex,T,U,free):
	# (a triangle whose corners were moved keeps its texture coordinates: the nearest of the sibling's with the same)
	R=[]
	for r in range(3):
		V=[U[(c+3-r)%3] for c in range(3)]; Q=[T[(c+3-r)%3] for c in range(3)]; base=ukey(V)
		for d in itertools.product((0,1,-1),repeat=2):
			K=[base] if d==(0,0) else []
			for k in K:
				for i in UB.get((tex,k),()):
					if i in free: R.append((sum(math.dist(p,q) for p,q in zip(Q,SB[i][3])),i,r))
	R.sort(); return [(i,r) for e,i,r in R if e<FAR]
FAR=float(sys.argv[6]) if len(sys.argv)>6 else 0
'''+s[j:]
s=s.replace("h=[y for y in half(tex,[P[i] for i in ix],free)]","h=half(tex,[P[i] for i in ix],[struct.unpack('<2f',s.uv[i][:8]) for i in ix],free)")
open(p,'w').write(s)
