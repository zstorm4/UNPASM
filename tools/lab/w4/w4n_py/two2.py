# two2.py <folder> <world> <list key> : the pieces of a two-sided list with the item each lies in and which side
import sys,struct,math; sys.path.insert(0,'D:/unpasm-source/Output/meshwork/w5/py'); import wldsrc
d,w,key=sys.argv[1:4]; A=wldsrc.load(d+'/'+w+'.wld')[0]; P=wldsrc.load('wl/'+d+'/'+w+'.wld')
F=lambda s,ix:[struct.unpack('<3f',s.pos[j]) for j in ix]; sub=lambda a,b:[a[i]-b[i] for i in range(3)]; crs=lambda a,b:[a[1]*b[2]-a[2]*b[1],a[2]*b[0]-a[0]*b[2],a[0]*b[1]-a[1]*b[0]]; dot=lambda a,b:sum(x*y for x,y in zip(a,b))
def inside(T,p):
	n=crs(sub(T[1],T[0]),sub(T[2],T[0])); l=math.sqrt(dot(n,n)) or 1; n=[x/l for x in n]
	return abs(dot(sub(p,T[0]),n))<.02 and all(dot(crs(sub(T[(i+1)%3],T[i]),sub(p,T[i])),n)/(math.dist(T[(i+1)%3],T[i]) or 1)>-.03 for i in range(3))
E=[l.split() for l in open('x/lo1.txt')]; E=[(int(a),int(b),int(c)) for a,b,c,k in E if k==key]; n0=0
for z,(si,mi,i) in enumerate(E):
	s=P[si]; m=s.mats[mi]; tex=m.raw[8:24]; q=F(s,s.ix[m.first+3*i:m.first+3*i+3]); nq=crs(sub(q[1],q[0]),sub(q[2],q[0])); r=[]
	for k,a in enumerate(A.mats):
		if a.raw[8:24]!=tex: continue
		for n in range(a.num//3):
			T=F(A,A.ix[a.first+3*n:a.first+3*n+3])
			if all(inside(T,p) for p in q): r.append('%d.%d%s'%(k,n,'f' if dot(crs(sub(T[1],T[0]),sub(T[2],T[0])),nq)>0 else 'b'))
	print(z,'piece',i,'items',' '.join(r),' '.join('(%.2f,%.2f,%.2f)'%p for p in q))
