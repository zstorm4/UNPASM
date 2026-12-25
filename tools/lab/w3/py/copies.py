# copies.py <whole .wld> <kind> [least]: a kind's triangles as copies of one another: groups joined by shared corners, matched by a turn and a move with the same texture coordinates' differences
import sys,struct,math,collections,itertools; sys.path[:0]=['D:/unpasm-source/Output/meshwork/w3m/py','D:/unpasm-source/Output/meshwork/w5/py']; import wldsrc,clones
def groups(wld,k):
	s=wldsrc.load(wld)[0]; t=s.mats[k]; T=[]; U=[]
	for z in range(t.num//3):
		ix=s.ix[t.first+3*z:t.first+3*z+3]; T.append([struct.unpack('<3f',s.pos[i]) for i in ix]); U.append([struct.unpack('<2f',s.uv[i][:8]) for i in ix])
	up=list(range(len(T)))
	def rt(i):
		while up[i]!=i: up[i]=up[up[i]]; i=up[i]
		return i
	at={}
	for z,P in enumerate(T):
		for p in P:
			key=tuple(round(c*10) for c in p)
			for d in itertools.product((0,1),repeat=3):
				q=tuple(math.floor(c*10+e*.5) for c,e in zip(p,d)); 
				if q in at: up[rt(z)]=rt(at[q])
				else: at[q]=z
	G=collections.defaultdict(list)
	for z in range(len(T)): G[rt(z)].append(z)
	return T,U,sorted(G.values(),key=lambda g:g[0])
def match(T,U,A,B):
	# (B as a copy of A: item of A -> item of B with the same corner first)
	ek=lambda P:tuple(round(math.dist(P[c],P[(c+1)%3]),1) for c in range(3)); E=collections.Counter(ek(T[z]) for z in A)
	for z in sorted(A,key=lambda z:E[ek(T[z])])[:6]:
		for y in B:
			if max(abs(a-b) for a,b in zip([math.dist(T[z][c],T[z][(c+1)%3]) for c in range(3)],[math.dist(T[y][c],T[y][(c+1)%3]) for c in range(3)]))>.03: continue
			M,mv=clones.turn(T[z],T[y]); C={}
			for b in B:
				C.setdefault(tuple(round(c) for c in T[b][0]),[]).append(b)
			m={}; used=set()
			for a in A:
				P=[clones.app(M,mv,p) for p in T[a]]; h=None
				for q in itertools.product(*[{round(c-.06),round(c+.06)} for c in P[0]]):
					for b in C.get(q,()):
						if b not in used and all(math.dist(P[c],T[b][c])<.06 for c in range(3)): h=b
				if h is None: break
				m[a]=h; used.add(h)
			if len(m)==len(A)==len(B): return m
	return None
if __name__=='__main__':
	T,U,G=groups(sys.argv[1],int(sys.argv[2])); print([len(g) for g in G])
	cls=[]
	for g in G:
		for c in cls:
			if len(c[0])==len(g):
				m=match(T,U,c[0],g)
				if m: c[1].append(m); break
		else: cls.append((g,[]))
	for r,ms in cls: print('group of',len(r),'copies',len(ms)+1)
