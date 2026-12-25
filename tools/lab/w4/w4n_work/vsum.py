# vsum.py <pieces .wld folder> <world> <volume> : exact sum of a volume's corners against retail's average (times the count, by rcpss), and the triangles no drawn list or collision triangle shows
import sys,struct,math,collections; from fractions import Fraction as Fr
sys.path[:0]=['D:/unpasm-source/Output/meshwork/w5/py','D:/unpasm-source/Output/meshwork/a3w/work','D:/unpasm-source/Output/meshwork/a8w/py']; import wldsrc,wm,sse
d,w,v=sys.argv[1],sys.argv[2],int(sys.argv[3]); S=[s for s in wldsrc.load(d+'/'+w+'.wld') if s.name=='vol%02d'%v][0]
f=lambda b:struct.unpack('<3f',b); r=wm.load('D:/unpasm-source/Output/meshwork/wld/vol_ret/%s_v%03d.ape'%(w,v)); C=[]; T=[]
for k,m in enumerate(S.mats):
	two=m.raw[0:0]; 
	for z in range(m.num//3):
		P=[f(S.pos[i]) for i in S.ix[m.first+3*z:m.first+3*z+3]]; T.append((k,m.raw[8:24].split(b'\0')[0].decode(),m.fl&1,z,P)); C+=P
print(len(T),'triangles',len(C),'corners; bound sphere in the mesh:',[a for a in dir(r) if not a.startswith('_')])
key=lambda P:tuple(sorted(tuple(round(c,3) for c in p) for p in P)); D=collections.Counter()
for x in r.mats:
	for c in x.cl:
		for t in wm.tris(r,c): D[key([wm.pos(r,c.vb,i) for i in t])]+=1
CO=collections.Counter(key([wm.pos(r,c[4],j) for j in c[5:]]) for c in r.coll)
n=0
for k,t,u,z,P in T:
	q=key(P)
	if u:
		if CO[q]>0: CO[q]-=1; continue
	elif D[q]>0: D[q]-=1; continue
	n+=1; a,b=[[P[i][c]-P[0][c] for c in range(3)] for i in(1,2)]; ar=math.hypot(a[1]*b[2]-a[2]*b[1],a[2]*b[0]-a[0]*b[2],a[0]*b[1]-a[1]*b[0])/2
	print('not shown',k,t,'undrawn' if u else '',z,'area %.5g'%ar,['%.6f %.6f %.6f'%p for p in P])
print(n,'not shown')
ex=[sum(Fr(c[a]) for c in C) for a in range(3)]; print('mean',[float(e/len(C)) for e in ex])
if len(sys.argv)>4:
	W=[float(q) for q in sys.argv[4].split(',')]; rc=sse.rcp(float(len(C)))
	print('sum short of retail by',[float(Fr(W[a])/Fr(rc)-ex[a]) for a in range(3)],'one step of the average is',[float(math.ulp(W[a])*2**29/rc) for a in range(3)])
