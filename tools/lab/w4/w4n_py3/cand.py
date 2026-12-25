# cand.py : every triangle of a whole world against the campaign sibling's, in place, in copies of its objects (any turn), and by texture coordinates; one to one, texture coordinates first
import sys,os,math,itertools,collections,pickle,hashlib; W='D:/unpasm-source/Output/meshwork/w4n/'; sys.path[:0]=[W+'py3','D:/unpasm-source/Output/meshwork/w5/py']
from sib import *; import clones
def load_sib(b):
	SB=[]
	for no,bb in enumerate(b.split('+')):
		g,d,m=bb.split('@'); m=[float(x) for x in m.split(',')]; A=math.radians(float(d)); co,si=math.cos(A),math.sin(A); base=len(SB)
		for x in tris(g):
			T=[(p[0]*co+p[2]*si+m[0],p[1]+m[1],-p[0]*si+p[2]*co+m[2]) for p in x[4]]; SB.append((x[0],x[1]+1000*no,len(SB),T,x[5]))
	return SB
def uvd(U,V):
	# (how far the texture coordinates are apart: as they stand, and but for a whole tile)
	d=[(U[c][k]-V[c][k]) for c in range(3) for k in range(2)]; a=max(map(abs,d)); su,sv=round(d[0]),round(d[1]); b=max(abs(x-(sv if k%2 else su)) for k,x in enumerate(d)); return a,b
def match(wld,b,far=60,lone=6):
	SB=load_sib(b); A=list(tris(wld)); cf=W+'x/cl_%s.pkl'%hashlib.md5(b.encode()).hexdigest()[:8]
	G,CLS=pickle.load(open(cf,'rb')); by=collections.defaultdict(list)
	for x in SB: by[x[1]].append(x)
	TR=[(None,None,None)]+[(c[0],c[2],c[3]) for c in CLS]; C=collections.defaultdict(list); IT=[]
	for t,(ob,M,mv) in enumerate(TR):
		for x in (SB if ob is None else by[ob]):
			T=x[3] if ob is None else [clones.app(M,mv,p) for p in x[3]]; i=len(IT); IT.append((t,x[2],T,x[4],x[0],x[1]))
			C[(x[0],)+tuple(round(sum(p[c] for p in T)/3) for c in range(3))].append(i)
	cand=[]; 
	for n,x in enumerate(A):
		ce=[sum(p[c] for p in x[4])/3 for c in range(3)]; seen=set()
		for k in itertools.product(*[sorted({round(c-.3),round(c+.3)}) for c in ce]):
			for i in C.get((x[0],)+k,()):
				if i in seen: continue
				seen.add(i); T=IT[i][2]
				for r in range(3):
					e=max(math.dist(x[4][c],T[(c+r)%3]) for c in range(3))
					if e<.4:
						ua,ub=uvd(x[5],[IT[i][3][(c+r)%3] for c in range(3)]); cand.append((ua>.02,ub>.02,IT[i][0],round(e,1),n,i,r))
	cand.sort(); got={}; used=set()
	for ua,ub,t,e,n,i,r in cand:
		if n in got or i in used: continue
		got[n]=(t,IT[i][1],r,'=' if not ua else '~' if not ub else 'g',IT[i][5]); used.add(i)
	# (corners moved: the texture coordinates alone, the nearest, only in an object and copy that is here already)
	here=collections.Counter((v[0],v[4]) for v in got.values()); UV=collections.defaultdict(list); uk=lambda U:tuple(round(v*50) for p in U for v in p)
	for i,I in enumerate(IT):
		if i not in used and here[(I[0],I[5])]>=lone:
			for r in range(3): UV[(I[4],uk([I[3][(c+r)%3] for c in range(3)]))].append((i,r))
	h=[]
	for n,x in enumerate(A):
		if n in got: continue
		for i,r in UV.get((x[0],uk(x[5])),()):
			e=sum(math.dist(x[4][c],IT[i][2][(c+r)%3]) for c in range(3))/3
			if e<far: h.append((e,n,i,r))
	h.sort()
	for e,n,i,r in h:
		if n in got or i in used: continue
		got[n]=(IT[i][0],IT[i][1],r,'u',IT[i][5]); used.add(i)
	return A,got,SB,TR
if __name__=='__main__':
	A,got,SB,TR=match(sys.argv[1],sys.argv[2]); want=sys.argv[3:]
	print(len(A),collections.Counter(v[3] for v in got.values()))
	kinds=collections.defaultdict(list)
	for n,x in enumerate(A): kinds['%d.%d'%(x[1],x[2])].append(n)
	for k in want or kinds:
		out=[]
		for n in kinds[k]:
			g=got.get(n); nm=(('%d'%g[4]) if g[0]==0 else 'c%d.%d'%(g[0]-1,g[4])) if g else '-'; i=g[1] if g else -1
			if out and out[-1][0]==nm and (i<0 or out[-1][2]<i): out[-1][2]=i; out[-1][3]+=1; out[-1][4]+=g[3] if g else ''
			else: out.append([nm,i,i,1,g[3] if g else ''])
		print(k,A[kinds[k][0]][0] if kinds[k] else '',len(kinds[k]),'runs',len(out)); 
		if want: print('  '+' | '.join('%s:%s-%s n%d %s'%(o[0],o[1],o[2],o[3],''.join('%s%d'%(q,m) for q,m in collections.Counter(o[4]).items())) for o in out)[:5000])
