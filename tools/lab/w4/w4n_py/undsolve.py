# undsolve.py <UN dump> <recovered whole .wld> <kind>: an order (and first corners) of the kind's whole triangles that every volume's collision data allows: packets in order, own vertices numbered as first used
import sys,struct,math,collections,random; sys.path.insert(0,'D:/unpasm-source/Output/meshwork/w5/py'); import wldsrc
dump,wf,k=sys.argv[1],sys.argv[2],int(sys.argv[3]); s=wldsrc.load(wf)[0]; m=s.mats[k]; N=m.num//3
W=[[struct.unpack('<3f',s.pos[i]) for i in s.ix[m.first+3*n:m.first+3*n+3]] for n in range(N)]
sub=lambda a,b:[a[i]-b[i] for i in range(3)]; crs=lambda a,b:[a[1]*b[2]-a[2]*b[1],a[2]*b[0]-a[0]*b[2],a[0]*b[1]-a[1]*b[0]]; dot=lambda a,b:sum(x*y for x,y in zip(a,b))
def inside(T,p):
	n=crs(sub(T[1],T[0]),sub(T[2],T[0])); l=math.sqrt(dot(n,n)) or 1; n=[x/l for x in n]
	if abs(dot(sub(p,T[0]),n))>.02: return False
	for i in range(3):
		e=sub(T[(i+1)%3],T[i]); q=crs(e,sub(p,T[i])); el=math.sqrt(dot(e,e))
		if dot(q,n)/el<-.03: return False
	return True
def nrm(P): return crs(sub(P[1],P[0]),sub(P[2],P[0]))
G=collections.defaultdict(list)
for l in open(dump):
	if not l.startswith('UN\t'): continue
	q=l.rstrip('\n').split('\t'); x=[float(v) for v in q[8].split()]; P=[x[i:i+3] for i in(0,3,6)]; G[(q[1],q[2])].append((int(q[4]),int(q[5]),int(q[6]),[int(v) for v in q[7].split()],P))
vols={}
for g,U in G.items():
	own=[]
	for u in U:
		c=[n for n in range(N) if all(inside(W[n],p) for p in u[4]) and dot(nrm(W[n]),nrm(u[4]))>0]
		own.append(c[0] if c else -1)
	if sum(o>=0 for o in own)>len(U)*.6: vols[g]=(U,own)
print('volumes',{g:(len(U),own.count(-1)) for g,(U,own) in vols.items()})
# constraints between whole triangles: packets
B=collections.defaultdict(set)
for g,(U,own) in vols.items():
	pk=collections.defaultdict(list)
	for u,o in zip(U,own): pk[u[1]].append((u[2],o))
	for L in pk.values():
		L.sort()
		for a in range(len(L)):
			for b in range(a+1,len(L)):
				if L[a][1]!=L[b][1] and L[a][1]>=0 and L[b][1]>=0: B[L[b][1]].add(L[a][1])
# first use: whole n may come only if in every volume its pieces' own vertices bring in just the next numbers
P={n:{} for n in range(N)}
for g,(U,own) in vols.items():
	for u,o in zip(U,own):
		if o>=0: P[o].setdefault(g,set()).update(v for v in u[3] if v>=0)
def can(n,nxt):
	for g,V in P[n].items():
		new=sorted(v for v in V if v>=nxt[g])
		if new and new!=list(range(nxt[g],nxt[g]+len(new))): return False
	return True
import os; SEED=int(os.environ.get('SEED','0')); PR=float(os.environ.get('PR','.1')); random.seed(SEED)
sys.setrecursionlimit(9999); best=[]; steps=0
def go(done,order,nxt):
	global best,steps
	steps+=1
	if len(order)>len(best): best=list(order)
	if len(order)==N: return True
	if steps>200000: return False
	C=[n for n in range(N) if n not in done and B[n]<=done and can(n,nxt)]
	last=order[-1] if order else -1; C.sort(key=lambda n:(n<last,n)) if 0 else None
	if SEED and len(C)>1 and random.random()<PR: random.shuffle(C)
	for n in C[:3]:
		nx=dict(nxt)
		for g,V in P[n].items(): nx[g]=max([nx[g]]+[v+1 for v in V])
		done.add(n); order.append(n)
		if go(done,order,nx): return True
		order.pop(); done.discard(n)
	return False
ok=go(set(),[],{g:0 for g in vols}); print(ok,steps,best)
if not ok:
	d=set(best); nxt={g:0 for g in vols}
	for n in best:
		for g,V in P[n].items(): nxt[g]=max([nxt[g]]+[v+1 for v in V])
	print('left',[(n,sorted(B[n]-d),{g:sorted(v for v in V if v>=nxt[g]) for g,V in P[n].items()}) for n in range(N) if n not in d][int(sys.argv[4]) if len(sys.argv)>4 else 0:][:12],nxt)
