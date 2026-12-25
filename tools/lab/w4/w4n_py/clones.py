# clones.py <whole .wld> <siblings> [far]: what the sibling lacks: copies of its objects set elsewhere (any turn): object, how many triangles, the turn and move
import sys,math; sys.path.insert(0,'D:/unpasm-source/Output/meshwork/w4n/py'); from sib import *
def sub(a,b): return (a[0]-b[0],a[1]-b[1],a[2]-b[2])
def dot(a,b): return a[0]*b[0]+a[1]*b[1]+a[2]*b[2]
def crs(a,b): return (a[1]*b[2]-a[2]*b[1],a[2]*b[0]-a[0]*b[2],a[0]*b[1]-a[1]*b[0])
def unit(a):
	l=math.sqrt(dot(a,a)) or 1; return (a[0]/l,a[1]/l,a[2]/l)
def frame(T):
	x=unit(sub(T[1],T[0])); z=unit(crs(x,sub(T[2],T[0]))); return x,crs(z,x),z
def turn(A,B):
	# (the turn that brings the frame A to B, and what is left to move)
	a,b=frame(A),frame(B); M=[[sum(b[k][i]*a[k][j] for k in range(3)) for j in range(3)] for i in range(3)]
	mv=tuple(B[0][i]-sum(M[i][j]*A[0][j] for j in range(3)) for i in range(3)); return M,mv
def app(M,mv,p): return tuple(sum(M[i][j]*p[j] for j in range(3))+mv[i] for i in range(3))
def ek(T): return tuple(round(math.dist(T[c],T[(c+1)%3])*4) for c in range(3))
def find_clones(unf,SB,least=6):
	# unf: [(id,tex,T)], SB: [(tex,obj,i,T..)]; returns {id:(cloneno,i,r)}, [(obj,n,M,mv)]
	E=collections.defaultdict(list)
	for i,x in enumerate(SB): E[(x[0],ek(x[3]))].append(i)
	out={}; cl=[]; left={u[0]:u for u in unf}
	V=collections.Counter(); Ex={}
	for id,tex,T in unf:
		e=ek(T); seen=0
		for r in range(3):
			# our corner c is the sibling's c+r
			k=tuple(e[(c-r)%3] for c in range(3)); Q=[T[(c-r)%3] for c in range(3)]
			for d in((0,0,0),(1,0,0),(-1,0,0),(0,1,0),(0,-1,0),(0,0,1),(0,0,-1)):
				L=E.get((tex,tuple(k[c]+d[c] for c in range(3))),())
				if len(L)>400: continue
				for i in L:
					M,mv=turn(SB[i][3],Q); v=(SB[i][1],tuple(round(M[a][b]*10) for a in range(3) for b in range(3)),tuple(round(z/2) for z in mv)); V[v]+=1; Ex.setdefault(v,(M,mv))
	for v,n in V.most_common(4000):
		if n<least: break
		M,mv=Ex[v]; C=collections.defaultdict(list)
		for i,x in enumerate(SB):
			if x[1]!=v[0]: continue
			T=[app(M,mv,p) for p in x[3]]; 
			for r in range(3): C[(x[0],tuple(round(c/3) for c in T[r]))].append((i,r,T))
		got=[]; used=set()
		for id,(_,tex,T) in list(left.items()):
			h=None
			for q in __import__('itertools').product(*[{round(c/3),round((c-.4)/3),round((c+.4)/3)} for c in T[0]]):
				for i,r,S in C.get((tex,q),()):
					if i not in used and all(math.dist(T[c],S[(r+c)%3])<.4 for c in range(3)): h=(i,r); break
				if h: break
			if h: used.add(h[0]); got.append((id,h))
		if len(got)>=least:
			for id,h in got: out[id]=(len(cl),)+h; del left[id]
			cl.append((v[0],len(got),M,mv))
	return out,cl
def uk(U): return tuple(round((U[(c+1)%3][k]-U[c][k])*50) for c in range(3) for k in range(2))
def find_shaped(unf,SB,least=12):
	# copies that were stretched or bent: a piece hanging together whose texture coordinates are one object's. unf: [(id,tex,T,U)], SB: (tex,obj,i,T,U)
	At=collections.defaultdict(list); par={u[0]:u[0] for u in unf}
	def f(x):
		while par[x]!=x: par[x]=par[par[x]]; x=par[x]
		return x
	for id,tex,T,U in unf:
		for p in T: At[tuple(round(c,1) for c in p)].append(id)
	for L in At.values():
		for y in L[1:]: par[f(y)]=f(L[0])
	G=collections.defaultdict(list)
	for u in unf: G[f(u[0])].append(u)
	UB=collections.defaultdict(list)
	for i,x in enumerate(SB):
		for r in range(3): UB[(x[0],uk(x[4][r:]+x[4][:r]))].append((i,r))
	out={}; cl=[]
	for g in G.values():
		if len(g)<least: continue
		V=collections.Counter()
		for id,tex,T,U in g:
			for o in {SB[i][1] for i,r in UB.get((tex,uk(U)),())}: V[o]+=1
		if not V: continue
		o,n=V.most_common(1)[0]
		if n<.6*len(g): continue
		used=set(); m=0; last=-1
		for id,tex,T,U in g:
			h=[(i,r) for i,r in UB.get((tex,uk(U)),()) if SB[i][1]==o and i not in used]
			if h: h.sort(key=lambda q:(q[0]<last,q[0])); out[id]=(len(cl),)+h[0]; used.add(h[0][0]); last=h[0][0]; m+=1
		cl.append((o,m,None,None))
	return out,cl
if __name__=='__main__':
	a,b=sys.argv[1:3]; SB=[]
	for no,bb in enumerate(b.split('+')):
		for x in tris(bb.split('@')[0]): SB.append((x[0],x[1]+1000*no,x[3],x[4]))
	d,m=b.split('+')[0].split('@')[1:]; 
	rd=lambda p:tuple(round(c) for c in p); have={(x[0],tuple(sorted(map(rd,x[3])))) for x in SB}
	unf=[((x[2],x[3]),x[0],x[4]) for x in tris(a)]; n=len(unf); unf=[u for u in unf if (u[1],tuple(sorted(map(rd,u[2])))) not in have]
	out,cl=find_clones(unf,SB); print(n,'triangles,',len(unf),'not in place,',len(out),'in',len(cl),'copies')
	for z,c in enumerate(cl): print(z,'object',c[0],c[1],'triangles; move',[round(q,2) for q in c[3]],'turn',[round(q,2) for r in c[2] for q in r],'kinds',dict(collections.Counter(id[0] for id,o in out.items() if o[0]==z)))
