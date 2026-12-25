# coll.py <tag> <mesh>: collision triangles only one of the two has, by corners
import sys,collections
sys.path.insert(0,'D:/unpasm-source/Output/meshwork/a3w/work'); import wm
T,n=sys.argv[1:3]; W='D:/unpasm-source/Output/meshwork/wld/'
def S(t0):
	m=wm.load(W+'vol_%s/%s.ape'%(t0,n)); return collections.Counter((c[2],tuple(sorted(tuple(round(v,2) for v in wm.pos(m,c[4],i)) for i in c[5:]))) for c in m.coll)
a,b=S('ret'),S(T); print(sum(a.values()),sum(b.values()))
for k in (a-b): print('only retail',k)
for k in (b-a): print('only ours  ',k)
