# walkcut.py <cut .wld> <whole source .wld> <out walk.csv> : awalk2's table from the cut lists, each volume's materials in pasm's own order (kinds by first appearance over the whole source, KongDef.cpp FindMaterial)
import sys,struct; U=struct.unpack_from
def segs(p):
	a=open(p,'rb').read(); nB,nV,nL,nP,nO,nF,nS,nSh=U('<8H',a,32); o=132+nB*176+nL*228
	for i in range(nO): o+=112+U('<I',a,o+68)[0]
	o+=nF*44
	for i in range(nSh): o+=88+U('<I',a,o+68)[0]
	o+=nV*74792+nP*124; R=[]
	for s in range(nS):
		n=a[o:o+16].split(b'\0')[0].decode(); nm,nv,ni=U('<3I',a,o+20); o+=48; M=[a[o+i*1692:o+(i+1)*1692] for i in range(nm)]; o+=nm*1692; V=o; o+=nv*188; I=o; o+=ni*20
		R.append((n,M,V,I))
	return a,R
def key(m,lm=True):
	b=bytearray(m); nl=U('<I',m,0)[0]; b[1524:1532]=b'\0'*8; b[1660:1662]=b'\0\0'; b[1668:1692]=b'\0'*24
	for l in range(4):
		q=4+380*l; 
		for t in range(8,10): b[q+4+16*t:q+20+16*t]=b'\0'*16
		if l>=nl: b[q:q+380]=b'\0'*380
	return bytes(b)
a,W=segs(sys.argv[2]); K={}; T2={2,5,8,16,18,20,21,22,23,29,30,31}
for n,M,V,I in W:
	for m in M: K.setdefault(key(m),len(K))
c,S=segs(sys.argv[1]); KS=[x for x in S if x[0]=='kinds']
if KS: K={}; [K.setdefault(key(m),len(K)) for m in KS[0][1]]; S=[x for x in S if x[0]!='kinds']
miss=0; out=open(sys.argv[3],'w'); out.write('place,seg,mtl,tex,flags,two,shader,x0,y0,z0,x1,y1,z1,x2,y2,z2,nx0,ny0,nz0,nx1,ny1,nz1,nx2,ny2,nz2\n'); p=0
S=sorted(S,key=lambda s:int(s[0][3:]) if s[0].startswith('vol') and s[0][3:].isdigit() else 999)
moved=0
for si,(n,M,V,I) in enumerate(S):
	r=[]
	for i,m in enumerate(M):
		k=K.get(key(m))
		if k is None:
			miss+=1; k=1e6+i; '-v' in sys.argv and print('  no kind',n,i,m[8:24].split(b'\0')[0],'%x'%U('<I',m,1664)[0],U('<I',m,1528)[0]//3)
		r.append((k,i,m))
	q=[]
	for x in sorted(r,key=lambda x:x[:2]):
		sh=U('<i',x[2],1540)[0]; od=U('<I',x[2],1536)[0]; tr=sh in T2; i=next((i for i,y in enumerate(q) if ((y[3] and od>y[4]) if tr else (y[3] or od>y[4]))),len(q)); q.insert(i,x+(tr,od))
	q=[x[:3] for x in q]; moved+=[x[1] for x in q]!=list(range(len(q)))
	for k,i,m in q:
		fi,ni=U('<2I',m,1524)
		for t in range(fi,fi+ni,3):
			v=[U('<6f',c,V+188*U('<I',c,I+20*(t+z))[0]) for z in range(3)]
			out.write(','.join([str(p),str(si),str(i),m[8:24].split(b'\0')[0].decode('latin1').lower() or '-',str(U('<I',m,1664)[0]|m[1591]),str(m[4+4+160+1+4]),str(U('<i',m,1540)[0])]+['%.9g'%x for z in v for x in z[:3]]+['%.9g'%x for z in v for x in z[3:]])+'\n'); p+=1
print('kinds',len(K),'materials without a kind',miss,'volumes whose order changed',moved,'of',len(S),'triangles',p)
if '-k' in sys.argv:
	v=sys.argv[sys.argv.index('-k')+1]
	for n,M,V,I in S:
		if n==v:
			for i,m in enumerate(M): print(n,i,m[8:24].split(b'\0')[0].decode(),'kind',K.get(key(m)),U('<I',m,1528)[0]//3)
	for n,M,V,I in W:
		for i,m in enumerate(M):
			if b'con06' in m[8:24] or b'rust2' in m[8:24]: print('whole',n,i,m[8:24].split(b'\0')[0].decode(),'kind',K[key(m)],U('<I',m,1528)[0]//3)
