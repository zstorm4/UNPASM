import sys,struct,math,collections,itertools
exec(open('z_gf.py').read().split('S=[]')[0].replace('print(','(lambda *a:None)('))
S=[]
for x in m.mats: S.append([tuple(wm.pos(m,c.vb,i) for i in t) for c in x.cl for t in wm.tris(m,c)])
def rot(t): return min(t[j:]+t[:j] for j in range(3))
g=lambda x:struct.unpack('<f',struct.pack('<f',x))[0]
for si,x in enumerate(m.mats):
	T=S[si];W=set(rot(t) for t in T);V=set(p for t in T for p in t)
	want=struct.unpack('<3f',x.avg)
	ys=sorted(V,key=lambda p:-p[1]);R=[]
	top,bot=ys[0],ys[-1]
	rings=[sorted(ys[1+24*r:25+24*r],key=lambda p:math.atan2(p[2],p[0])) for r in range(11)]
	res=[]
	for flip in(0,1):
		a,b=(bot,top) if flip else (top,bot);RR=rings[::-1] if flip else rings
		for d in(1,-1):
			for s in range(24):
				Q=[[r[(s+d*k)%24] for k in range(24)] for r in RR]
				for diag in(0,1):
					F=[]
					for k in range(24): F.append((a,Q[0][k],Q[0][(k+1)%24]))
					for r in range(10):
						for k in range(24):
							na,nb,nc,nd=Q[r][k],Q[r+1][k],Q[r+1][(k+1)%24],Q[r][(k+1)%24]
							if diag==0: F.append((na,nb,nc));F.append((na,nc,nd))
							else: F.append((nb,nc,nd));F.append((nb,nd,na))
					for k in range(24): F.append((b,Q[10][(k+1)%24],Q[10][k]))
					for rv in(0,1):
						FF=F if not rv else [(t[1],t[0],t[2]) for t in F]
						n=sum(rot(t) in W for t in FF)
						if n==528: res.append((flip,d,s,diag,rv,FF))
	print('material',si,'grids that fit',len(res))
	for perm in range(3):
		hits=[]
		for (flip,d,s,diag,rv,FF) in res:
			sm=[0.0]*3
			for t in FF:
				for p in t[perm:]+t[:perm]: sm=[g(sm[0]+p[0]),g(sm[1]+p[1]),g(sm[2]+p[2])]
			inv=g(1.0/1584);av=[g(q*inv) for q in sm]
			hits.append((sum(abs(av[k]-want[k])*1e7 for k in range(3)),sum(av[k]==want[k] for k in range(3)),flip,d,s,diag,rv,av))
		hits.sort(key=lambda h:(-h[1],h[0]));print(perm,[h[:7] for h in hits[:3]])
	print(want)
