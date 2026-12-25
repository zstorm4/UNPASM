import sys,struct
sys.path.insert(0,'D:/unpasm-source/Output/meshwork/a3w/work'); import wm
T,n,mi=sys.argv[1],sys.argv[2],int(sys.argv[3]); W='D:/unpasm-source/Output/meshwork/wld/'
for t0 in('ret',T):
	r=wm.load(W+'vol_%s/%s.ape'%(t0,n))
	for ci,c in enumerate(r.mats[mi].cl):
		for i,t in enumerate(wm.tris(r,c)): print(t0,ci,i,t,[tuple(round(v,2) for v in wm.pos(r,c.vb,q)) for q in t])
