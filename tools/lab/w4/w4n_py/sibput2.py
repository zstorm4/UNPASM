# sibput.py <whole .wld> <sibling .wld> <deg> <dx,dy,dz> <out .wld> : each kind's triangles put in the sibling's order with its first corners; what the sibling
# lacks keeps its place after what stands before it now (or takes a changed triangle's place: two corners shared with one the sibling has and we lack)
import sys,math,itertools; sys.path.insert(0,'D:/unpasm-source/Output/meshwork/w4n/py'); from sib import *
a,b,deg,mv,out=sys.argv[1:6]
q=lambda p:tuple(round(c/2) for c in p)
def near(p): return itertools.product(*[sorted({round(c/2),round(c/2-.05),round(c/2+.05)}) for c in p])
SB=[]; C=collections.defaultdict(list)
for no,bb in enumerate(b.split('+')):
	g,d,m=bb.split('@'); m=[float(x) for x in m.split(',')]; A=math.radians(float(d)); co,si=math.cos(A),math.sin(A)
	move=lambda p:(p[0]*co+p[2]*si+m[0],p[1]+m[1],-p[0]*si+p[2]*co+m[2])
	for x in tris(g):
		T=[move(p) for p in x[4]]; i=len(SB); SB.append((x[0],x[1]+1000*no,i,T,x[5]))
		for r in range(3): C[(x[0],q(T[r]))].append((i,r))
def corners(tex,p):
	s=set()
	for k in near(p): s.update(C.get((tex,k),()))
	return {(i,r) for i,r in s if sum(abs(SB[i][3][r][c]-p[c]) for c in range(3))<.15}
def find(tex,T):
	S=[corners(tex,p) for p in T]
	return sorted((i,r) for i,r in S[0] if (i,(r+1)%3) in S[1] and (i,(r+2)%3) in S[2])		# (our corner 0 is the sibling's corner r)
UB=collections.defaultdict(list)
def ukey(U):
	# (the corners' differences: a tile added to the whole does not count)
	return tuple(round((U[(c+1)%3][k]-U[c][k])*50) for c in range(3) for k in range(2))
for i,x in enumerate(SB): UB[(x[0],ukey(x[4]))].append(i)
def half(tex,T,U,free):
	# (a triangle whose corners were moved keeps its texture coordinates: the nearest of the sibling's with the same)
	R=[]
	for r in range(3):
		V=[U[(c+3-r)%3] for c in range(3)]; Q=[T[(c+3-r)%3] for c in range(3)]; base=ukey(V)
		for d in itertools.product((0,1,-1),repeat=2):
			K=[base] if d==(0,0) else []
			for k in K:
				for i in UB.get((tex,k),()):
					if i in free: R.append((sum(math.dist(p,q) for p,q in zip(Q,SB[i][3])),i,r))
	R.sort(); return [(i,r) for e,i,r in R if e<FAR]
import os; ONLY=None if 'KINDS' not in os.environ else {int(k) for k in os.environ['KINDS'].split(',') if k}
VERB='VERB' in os.environ; CH={int(q.split(':')[0]):q.split(':')[1] for q in os.environ.get('CHAINS','').split(';') if q}
FAR=float(sys.argv[6]) if len(sys.argv)>6 else 0
f=bytearray(open(a,'rb').read()); segs=wldsrc.load(a); used=set(); tot=collections.Counter()
import json; log=[]
o=0
# (where each segment's indices lie in the file)
for s in segs:
	base=s.voff+188*s.nv; P=[struct.unpack('<3f',x) for x in s.pos]; Kinds=[]
	for mi,t in enumerate(s.mats):
		tex=t.raw[8:24].split(b'\0')[0].lower().decode('latin1'); T=[]
		for n in range(t.first,t.first+t.num,3):
			ix=s.ix[n:n+3]; g=find(tex,[P[i] for i in ix]); T.append([ix,g])
		Kinds.append((mi,t,tex,T))
	for mi,t,tex,T in Kinds:
		if ONLY is not None and mi not in ONLY: continue
		# (several there: the kind most of ours lie in, then the first not used)
		pop=collections.Counter(SB[g[0][0]][1] for ix,g in T if g); rank=[None]*len(T)
		for z,(ix,g) in enumerate(T):
			h=[y for y in g if y[0] not in used]
			if h: h.sort(key=lambda y:(-pop[SB[y[0]][1]],y[0])); rank[z]=h[0]; used.add(h[0][0])
		mine=set(pop); free={i for i,x in enumerate(SB) if x[1] in mine and i not in used} if mine else set(); nh=0
		if free and len(sys.argv)>6:
			for z,(ix,g) in enumerate(T):
				if rank[z] is None:
					h=half(tex,[P[i] for i in ix],[struct.unpack('<2f',s.uv[i][:8]) for i in ix],free)
					if h: rank[z]=h[0]; free.discard(h[0][0]); nh+=1
		# (kinds of the sibling in the order they stand here now; within them the sibling's; the unfound after the one before)
		# (each kind of the sibling is a chain in its own order; the chains and the unfound go together by where they stand now, a chain's head no later than its earliest)
		ch={}; tail={}; last=None
		for z,r in enumerate(rank):
			if r: ch.setdefault(SB[r[0]][1],[]).append(z); last=z
			else: tail.setdefault(last,[]).append(z)
		H=[]
		for k,v in ch.items():
			v.sort(key=lambda z:rank[z][0]); m=10**9; low=[0]*len(v)
			for n in range(len(v)-1,-1,-1): m=min(m,v[n]); low[n]=m
			H+=[(low[n],k,n,v[n]) for n in range(len(v))]
		# (as blocks, in the order given, or by where the middle of each stands now; "i": gone together by place as above)
		opt=CH.get(mi,'g'); pl='a'
		if opt[-1] in 'aes' and len(opt)>1: pl=opt[-1]; opt=opt[:-1]
		if opt=='g': H=[(rank[h[3]][0],0,0,h[3]) for h in H]
		elif opt!='i':
			bo=sorted(ch,key=lambda k:sorted(ch[k])[len(ch[k])//2]) if opt=='m' else [int(z) for z in opt.split(',')]
			H=[(bo.index(h[1]) if h[1] in bo else 99,h[2],h[2],h[3]) for h in H]
		if pl!='a': un=[z for z,r in enumerate(rank) if r is None]; tail={None:un} if pl=='s' else {'end':un}
		if mi in CH or VERB: print('  kind',mi,tex,'chains',{SB[rank[v[0]][0]][1]:(len(v),[SB[rank[v[0]][0]][2],SB[rank[v[-1]][0]][2]]) for v in ch.values()},file=sys.stderr)
		H.sort(); new=list(tail.get(None,[]))
		for h in H: new.append(h[3]); new+=tail.get(h[3],[])
		new+=tail.get('end',[])
		tot['tris']+=len(T); tot['found']+=sum(r is not None for r in rank); tot['half']+=nh; tot['moved']+=sum(x!=y for x,y in zip(new,range(len(T))))
		for n,z in enumerate(new):
			ix=T[z][0]; r=rank[z]
			# our corner 0 = sibling's r: begin at the sibling's corner 0 = our corner (3-r)%3
			c=(3-r[1])%3 if r else 0; tot['turned']+=c!=0; ix=ix[c:]+ix[:c]
			for k in range(3): struct.pack_into('<I',f,base+20*(t.first+3*n+k),ix[k])
open(out,'wb').write(f); print(a[-16:],dict(tot))
