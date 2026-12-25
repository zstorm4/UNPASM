import sys;sys.path.insert(0,'D:/unpasm-source/Output/meshwork/a3w/work')
import wm,struct,collections,os,glob
nm={(0.,0.,1.,1.,0.,0.):'default',(0.,)*6:'zero'}
D=sys.argv[1]
S=collections.Counter()
for p in sorted(sum((glob.glob(D+'/'+w+'*.ape') for w in sys.argv[2:]),[])):
	m=wm.load(p)
	if not any(v['bas'] for v in m.vbs): continue
	for mi,x in enumerate(m.mats):
		c=collections.Counter()
		for k in x.cl:
			v=m.vbs[k.vb]
			if not v['bas']: c['nobasis']+=1;continue
			for i in set(i for t in wm.tris(m,k) for i in t): c[nm.get(struct.unpack_from('<6f',m.a,v['bas']+24*i),'real')]+=1
		S[(x.shader,x.layers,'+'.join(sorted(c)))]+=1
for k,n in sorted(S.items(),key=lambda a:-a[1])[:45]: print(n,k)
