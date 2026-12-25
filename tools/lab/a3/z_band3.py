exec(open('z_vb2.py').read().split("idx=sorted")[0])
import time
idx=sorted(set(i for q in tr for i in q));VBP=[wm.pos(m,vb,i) for i in idx];first=list(dict.fromkeys(VBP))
D=[]
for tag,F in orders(C[0]):
	fu=list(dict.fromkeys(p for q in F for p in q))
	if fu==first[:len(fu)]: D.append((tag,F))
print('dome orders by first use',[t for t,_ in D])
B=[tuple(q) for q in C[1]];nm=lambda p:at[p][2:]
ring=lambda p:nm(p)[0]
isA=lambda p:ring(p)=='a';isD=lambda p:ring(p)=='d'
AA=[q for q in B if sum(map(isA,q))==2];MA=[q for q in B if sum(map(isA,q))==1];DD=[q for q in B if sum(map(isD,q))==2];MD=[q for q in B if sum(map(isD,q))==1]
print(len(AA),len(MA),len(DD),len(MD))
n_=lambda p:int(nm(p)[1:])
def lowcol(q,f):	# the side's first column
	c=sorted(n_(p) for p in q if f(p));return c[0] if c[1]-c[0]==1 else c[1]
nd=len(C[0]);bs=[p for p in first if p not in set(p for w in C[0] for p in w)];K=n_(bs[2]);KD=n_(next(p for p in bs if nm(p)[0]=='d'));print('start',K,KD)
AA.sort(key=lambda q:(lowcol(q,isA)-K)%22);DD.sort(key=lambda q:(lowcol(q,isD)-KD)%22)
r=lambda q,j:q[j:]+q[:j]
def start(q,p): return r(q,q.index(p))
AA=[start(q,[p for p in q if not isA(p)][0]) for q in AA];print('A',['/'.join(map(nm,q)) for q in AA[:3]]);DDm=[r(q,next(j for j in range(3) if isD(q[j]) and isD(q[(j+1)%3]))) for q in DD];print('D',['/'.join(map(nm,q)) for q in DDm[:3]])
MA.sort(key=lambda q:(n_([p for p in q if isA(p)][0])-K-.5)%22);MD.sort(key=lambda q:(n_([p for p in q if isD(p)][0])-KD-.5)%22)
print('MA',['/'.join(map(nm,q)) for q in MA]);print('MD',['/'.join(map(nm,q)) for q in MD])
def nat(X,Y,fx,after):
	out=[];Yd=collections.defaultdict(list)
	for q in Y: Yd[n_([p for p in q if fx(p)][0])].append(q)
	for q in X:
		k=lowcol(q,fx)
		if not after: out+=Yd.pop(k,[])
		out.append(q)
		if after: out+=Yd.pop((k+1)%22,[])
	for v in Yd.values(): out+=v
	return out
want=struct.unpack('<3f',x.avg);Nn=3*len(t);inv=g(1.0/Nn)
def add(s,F):
	a,b,c=s
	for q in F:
		for p in q: a=g(a+p[0]);b=g(b+p[1]);c=g(c+p[2])
	return (a,b,c)
def blocks(Y):
	for s in range(len(Y)):
		yield ('blk',s,1),Y[s:]+Y[:s]
		z=Y[::-1];yield ('blk',s,-1),z[s:]+z[:s]
hits=[]
cnt=0
for tag,F in D:
	s0=add((0.0,0.0,0.0),F)
	for rb in range(3):
		Yb=[r(q,rb) for q in MA]
		ups=[(('nat',a),nat(AA,Yb,isA,a),[]) for a in(True,False)]+[(k,AA,v) for k,v in blocks(Yb)]
		for ku,U,late in ups:
			su=add(s0,U);suB=add(su,late) if late else su
			for re in range(3):
				Ye=[r(q,re) for q in MD]
				lows=[(('nat',a),nat(DDm,Ye,isD,a),[]) for a in(True,False)]+[(k,DDm,v) for k,v in blocks(Ye)]
				for kl,Lw,lt in lows:
					for place in ((0,) if not late else (0,1,2)):	# the late upper block: before D, after D, after all
						if place==0: s=add(add(suB,Lw),lt)
						elif place==1: s=add(add(add(su,Lw),late),lt)
						else: s=add(add(add(su,Lw),lt),late)
						cnt+=1;av=tuple(g(q*inv) for q in s);h=sum(av[k]==want[k] for k in range(3))
						if h==3: hits.append((F,U,late,Lw,lt,place))
	print(cnt,time.process_time())

V={}
for q in tr: V[rot(tuple(wm.pos(m,vb,i) for i in q))]=q
def tri(q):
	k=V[rot(q)];j=[wm.pos(m,vb,i) for i in k].index(q[0]);return '%d,%d,%d'%(k[j],k[(j+1)%3],k[(j+2)%3])
o=open('try_%s.txt'%n,'w');nmax=len(tr)
okfu=0
for F,U,late,Lw,lt,place in hits:
	L=list(F)+list(U)+((list(late)+list(Lw)+list(lt)) if place==0 else (list(Lw)+list(late)+list(lt)) if place==1 else (list(Lw)+list(lt)+list(late)))
	T=[tri(q) for q in L];seen=[];S=set()
	for w in T:
		for v in map(int,w.split(',')):
			if v not in S: S.add(v);seen.append(v)
	if seen!=sorted(seen): continue
	okfu+=1;o.write('%s %d: %s\n'%(n,c.list[1],' '.join(T)))
print(len(hits),'with the average,',okfu,'by first use too')
