import sys,struct,collections; sys.path.insert(0,'D:/unpasm-source/Output/meshwork/w5/py'); import wldsrc
s=wldsrc.load(sys.argv[1])[0]; C=collections.defaultdict(list)
for k,t in enumerate(s.mats):
	for z in range(t.num//3):
		P=[struct.unpack('<3f',s.pos[i]) for i in s.ix[t.first+3*z:t.first+3*z+3]]; a,b=min(p[0] for p in P),max(p[0] for p in P)
		if b>50.5: C[(k,t.raw[8:24].split(b'\0')[0].decode(),'%x'%t.fl)].append((round(a,1),round(b,1)))
for k,v in C.items(): print(k,len(v),collections.Counter(v).most_common(12))
