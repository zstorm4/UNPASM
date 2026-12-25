# undkeys.py <UN dump> <whole .wld> <kind> <lx,ly,lz> <touch file> <first world index> <vol:place,...> <out order>: an order of the undrawn kind with each volume's two groups (towards the sun / away,
# MLSegment AddMaterialTris, 4 or more away) in retail's vertex and packet order, and the last triangle that touches a volume at the place its key asks
import sys,random; src=open('py/undsolve.py').read(); A=sys.argv; sys.argv=A[:4]; exec(src[:src.index('# constraints between')])
L=[float(v) for v in A[4].split(',')]; to={}
for l in open(A[5]):
	q=l.rstrip('\n').split('\t')
	if q[0]=='TOUCH' and 0<=int(q[1])-int(A[6])<N: to[int(q[1])-int(A[6])]=set(map(int,q[5].split()))
want={int(a.split(':')[0]):int(a.split(':')[1]) for a in A[7].split(',')}
B=collections.defaultdict(set); P={n:{} for n in range(N)}; nx0={}
for g,(U,own) in vols.items():
	aw=[dot(nrm(u[4]),L)>=0 for u in U]		# (the winding of the dump: these are pasm's towards)
	tow=[dot(nrm(u[4]),L)>=0 for u in U]
	if tow.count(False)<4: tow=[True]*len(U)
	for s2 in (True,False):
		X=[(u,o) for u,o,t in zip(U,own,tow) if t==s2]
		if not X: continue
		G2=(g,s2); vs=[v for u,_ in X for v in u[3]]; nx0[G2]=min(vs)
		pk=collections.defaultdict(list)
		for u,o in X:
			pk[u[1]].append((u[2],o)); P[o].setdefault(G2,set()).update(u[3])
		for Q in pk.values():
			Q.sort()
			for a in range(len(Q)):
				for b in range(a+1,len(Q)):
					if Q[a][1]!=Q[b][1]: B[Q[b][1]].add(Q[a][1])
# (the first use as plain before / after too: a's new numbers before b's)
	
for G2 in nx0:
	F={}
	for n in range(N):
		for v in P[n].get(G2,()): F.setdefault(v,set()).add(n)
	vs=sorted(F)
	for n in range(N):
		V=P[n].get(G2)
		if not V: continue
		for v in vs:
			if v<max(V) and len(F[v])==1 and n not in F[v]:
				# v's only user must have come before n's highest number is first used, if n alone uses its highest
				if len(F[max(V)])==1: B[n]|=F[v]
import os
for q in os.environ.get('CHAIN','').split(';'):
	q=[int(v) for v in q.split()]
	for a,b in zip(q,q[1:]): B[b].add(a)
def can(n,nxt):
	for g,V in P[n].items():
		new=sorted(v for v in V if v>=nxt[g])
		if new and new!=list(range(nxt[g],nxt[g]+len(new))): return False
	return True
# checks of a full order
def keys(O): return {v:max((i for i,n in enumerate(O) if v in to[n]),default=-1) for v in want}
def ok(O):
	d=set(); nxt=dict(nx0); bad=0
	for n in O:
		if not B[n]<=d or not can(n,nxt): bad+=1
		d.add(n)
		for g,V in P[n].items(): nxt[g]=max(nxt[g],max(V)+1)
	return bad
O=list(range(N)); print('now: wrong',ok(O),'keys',keys(O),'want',want)
def cost(O): k=keys(O); return ok(O)*20+sum(abs(k[v]-want[v]) for v in want)
best=(cost(O),O)
for r in range(20):
	random.seed(r); cur=list(range(N)); c=cost(cur)
	for t in range(40000):
		m=list(cur); a=random.randrange(N); l=random.choice((1,1,2,2,4,6)); x=m[a:a+l]; del m[a:a+l]; b=random.randrange(len(m)+1); m[b:b]=x; q=cost(m)
		if q<=c or random.random()<math.exp((c-q)/(1.5*(1-t/40000)+.05)): cur,c=m,q
		if c==0: break
	print('run',r,c,t); 
	if c<best[0]: best=(c,cur)
	if c==0: break
# (then as few breaks of the order it had as can be)
br=lambda O:sum(b!=a+1 for a,b in zip(O,O[1:]))
if best[0]==0:
	good=best[1]; gb=br(good)
	for r in range(int(A[9]) if len(A)>9 else 6):
		random.seed(100+r); cur=list(good); c=cost(cur)*4+br(cur)
		for t in range(60000):
			m=list(cur); a=random.randrange(N)
			# (whole runs moved)
			if random.random()<.6:
				while a and m[a]==m[a-1]+1: a-=1
				l=1
				while a+l<N and m[a+l]==m[a+l-1]+1: l+=1
			else: l=random.choice((1,2,3,4,6))
			x=m[a:a+l]; del m[a:a+l]; b=random.randrange(len(m)+1); m[b:b]=x; k=cost(m); q=k*4+br(m)
			if q<=c or random.random()<math.exp((c-q)/(2.5*(1-t/60000)+.05)):
				cur,c=m,q
				if k==0 and br(cur)<gb: good,gb=list(cur),br(cur)
		print('breaks',r,gb,flush=True)
	best=(0,good)
print(best); open(A[8],'w').write(' '.join(map(str,best[1])))
