# is retail's basis CalculateTangentSpace of the compiled triangle itself?  counts by corner turn, and what the rest are
import sys,glob,os,collections,struct,math
sys.path.insert(0,'D:/unpasm-source/Output/meshwork/a3w/work')
import wm
f32=lambda x:struct.unpack('<f',struct.pack('<f',x))[0]
def face(P):
	a=[f32(P[1][k]-P[0][k]) for k in range(3)];b=[f32(P[2][k]-P[0][k]) for k in range(3)]
	n=[a[1]*b[2]-a[2]*b[1],a[2]*b[0]-a[0]*b[2],a[0]*b[1]-a[1]*b[0]]
	m=math.sqrt(sum(x*x for x in n))
	return [f32(x/m) for x in n] if m else [0,1,0]
def unit(v):
	m=f32(math.sqrt(f32(v[0]*v[0]+v[1]*v[1]+v[2]*v[2])))
	if m<1e-5: return None
	i=f32(1.0/m);return [f32(x*i) for x in v]
def tb(P,T,n):
	u1=f32(T[1][0]-T[0][0]);u2=f32(T[2][0]-T[0][0]);v1=f32(T[1][1]-T[0][1]);v2=f32(T[2][1]-T[0][1])
	if (u1==0 and u2==0) or (v1==0 and v2==0): return [1.,0.,0.],[0.,0.,1.]
	a=[f32(P[1][k]-P[0][k]) for k in range(3)];b=[f32(P[2][k]-P[0][k]) for k in range(3)]
	inv=lambda x:1.0/x if x else 0.0
	def dirn(A,B):
		d=[A*a[k]+B*b[k] for k in range(3)];s=math.sqrt(sum(x*x for x in d));q=1.0/s if s else 1.0;return [x*q for x in d]
	du=dirn(0.0 if abs(v2)<1e-5 else inv(u1-v1*u2/v2),0.0 if abs(v1)<1e-5 else inv(u2-v2*u1/v1))
	dv=dirn(0.0 if abs(u2)<1e-5 else inv(v1-u1*v2/u2),0.0 if abs(u1)<1e-5 else inv(v2-u2*v1/u1))
	def proj(d):
		t=sum(d[k]*n[k] for k in range(3));w=[f32(d[k]-t*n[k]) for k in range(3)];s=math.sqrt(sum(x*x for x in w));q=1.0/s if s else 1.0
		return [f32(x*q) for x in w]
	return proj(du),proj(dv)
if __name__=='__main__':
	for p in sorted(sum((glob.glob('ret/'+w+'*.ape') for w in sys.argv[1:]),[])):
		m=wm.load(p);c=collections.Counter()
		for x in m.mats:
			for k in x.cl:
				v=m.vbs[k.vb]
				if not v['bas'] or v['inf'] not in wm.VT: continue
				o=wm.VT[v['inf']][2]
				for t in wm.tris(m,k):
					P=[wm.pos(m,k.vb,i) for i in t];T=[struct.unpack_from('<2f',m.a,v['o']+i*v['st']+o) for i in t]
					R=[struct.unpack_from('<6f',m.a,v['bas']+24*i) for i in t]
					best=9;r0=-1
					for r in range(3):
						Q=P[r:]+P[:r];U=T[r:]+T[:r];n=face(Q);A,B=tb(Q,U,n);A=unit(A);B=unit(B)
						if not A or not B: continue
						for w,G in enumerate((A+B,B+A)):
							e=max(abs(G[i]-R[0][i]) for i in range(6))
							if e<best: best=e;r0=(r,w)
					c['exact %s'%(r0,) if best==0 else '<1e-6' if best<1e-6 else '<1e-5' if best<1e-5 else '<1e-3' if best<1e-3 else 'far']+=1
		if c: print(os.path.basename(p),dict(c))
