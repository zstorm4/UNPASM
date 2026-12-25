import sys
exec(open('z_sky.py').read().split("t,w=T(2)")[0])
src=open('py/artdiff.py').read().replace('\nmain()\n','\n');exec(src)
F_=sys.argv[1] if len(sys.argv)>1 else '../a2/s145ape/gomp12_sky.ape'
t,w=T(0);P=collections.Counter(p for q in t for p in q);pole=max(P,key=P.get);R,rest=rings(t,pole)
at={pole:(-1,0)}
for i,r_ in enumerate(R):
	for k,p in enumerate(r_): at[p]=(i,k)
near=lambda p:min(at,key=lambda q:sum((q[j]-p[j])**2 for j in range(3)))
SZ=sizes('../a2/s145ape/gomp12_sky.ape');S=rd('../a2/s145ape/gomp12_sky.ape')
for (nm,sk,M,V,I) in S:
	for m_ in M:
		f,n=struct.unpack_from('<2I',m_,1524)
		if n//3!=374: continue
		o=[]
		for q in range(0,n,3):
			tt=[at[near(struct.unpack_from('<3f',V[i],0))] for i in I[f+q:f+q+3]];o.append(tt)
		print(' '.join('/'.join('%d.%d'%x for x in q) for q in o[:374]))
