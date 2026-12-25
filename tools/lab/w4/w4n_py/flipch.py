# flipch.py <folder> <world> <kind> <out folder> [vols]: a two-sided kind's objects turned where that makes the charts more like retail's (charts whose triangles are not together alike, all volumes counted); lists must stay right
import sys,struct,re,subprocess,shutil,os,collections,csv; sys.path.insert(0,'D:/unpasm-source/Output/meshwork/w5/py'); import wldsrc
W='D:/unpasm-source/Output/meshwork/w4n/'; os.chdir(W); R='D:/unpasm-source/Original_Sources/retailxbox.mst'; d,w,k,out=sys.argv[1:5]; t='tc%d'%os.getpid(); os.makedirs(t,exist_ok=True); os.makedirs('wl/'+t,exist_ok=True); shutil.copy('d7/'+w+'.aid',t); shutil.copy('d7/'+w+'.aid','wl/'+t)
s=wldsrc.load(d+'/'+w+'.wld')[0]; m=s.mats[int(k)]; N=m.num//3; P=[[tuple(round(x,2) for x in struct.unpack('<3f',s.pos[i])) for i in s.ix[m.first+3*n:m.first+3*n+3]] for n in range(N)]
par=list(range(N))
def fd(p,a):
	while p[a]!=a: a=p[a]
	return a
g=collections.defaultdict(list)
for n in range(N):
	for e in range(3): g[tuple(sorted((P[n][e],P[n][(e+1)%3])))].append(n)
for v in g.values():
	for a in v[1:]: par[fd(par,a)]=fd(par,v[0])
O=collections.defaultdict(list); [O[fd(par,n)].append(n) for n in range(N)]; O=sorted(O.values())
def score(F):
	a=[k]+(['flip='+','.join(map(str,sorted(F)))] if F else []); subprocess.run([sys.executable,'-I','py/twofix.py',d+'/'+w+'.wld',t+'/'+w+'.wld',':'.join(a)],check=True,capture_output=True)
	l=subprocess.run([W+'../w1/i11/lmtools.exe','walklists',R,t,'wl/'+t,w,'-wld'],capture_output=True,text=True).stdout; q=re.search(r'(\d+) lists: (\d+) drawn',l); f='x/fc_%d.csv'%os.getpid()
	subprocess.run([W+'b2/lmtools.exe','lmpack','wl/'+t+'/'+w+'.wld','-check',R,w,'-out',f],capture_output=True); bad=0; V=collections.defaultdict(list)
	for q2 in csv.reader(open(f).read().splitlines()[1:]): V[q2[0]].append(q2)
	per={}
	for v,L in V.items():
		pr=list(range(len(L))); E={}
		for n,q3 in enumerate(L):
			for i in range(3):
				c=(q3[12+2*i][:9],q3[13+2*i][:9])
				if c in E: pr[fd(pr,n)]=fd(pr,E[c])
				else: E[c]=n
		A=collections.defaultdict(set); B=collections.defaultdict(set)
		for n,q3 in enumerate(L): A[fd(pr,n)].add(n); B[q3[5]].add(n)
		b=set(map(frozenset,B.values())); x=sum(frozenset(z) not in b for z in A.values()); bad+=x
		if x: per[v]=x
	return (int(q[1])-int(q[2]))*20+bad,per
F=set(); b,per=score(F); print(len(O),'objects; start',b,per,flush=True)
for o in O:
	c,p2=score(F^set(o))
	if '-v' in sys.argv and (c<b+8): print('  object',o[0],'-',o[-1],len(o),c,p2,flush=True)
	if c<b: F^=set(o); b=c; print('turned',o[0],'-',o[-1],len(o),'->',b,p2,flush=True)
score(F); os.makedirs(out,exist_ok=True); shutil.copy(t+'/'+w+'.wld',out); shutil.copy('d7/'+w+'.aid',out); shutil.rmtree(t); shutil.rmtree('wl/'+t); print('best',b)
