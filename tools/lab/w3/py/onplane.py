# onplane.py <pieces .wld> x,y,z...: the stored vertices near a place, to the last digit
import sys,struct,math; sys.path.insert(0,'D:/unpasm-source/Output/meshwork/w5/py'); import wldsrc
S=wldsrc.load(sys.argv[1])
for a in sys.argv[2:]:
	v=[float(c) for c in a.split(',')]; seen={}
	for s in S:
		if s.name=='kinds': continue
		for i in range(s.nv):
			P=struct.unpack('<3f',s.pos[i])
			if math.dist(P,v)<.02: seen.setdefault((P,struct.unpack('<3f',s.nrm[i]),struct.unpack('<2f',s.uv[i][:8]),s.rgba[i]),set()).add(s.name)
	print(a)
	for (P,N,T,C),w in seen.items(): print('   ',['%.9g'%c for c in P],['%.6g'%c for c in N],['%.7g'%c for c in T],['%.4g'%c for c in C],sorted(w))
