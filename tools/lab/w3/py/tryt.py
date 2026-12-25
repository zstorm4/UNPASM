# tryt.py <whole .wld> <sib .wld> <deg> <mx,my,mz> : geomatch's transform read all four ways, triangles found
import sys,math,collections; sys.path.insert(0,'D:/unpasm-source/Output/meshwork/w3m/py'); from sib import *
a,b,d,m=sys.argv[1:5]; d=float(d); m=[float(x) for x in m.split(',')]
A=[(x[0],x[4]) for x in tris(a)]; B=[(x[0],x[4]) for x in tris(b)]
q=lambda p:tuple(round(c*2) for c in p); cen=lambda T:[sum(p[k] for p in T)/3 for k in range(3)]
S=set((t,)+tuple(round(c) for c in cen(T)) for t,T in A)
def rot(p,g): g=math.radians(g); c,s=math.cos(g),math.sin(g); return (p[0]*c+p[2]*s,p[1],-p[0]*s+p[2]*c)
for g in (d,-d):
	inv=[-x for x in rot(m,g)]
	for nm,mv in (('m',m),('inv',inv)):
		n=0
		for t,T in B:
			c=rot(cen(T),g); c=[c[k]+mv[k] for k in range(3)]
			import itertools
			n+=any((t,round(c[0]+x),round(c[1]+y),round(c[2]+z)) in S for x in (-.3,.3) for y in (-.3,.3) for z in (-.3,.3))
		print('%s@%g@%s'%(b.split('/')[-1],g,','.join('%.2f'%x for x in mv)),n,'of',len(B),nm)
