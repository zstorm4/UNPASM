import sys,struct; sys.path.insert(0,'D:/unpasm-source/Output/meshwork/w5/py'); import wldsrc
for s in wldsrc.load(sys.argv[1]):
	if s.name in sys.argv[2:]:
		P=[struct.unpack('<3f',x) for x in s.pos]; print(s.name,[round(min(p[c] for p in P)) for c in range(3)],[round(max(p[c] for p in P)) for c in range(3)])
