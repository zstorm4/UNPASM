# apecmp.py <ours .ape> <art .ape (read only, evidence)> : drawn and undrawn triangles of an object mesh in both, by material; places compared to 1e-3
import sys,struct,collections; U=struct.unpack_from
def rd(p):
	a=open(p,'rb').read(); nB,nV,nL,nP,nO,nF,nS,nSh=U('<8H',a,32); o=132+nB*176+nL*228
	for i in range(nO): o+=112+U('<I',a,o+68)[0]
	o+=nF*44
	for i in range(nSh): o+=88+U('<I',a,o+68)[0]
	o+=nV*74792+nP*124; T=[]
	for s in range(nS):
		nm,nv,ni=U('<3I',a,o+20); o+=48; M=[a[o+i*1692:o+(i+1)*1692] for i in range(nm)]; o+=nm*1692; V=o; o+=nv*188; I=o; o+=ni*20
		for m in M:
			fi,n=U('<2I',m,1524); lod=U('<H',m,1660)[0]; fl=U('<I',m,1664)[0]
			for t in range(fi,fi+n,3): T.append((m[8:24].split(b'\0')[0].decode('latin1').lower(),fl,m[1591],lod,tuple(sorted(tuple(round(x,3) for x in U('<3f',a,V+188*U('<I',a,I+20*(t+k))[0])) for k in range(3)))))
	return nB,nL,T
if __name__=='__main__':
	R=[rd(p) for p in sys.argv[1:3]]
	for n,(b,l,T) in zip(('ours','art'),R): print(n,'bones',b,'lights',l,'tris',len(T),dict(collections.Counter((t[0],'fl%x/%x'%t[1:3],'lod%d'%t[3]) for t in T)))
	A,B=[collections.Counter(t[4] for t in r[2]) for r in R]; print('only ours',sum((A-B).values()),'only art',sum((B-A).values()))
	for n,X,T in (('ours',A-B,R[0][2]),('art',B-A,R[1][2])):
		c=collections.Counter(); 
		for t in T:
			if X[t[4]]>0: X[t[4]]-=1; c[t[0]+' fl%x/%x'%t[1:3]]+=1
		print('  only',n,dict(c))
