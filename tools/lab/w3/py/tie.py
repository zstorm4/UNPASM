# tie.py <world> <folder> <kind> <out chain file>: what the lists say of one copy said of all its copies
import sys,subprocess,collections; sys.path.insert(0,'D:/unpasm-source/Output/meshwork/w3m/py'); from copies import *; import os
W='D:/unpasm-source/Output/meshwork/w3m/'; os.chdir(W)
def classes(wld,k):
	T,U,G=groups(wld,k); G.sort(key=len); cls=[]; todo=list(G)
	while todo:
		g=todo.pop(0); hit=False
		for c in cls:
			if len(g)<len(c[0]): continue
			rest=list(g); n=0
			while len(rest)>=len(c[0]):
				# (several copies grown together: one at a time)
				m=match(T,U,c[0],rest) if len(rest)==len(c[0]) else sub(T,U,c[0],rest)
				if not m: break
				c[1].append(m); n+=1; rest=[z for z in rest if z not in set(m.values())]
			if n: hit=True; 
			if n and rest: todo.append(rest)
			if n: break
		if not hit: cls.append((g,[]))
	return T,U,cls
def sub(T,U,A,B):
	for z in A[:1]:
		for y in B:
			if max(abs(math.dist(T[z][c],T[z][(c+1)%3])-math.dist(T[y][c],T[y][(c+1)%3])) for c in range(3))>.03: continue
			M,mv=clones.turn(T[z],T[y]); C=collections.defaultdict(list)
			for b in B: C[tuple(round(c) for c in T[b][0])].append(b)
			m={}; used=set()
			for a in A:
				P=[clones.app(M,mv,p) for p in T[a]]; h=None
				for q in itertools.product(*[{round(c-.06),round(c+.06)} for c in P[0]]):
					for b in C.get(q,()):
						if b not in used and all(math.dist(P[c],T[b][c])<.06 for c in range(3)): h=b
				if h is None: break
				m[a]=h; used.add(h)
			if len(m)==len(A): return m
	return None
if __name__=='__main__':
	w,d,k,out=sys.argv[1:5]; T,U,cls=classes(d+'/'+w+'.wld',int(k)); subprocess.run([W+'y24/lmtools.exe','walkjoin','D:/unpasm-source/Original_Sources/retailxbox.mst',d,'data','x/wj',w,k,'-all','-links','-charts','-dump','x/dump.txt','-order','x/_t'],capture_output=True)
	L=[tuple(map(int,l.split())) for l in open('x/dump.txt')]; rows=[]
	for r,ms in cls:
		if not ms: print('alone',len(r)); continue
		maps=[{a:a for a in r}]+ms; inv=[{v:a for a,v in m.items()} for m in maps]; S=collections.Counter()
		for a,b in L:
			for i in inv:
				if a in i and b in i: S[(i[a],i[b])]+=1
		bad=[p for p in S if p[0]<p[1] and (p[1],p[0]) in S]; n=len(r); print('copies',len(maps),'of',n,'links',len(S),'of',n*(n-1)//2,'both ways',len(bad),bad[:4])
		for (a,b) in S:
			if (b,a) in S: continue
			for m in maps: rows.append('%d %d'%(m[a],m[b]))
	open(out,'w').write('\n'.join(rows))
