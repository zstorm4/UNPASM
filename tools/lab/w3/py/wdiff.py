# wdiff.py <a.wld> <b.wld>: vertices and corners that differ
import sys,struct; sys.path.insert(0,'D:/unpasm-source/Output/meshwork/w5/py'); import wldsrc
A,B=[wldsrc.load(x)[0] for x in sys.argv[1:3]]
print(A.nv,B.nv,A.voff,B.voff); n=0
for i in range(min(A.nv,B.nv)):
	d=[k for k in('pos','nrm','uv','rgba') if getattr(A,k)[i]!=getattr(B,k)[i]]
	if d:
		n+=1
		if n<12: print(i,d,struct.unpack('<3f',A.pos[i]),A.rgba[i],B.rgba[i])
print('vertices off',n,'corners off',sum(x!=y for x,y in zip(A.ix,B.ix)))
