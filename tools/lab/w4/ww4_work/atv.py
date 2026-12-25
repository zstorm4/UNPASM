import sys,struct
sys.path.insert(0,'D:/unpasm-source/Output/meshwork/a3w/work'); import wm
n,X=sys.argv[1],[float(v) for v in sys.argv[2].split(',')]
r=wm.load('D:/unpasm-source/Output/meshwork/wld/vol_ret/%s.ape'%n)
for mi,x in enumerate(r.mats):
	for ci,c in enumerate(x.cl):
		v=r.vbs[c.vb]
		for ti,t in enumerate(wm.tris(r,c)):
			for i in t:
				if sum(abs(a-b) for a,b in zip(wm.pos(r,c.vb,i),X))<.02:
					b=r.a[v['o']+i*v['st']:v['o']+(i+1)*v['st']]; print(mi,ci,ti,'v',i,[round(z,4) for z in struct.unpack_from('<3f',b,12)],b[24:28].hex(),[tuple(round(z,1) for z in wm.pos(r,c.vb,q)) for q in t])
