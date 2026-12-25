import sys;sys.path.insert(0,'D:/unpasm-source/Output/meshwork/a3w/work')
import wm,struct,collections,os
nm={(0.,0.,1.,1.,0.,0.):'default',(0.,)*6:'zero'}
for n in sys.argv[1:]:
	a=wm.load('ret/%s.ape'%n);b=wm.load('k02v/%s.ape'%n)
	for vi,(x,y) in enumerate(zip(a.vbs,b.vbs)):
		if not x['bas'] or not y['bas']: continue
		g=lambda m,v,i:struct.unpack_from('<6f',m.a,v['bas']+24*i)
		k=lambda t:nm.get(t,'real')
		c=collections.Counter((k(g(a,x,i)),k(g(b,y,i)),g(a,x,i)==g(b,y,i)) for i in range(min(x['n'],y['n'])))
		print(n,vi,'inf',x['inf'],x['n'],dict(c))
		s=0
		for i in range(min(x['n'],y['n'])):
			A,B=g(a,x,i),g(b,y,i)
			if A!=B and wm.vkey(a,vi,i)==wm.vkey(b,vi,i) and s<4: s+=1;print('   ',i,wm.pos(a,vi,i),'R',[round(q,5) for q in A],'O',[round(q,5) for q in B])
