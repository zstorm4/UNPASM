import sys
exec(open('z_bx.py').read().split("print('seg'")[0])
src=open('py/artdiff.py').read().replace('\nmain()\n','\n');exec(src)
P_=sys.argv[1] if len(sys.argv)>1 else '../a2/s145ape/godm_bars.ape';SZ=sizes(P_);S=rd(P_)
for (nm,sk,M,V,I) in S:
	for mi,m_ in enumerate(M):
		f,n=struct.unpack_from('<2I',m_,1524);xm=m.mats[mi];c=xm.cl[0]
		T=[tuple(wm.pos(m,c.vb,i) for i in t) for t in wm.tris(m,c)];C=comps(T);print('mat',mi,m_[8:24].split(b'\0')[0],n//3,len(T))
		tr=(-1.04904175E-05,0,-0.000202178955)
		allv=set(p for t in T for p in t)
		nr=lambda p:min(allv,key=lambda q:sum((q[j]-p[j]-tr[j])**2 for j in range(3)))
		O=[tuple(nr(struct.unpack_from('<3f',V[i],0)) for i in I[f+q:f+q+3]) for q in range(0,n,3)]
		where={}
		for ci,q in enumerate(C):
			vv=sorted(set(p for t in q for p in t))
			for t in q: where[rot(t)]=(ci,vv)
		out=[]
		for t in O:
			ci,vv=where[rot(t)];out.append('%x:%s'%(ci,'.'.join('%x'%vv.index(p) for p in t)))
		print(' '.join(out))
