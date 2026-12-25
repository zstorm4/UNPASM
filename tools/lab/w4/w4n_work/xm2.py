import sys,struct,collections; sys.path.insert(0,'D:/unpasm-source/Output/meshwork/w5/py'); import wldsrc
s=wldsrc.load(sys.argv[1])[0]; L=[]
for k,t in enumerate(s.mats):
	for z in range(t.num//3):
		P=[struct.unpack('<3f',s.pos[i]) for i in s.ix[t.first+3*z:t.first+3*z+3]]; b=max(p[0] for p in P)
		if min(p[0] for p in P)<50.551: L.append((b,k,t.raw[8:24].split(b'\0')[0].decode(),'%x'%t.fl,z,[tuple(round(c,3) for c in p) for p in P]))
L.sort(reverse=True)
for l in [q for q in L if q[0]<50.6][:25]: print(l)
