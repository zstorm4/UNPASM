# coll2.py <vol folder tag> <mesh>: collision triangles in order, retail's and ours, where they differ
import sys; sys.path.insert(0,'D:/unpasm-source/Output/meshwork/a3w/work'); import wm
T,n=sys.argv[1:3]; W='D:/unpasm-source/Output/meshwork/wld/'
R=lambda m,c:[tuple(round(v,2) for v in wm.pos(m,c[4],i)) for i in c[5:]]
a,b=(wm.load(W+'vol_%s/we09multi09_v%s.ape'%(t,n)) for t in('ret',T)); k=0
for i,(x,y) in enumerate(zip(a.coll,b.coll)):
	p,q=R(a,x),R(b,y)
	if p!=q or x[:4]!=y[:4]:
		k+=1
		if k<9: print(i,'retail',x[:5],p,'\n     ours',y[:5],q)
print(k,'differ of',len(a.coll),len(b.coll))
