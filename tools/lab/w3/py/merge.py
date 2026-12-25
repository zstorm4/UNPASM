# merge.py <whole .wld> <parents tsv> <out .wld> <kind>...: pieces of one triangle still apart in a kind (shaders 18 and 31, which lmjoint -whole leaves) put together, the parent in the place of its first piece
import sys,struct,math; sys.path.insert(0,'D:/unpasm-source/Output/meshwork/w5/py'); import wldsrc
a,tsv,out=sys.argv[1:4]; f=open(a,'rb').read()
sub=lambda a,b:[a[c]-b[c] for c in range(3)]; crs=lambda a,b:[a[1]*b[2]-a[2]*b[1],a[2]*b[0]-a[0]*b[2],a[0]*b[1]-a[1]*b[0]]; dot=lambda a,b:sum(x*y for x,y in zip(a,b)); ln=lambda a:math.sqrt(dot(a,a))
PAR=[[list(map(float,q.split('\t')[0].split()))[3*i:3*i+3] for i in range(3)] for q in open(tsv) if q.strip()]
for K in map(int,[q for q in sys.argv[4:] if q!="-v"]):
	open('x/_m.wld','wb').write(f); s=wldsrc.load('x/_m.wld')[0]; t=s.mats[K]; I=[s.ix[t.first+3*z:t.first+3*z+3] for z in range(t.num//3)]; T=[[struct.unpack('<3f',s.pos[i]) for i in q] for q in I]; dead={}; new={}
	box=[([min(p[c] for p in q) for c in range(3)],[max(p[c] for p in q) for c in range(3)]) for q in T]
	for P in PAR:
		n=crs(sub(P[1],P[0]),sub(P[2],P[0])); A=ln(n); 
		if A<1e-9: continue
		u=[c/A for c in n]; lo=[min(p[c] for p in P)-.01 for c in range(3)]; hi=[max(p[c] for p in P)+.01 for c in range(3)]; G=[]
		for z,q in enumerate(T):
			if z in dead or any(box[z][0][c]<lo[c] or box[z][1][c]>hi[c] for c in range(3)): continue
			m=crs(sub(q[1],q[0]),sub(q[2],q[0])); 
			if dot(m,u)<.98*ln(m) or any(abs(dot(sub(p,P[0]),u))>.01 for p in q): continue
			if all(dot(crs(sub(P[(e+1)%3],P[e]),sub(p,P[e])),u)>-.02*ln(sub(P[(e+1)%3],P[e])) for p in q for e in range(3)): G.append((z,ln(m)))
		if len(G)>=2 and "-v" in sys.argv: print(P,G,A)
		if len(G)<2 or abs(sum(g[1] for g in G)-A)>.01*A: continue
		V=[]
		for p in P:
			c=[i for z,_ in G for i in I[z] if math.dist(struct.unpack('<3f',s.pos[i]),p)<.002]
			if not c: c=[i for q in I for i in q if math.dist(struct.unpack("<3f",s.pos[i]),p)<.0005]
			if not c: break
			V.append(c[0])
		if len(V)<3: print('no corner',P); continue
		z0=min(z for z,_ in G); new[z0]=V
		for z,_ in G:
			if z!=z0: dead[z]=1
			else: dead[z]=0
	keep=[new.get(z,I[z]) for z in range(len(I)) if not dead.get(z)]
	base=s.voff+188*s.nv; r=lambda i:struct.pack('<I',i)+f[base+20*t.first+4:base+20*t.first+20]
	g=bytearray(f[:base+20*t.first])+b''.join(r(i) for q in keep for i in q)+f[base+20*(t.first+t.num):]; d=t.num-3*len(keep)
	for m,q in enumerate(s.mats):
		if m==K: struct.pack_into('<I',g,q.off+1528,3*len(keep))
		elif q.first>t.first: struct.pack_into('<I',g,q.off+1524,q.first-d)
	h=s.mats[0].off-48; m_,v_,x_=struct.unpack_from('<3I',g,h+20); struct.pack_into('<3I',g,h+20,m_,v_,x_-d); struct.pack_into('<I',g,8,len(g)); f=bytes(g)
	print('kind',K,len(I),'->',len(keep),len(new),'parents')
open(out,'wb').write(f); wldsrc.load(out)
