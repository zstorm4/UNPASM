import sys,struct
sys.path.insert(0,'D:/unpasm-source/Output/meshwork/a3w/work'); import wm
T,n,X=sys.argv[1],sys.argv[2],[float(v) for v in sys.argv[3].split(',')]; W='D:/unpasm-source/Output/meshwork/wld/'
r=wm.load(W+'vol_ret/%s.ape'%n); l=wm.load(W+'vol_%s/%s.ape'%(T,n))
for nm,m in(('ret',r),('our',l)):
	for mi,x in enumerate(m.mats):
		for ci,c in enumerate(x.cl):
			for ti,t in enumerate(wm.tris(m,c)):
				P=[wm.pos(m,c.vb,i) for i in t]
				if any(sum(abs(a-b) for a,b in zip(p,X))<.02 for p in P): print(nm,mi,ci,ti,[tuple(repr(struct.unpack('f',struct.pack('f',z))[0])[:11] for z in p) for p in P],t)
