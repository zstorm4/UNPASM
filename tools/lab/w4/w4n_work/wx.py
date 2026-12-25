import sys,struct,math,collections; sys.path.insert(0,'D:/unpasm-source/Output/meshwork/w5/py'); import wldsrc
s=wldsrc.load(sys.argv[1])[0]
for k,t in enumerate(s.mats):
	for z in range(t.num//3):
		P=[struct.unpack('<3f',s.pos[i]) for i in s.ix[t.first+3*z:t.first+3*z+3]]
		a,b=[P[1][i]-P[0][i] for i in range(3)],[P[2][i]-P[0][i] for i in range(3)]; n=[a[1]*b[2]-a[2]*b[1],a[2]*b[0]-a[0]*b[2],a[0]*b[1]-a[1]*b[0]]; A=math.hypot(*n)
		if max(p[0] for p in P)>47 and A>float(sys.argv[2]): print(k,t.raw[8:24].split(b'\0')[0].decode(),z,'A %.0f n %.2f %.2f %.2f'%(A/2,*[q/A for q in n]),['%.4f %.3f %.3f'%p for p in P])
