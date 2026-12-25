import sys,struct; sys.path.insert(0,'D:/unpasm-source/Output/meshwork/a3w/work'); import wm,glob
r=wm.load('D:/unpasm-source/Output/meshwork/wld/vol_ret/we11multi11_v002.ape')
W=1024
for i,x in enumerate(r.mats):
	for ci,c in enumerate(x.cl):
		v=r.vbs[c.vb]
		for t in wm.tris(r,c):
			P=[wm.pos(r,c.vb,k) for k in t]; 
			uv=[struct.unpack_from('<2f',r.a,v['lmo']+k*8*v['lmc']) for k in t] if v['lmc'] and x.lms else None
			print(i,ci,x.layers,[tuple(round(q,2) for q in p) for p in P],[(round(1024*a,1),round(1024*b,1)) for a,b in uv] if uv else '')
