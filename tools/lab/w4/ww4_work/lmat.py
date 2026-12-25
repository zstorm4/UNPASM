# lmat.py <mesh> <x0,y0,x1,y1> [tag]: retail's triangles whose lightmap place meets a box of texels
import sys,struct
sys.path.insert(0,'D:/unpasm-source/Output/meshwork/a3w/work'); import wm
n=sys.argv[1]; X=[float(v) for v in sys.argv[2].split(',')]; W,H=[int(v) for v in sys.argv[3].split('x')]; T=sys.argv[4] if len(sys.argv)>4 else 'ret'
r=wm.load('D:/unpasm-source/Output/meshwork/wld/vol_%s/%s.ape'%(T,n))
for mi,x in enumerate(r.mats):
	if not x.lms: continue
	for ci,c in enumerate(x.cl):
		v=r.vbs[c.vb]
		if not v['lmc']: continue
		for ti,t in enumerate(wm.tris(r,c)):
			q=[struct.unpack_from('<2f',r.a,v['lmo']+i*8*v['lmc']) for i in t]; u=[a[0]*W for a in q]; w=[a[1]*H for a in q]
			if max(u)<X[0] or min(u)>X[2] or max(w)<X[1] or min(w)>X[3]: continue
			print(mi,ci,ti,x.layers,'%.1f..%.1f %.1f..%.1f'%(min(u),max(u),min(w),max(w)),[tuple(round(z,1) for z in wm.pos(r,c.vb,i)) for i in t])
