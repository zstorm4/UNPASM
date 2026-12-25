import sys,struct,math; sys.path.insert(0,'D:/unpasm-source/Output/meshwork/w5/py'); import wldsrc
f,px,tol=sys.argv[1],float(sys.argv[2]),float(sys.argv[3])
for s in wldsrc.load(f):
	for k,t in enumerate(s.mats):
		for z in range(t.num//3):
			P=[struct.unpack('<3f',s.pos[i]) for i in s.ix[t.first+3*z:t.first+3*z+3]]
			for a in range(3):
				p,q=P[a],P[(a+1)%3]
				if abs(p[0]-px)<tol and abs(q[0]-px)<tol: o=P[(a+2)%3]; print(k,t.raw[8:24].split(b'\0')[0].decode(),z,'len %.2f'%math.dist(p,q),['%.5f %.3f %.3f'%v for v in (p,q)],'third x %.3f'%o[0])
