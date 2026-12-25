p='D:/unpasm-source/Output/meshwork/w3m/py/sibput2.py'; s=open(p).read()
i=s.index("a,b,deg,mv,out="); j=s.index("q=lambda p"); s=s[:i]+"a,b,deg,mv,out=sys.argv[1:6]\n"+s[j:]		# (b = file@deg@move+file@deg@move...)
i=s.index("for i,x in enumerate(tris(b)):"); j=s.index("def corners(")
s=s[:i]+'''for no,bb in enumerate(b.split('+')):
	g,d,m=bb.split('@'); m=[float(x) for x in m.split(',')]; A=math.radians(float(d)); co,si=math.cos(A),math.sin(A)
	move=lambda p:(p[0]*co+p[2]*si+m[0],p[1]+m[1],-p[0]*si+p[2]*co+m[2])
	for x in tris(g):
		T=[move(p) for p in x[4]]; i=len(SB); SB.append((x[0],x[2]+1000*no,x[3],T,x[5]))
		for r in range(3): C[(x[0],q(T[r]))].append((i,r))
'''+s[j:]
open(p,'w').write(s)
s=open('D:/unpasm-source/Output/meshwork/w3m/py/greedy3.py').read().replace("'py/sibput.py'","'py/sibput2.py'").replace("sib,deg,mv,far,out=sys.argv[1:8]","sib,far,out=sys.argv[1:6]; deg=mv='-'").replace("len(sys.argv)>8","len(sys.argv)>6").replace("sys.argv[8]","sys.argv[6]")
open('D:/unpasm-source/Output/meshwork/w3m/py/greedy4.py','w').write(s)
