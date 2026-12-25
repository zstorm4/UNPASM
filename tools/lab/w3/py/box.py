import sys,struct; sys.path.insert(0,'D:/unpasm-source/Output/meshwork/w5/py'); import wldsrc
s=wldsrc.load(sys.argv[1])[0]; t=s.mats[int(sys.argv[2])]; B=[float(c) for c in sys.argv[3].split(',')]
for z in range(t.num//3):
	P=[struct.unpack('<3f',s.pos[i]) for i in s.ix[t.first+3*z:t.first+3*z+3]]
	if all(B[c]<=p[c]<=B[c+3] for p in P for c in range(3)): print(z,[tuple(round(v,2) for v in p) for p in P])
