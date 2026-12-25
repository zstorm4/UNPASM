# twofix.py <in .wld> <out .wld> <kind>:del=a,b:flip=c-d,e:move=x>y ... : items of a kind taken out, turned to their back (first two corners swapped, normals the other way), or put before item y (numbers of the input)
import sys,struct; sys.path.insert(0,'D:/unpasm-source/Output/meshwork/w5/py'); import wldsrc
a,o=sys.argv[1:3]; s=wldsrc.load(a)[0]; f=bytearray(open(a,'rb').read()); base=s.voff+188*s.nv
rg=lambda t:[n for q in t.split(',') for n in (range(int(q.split('-')[0]),int(q.split('-')[-1])+1))]
for spec in sys.argv[3:]:
	q=spec.split(':'); k=int(q[0]); m=s.mats[k]; N=m.num//3; O=list(range(N)); I=[s.ix[m.first+3*n:m.first+3*n+3] for n in range(N)]; D=[]
	for c in q[1:]:
		c,v=c.split('=')
		if c=='del': D=rg(v)
		if c=='flip':
			for n in rg(v):
				I[n]=[I[n][1],I[n][0],I[n][2]]
				for j in I[n]:
					p=s.voff+188*j+12; x=struct.unpack_from('<3f',f,p); struct.pack_into('<3f',f,p,*[-y for y in x])
		if c=='move':
			x,y=v.split('>'); X=rg(x); O=[n for n in O if n not in X]; p=O.index(int(y)) if int(y)<N else len(O); O[p:p]=X
	O=[n for n in O if n not in D]+D
	for z,n in enumerate(O):
		for e in range(3): struct.pack_into('<I',f,base+20*(m.first+3*z+e),I[n][e])
	if D:
		# (the material's count of indices, just after its first)
		p=f.find(m.raw); pat=struct.pack('<II',m.first,m.num); r=bytes(m.raw).find(pat); assert p>0 and r>=0 and bytes(m.raw).count(pat)==1,(p,r); struct.pack_into('<I',f,p+r+4,m.num-3*len(D))
	print('kind',k,N,'->',N-len(D))
open(o,'wb').write(f)
