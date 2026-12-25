import re,sys,struct; sys.path.insert(0,'D:/unpasm-source/Output/meshwork/w5/py'); import wldsrc
S={s.name:s for s in wldsrc.load(sys.argv[2])}
for m in re.finditer(r'mesh (\d+) \((\S+) (\S+) (\S+) for (\S+) (\S+) (\S+)\)',open(sys.argv[1]).read()):
	v=int(m[1]); a=[float(m[i]) for i in(2,3,4)]; w=[float(m[i]) for i in(5,6,7)]; s=S['vol%02d'%v]; N=len(s.ix); d=max(abs(x-y) for x,y in zip(a,w))
	if d<.001: print(v,'steps only'); continue
	P=[struct.unpack('<3f',s.pos[i]) for i in s.ix]; print(v,'corners',N,'box',[round(min(p[c] for p in P)) for c in range(3)],[round(max(p[c] for p in P)) for c in range(3)],'ours',[round(x,3) for x in a],'want',w)
	for n in (-6,-4,-2,-1,1,2,3,4,6,8,10,12,16,20): 
		q=[(w[c]*(N+3*n)-a[c]*N)/(3*n) for c in range(3)]; print('   ',n,[round(x,1) for x in q])
