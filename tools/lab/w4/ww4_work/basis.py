import sys,struct,collections
sys.path.insert(0,'D:/unpasm-source/Output/meshwork/a3w/work'); import wm
T,n=sys.argv[1:3]; W='D:/unpasm-source/Output/meshwork/wld/'
r=wm.load(W+'vol_ret/%s.ape'%n); l=wm.load(W+'vol_%s/%s.ape'%(T,n))
for vb in range(len(r.vbs)):
	a,b=r.vbs[vb],l.vbs[vb]; k=0; eq=0; mx=collections.Counter()
	for i in range(min(a['n'],b['n'])):
		x=struct.unpack_from('<6f',r.a,a['bas']+24*i); y=struct.unpack_from('<6f',l.a,b['bas']+24*i)
		if x==y: eq+=1; continue
		d=max(abs(p-q) for p,q in zip(x,y)); mx['tiny' if d<1e-4 else 'small' if d<.1 else 'big']+=1
		k+=1
		if k<4: print(vb,i,[round(z,4) for z in x],[round(z,4) for z in y], [round(z,3) for z in struct.unpack_from('<3f',r.a,a['o']+i*a['st']+12)])
	print('vb',vb,'equal',eq,dict(mx))
	u=collections.Counter()
	for mi,m in enumerate(r.mats):
		for c in m.cl:
			if c.vb!=vb: continue
			s={i for t in wm.tris(r,c) for i in t}; bad=[i for i in s if r.a[a['bas']+24*i:a['bas']+24*i+24]!=l.a[b['bas']+24*i:b['bas']+24*i+24]]
			print('  ',mi,m.layers,len(s),'bad',len(bad))
