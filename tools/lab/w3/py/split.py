# split.py <whole .wld> <pieces .wld> <out .wld> <kind>.<item>@x,y,z ... : a triangle taken as two, parted at a cut's vertex on one of its edges (the art had a vertex there: the lists of the volumes ask for its pieces apart)
import sys,struct,math; sys.path.insert(0,'D:/unpasm-source/Output/meshwork/w5/py'); import wldsrc
a,pc,out=sys.argv[1:4]; U=struct.unpack_from
def split(f,k,z,V,rec):
	open('x/_s.wld','wb').write(f); s=wldsrc.load('x/_s.wld')[0]; t=s.mats[k]; n=t.first+3*z; ix=s.ix[n:n+3]; P=[struct.unpack('<3f',s.pos[i]) for i in ix]
	def off(e):
		p,q=P[e],P[(e+1)%3]; d=[q[c]-p[c] for c in range(3)]; w=[V[c]-p[c] for c in range(3)]; u=sum(x*y for x,y in zip(d,w))/sum(x*x for x in d); return math.dist(V,[p[c]+u*d[c] for c in range(3)])
	e=min(range(3),key=off); print(k,z,'edge',e,'off by %.4f'%off(e)); v=s.nv; p,q,o=ix[e],ix[(e+1)%3],ix[(e+2)%3]
	# (each begins where the triangle's own first corner is, or at the new vertex)
	T=[[v,o,p],[v,q,o]]; b=ix[0]
	T=[t_ if 'v' in ST else (t_[t_.index(b):]+t_[:t_.index(b)] if b in t_ else t_) for t_ in T]
	f=bytearray(f); base=s.voff+188*s.nv; r=lambda i:struct.pack('<I',i)+bytes(f[base+20*n+4:base+20*n+20])
	new=b''.join(r(i) for t_ in T for i in t_); f[base+20*n:base+20*n+60]=new; f[base:base]=rec
	for m,q_ in enumerate(s.mats):
		if m==k: struct.pack_into('<I',f,q_.off+1528,q_.num+3)
		elif q_.first>t.first or (q_.first==t.first and m>k): struct.pack_into('<I',f,q_.off+1524,q_.first+3)
	h=s.mats[0].off-48; m_,v_,x_=U('<3I',f,h+20); struct.pack_into('<3I',f,h+20,m_,v_+1,x_+3); struct.pack_into('<I',f,8,len(f)); return bytes(f)
Pc=wldsrc.load(pc); f=open(a,'rb').read(); J=[]; ST=''
for q in sys.argv[4:]:
	if q.startswith('-'): ST=q; continue
	k,r=q.split('.',1); z,v=r.split('@'); J.append((int(k),int(z),[float(c) for c in v.split(',')]))
nm=lambda t:t.raw[8:24]
s0=wldsrc.load(a)[0]
for k,z,v in sorted(J,key=lambda j:(j[0],-j[1])):
	best=None
	for s in Pc:
		if s.name=='kinds': continue
		for t in s.mats:
			if nm(t)!=nm(s0.mats[k]): continue
			for i in set(s.ix[t.first:t.first+t.num]):
				d=math.dist(struct.unpack('<3f',s.pos[i]),v)
				if best is None or d<best[0]: best=(d,s.a[s.voff+188*i:s.voff+188*i+188],s.name)
	print('vertex',best[0],best[2]); V=struct.unpack('<3f',best[1][:12]); f=split(f,k,z,V,best[1])
open(out,'wb').write(f); wldsrc.load(out)
