p='D:/unpasm-source/Output/meshwork/w4n/py/clones.py'; s=open(p).read()
s=s.replace("if __name__=='__main__':","""def uk(U): return tuple(round((U[(c+1)%3][k]-U[c][k])*50) for c in range(3) for k in range(2))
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
if __name__=='__main__':""")
open(p,'w').write(s)
p='D:/unpasm-source/Output/meshwork/w4n/py/sibput3.py'; s=open(p).read()
s=s.replace("	unf=[((x[2],x[3]),x[0],x[4]) for x in tris(a)]; unf=[u for u in unf if not find(u[1],u[2])]\n	r=clones.find_clones(unf,[(x[0],x[1],x[2],x[3]) for x in SB]); ","""	unf=[((x[2],x[3]),x[0],x[4],x[5]) for x in tris(a)]; unf=[u for u in unf if not find(u[1],u[2])]
	r=clones.find_clones([u[:3] for u in unf],[(x[0],x[1],x[2],x[3]) for x in SB]); nb=len(r[1]); o2,c2=clones.find_shaped([u for u in unf if u[0] not in r[0]],SB); r[0].update({k:(v[0]+nb,)+v[1:] for k,v in o2.items()}); r[1].extend(c2)
	if 'VERB' in os.environ or 1: print('copies:',[(z,'obj',c[0],c[1]) for z,c in enumerate(r[1]) if c[1]>10],file=sys.stderr)
	""")
open(p,'w').write(s)
