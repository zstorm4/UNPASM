# vertex numbers of the undrawn (or all) collision triangles near a place, retail's mesh
import sys; sys.path.insert(0,'D:/unpasm-source/Output/meshwork/a3w/work'); import wm
T,n,lo,hi=sys.argv[1],sys.argv[2],int(sys.argv[3]),int(sys.argv[4]); m=wm.load('D:/unpasm-source/Output/meshwork/wld/vol_%s/%s.ape'%(T,n))
for i,c in enumerate(m.coll):
	if any(lo<=v<=hi for v in c[5:]): print(i,c,[tuple(round(v,1) for v in wm.pos(m,c[4],j)) for j in c[5:]])
