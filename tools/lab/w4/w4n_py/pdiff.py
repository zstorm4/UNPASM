# pdiff.py <pieces a> <pieces b>: materials whose triangle order differs
import sys; sys.path.insert(0,'D:/unpasm-source/Output/meshwork/w5/py'); import wldsrc
A,B=(wldsrc.load(p) for p in sys.argv[1:3])
for a,b in zip(A,B):
	for i,(m,n) in enumerate(zip(a.mats,b.mats)):
		f=lambda s,t:[tuple(s.pos[j] for j in s.ix[q:q+3]) for q in range(t.first,t.first+t.num,3)]
		x,y=f(a,m),f(b,n)
		if x!=y: print(a.name,i,m.raw[8:24].split(b'\0')[0].decode(),len(x),'moved',sum(p!=q for p,q in zip(x,y)),'same set',sorted(map(sorted,x))==sorted(map(sorted,y)))
