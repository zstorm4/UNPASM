import sys,struct
src=open('py/artdiff.py').read().replace('\nmain()\n','\n');exec(src)
A,B=sys.argv[1:3];SZ=sizes(A);a=rd(A);SZ=sizes(B);b=rd(B)
for s,(x,y) in enumerate(zip(a,b)):
	print('seg',s,'verts same',x[3]==y[3],'mats same',x[2]==y[2])
	for m in x[2]:
		f,n=struct.unpack_from('<2I',m,1524);p=[tuple(x[4][f+i:f+i+3]) for i in range(0,n,3)];q=[tuple(y[4][f+i:f+i+3]) for i in range(0,n,3)]
		d=[i for i in range(len(p)) if p[i]!=q[i]];r=lambda t:min(t[j:]+t[:j] for j in range(3))
		print('  ',m[8:24].split(b'\0')[0],n//3,'places other',len(d),'other face',sum(r(p[i])!=r(q[i]) for i in d),'same set',sorted(map(r,p))==sorted(map(r,q)),[(i,p[i],q[i]) for i in d[:6]])
