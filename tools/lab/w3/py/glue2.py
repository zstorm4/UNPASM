# glue2.py <folder> <world> <kind> <out> [first=<pairs file: these quads tried first>]: as glue.py, and a vertex that only one quad's triangles can bring in puts that quad before every triangle with a later one
import sys,struct,collections,subprocess,os; sys.path.insert(0,'D:/unpasm-source/Output/meshwork/w5/py'); import wldsrc
os.chdir('D:/unpasm-source/Output/meshwork/w3m'); d,w,k,out=sys.argv[1:5]; opt=dict(x.split('=') for x in sys.argv[5:]); s=wldsrc.load(d+'/'+w+'.wld')[0]; t=s.mats[int(k)]; N=t.num//3
T=[[tuple(round(c,2) for c in struct.unpack('<3f',s.pos[i])) for i in s.ix[t.first+3*z:t.first+3*z+3]] for z in range(N)]
subprocess.run([os.getcwd()+'/y36/lmtools.exe','walkjoin','D:/unpasm-source/Original_Sources/retailxbox.mst',d,'data','x/wj',w,k,'-all','-links','-charts','-dump','x/gl.txt','-show','x/glshow.txt','-order','x/_t'],capture_output=True,env=dict(os.environ,W3_IDX='1'))
A=[set() for _ in range(N)]
for l in open('x/gl.txt'): a,b=map(int,l.split()); A[a].add(b)
# lists: candidates by vertex
CV=[]; lo=0
for l in open('x/glshow.txt'):
	q=l.rstrip('\n').split('\t')
	if q[0]=='ix' and q[1].startswith('lo '): lo=int(q[1].split()[1])
	elif q[0]=='ix':
		F=[(int(a.split(':')[0]),tuple(map(int,a.split(':')[1].split(',')))) for a in q[1].split()]
		for u in {i for _,f in F for i in f if i>=lo}:
			C=set()
			for z,f in F:
				if u not in f: continue
				p=f.index(u); n=u; ok=all(f[c]<=u for c in range(p))
				for c in range(p+1,3):
					if f[c]>u:
						if f[c]!=n+1: ok=False
						n+=1
				if ok: C.add(z)
			if len(C)>1: CV.append((C,{z for z,f in F if max(f)>u or u in f}))
by=collections.defaultdict(list)
for n,(C,L) in enumerate(CV):
	for z in C: by[z].append(n)
E=collections.defaultdict(list)
for z,P in enumerate(T): E[(P[0],P[2])].append(z)
Q=set()
for z,P in enumerate(T):
	c=[y for y in E.get((P[2],P[0]),[]) if y!=z]
	if len(c)==1 and len(E[(P[0],P[2])])==1: Q.add((min(z,c[0]),max(z,c[0])))
Fs={tuple(sorted(map(int,l.split()[:2]))) for l in open(opt['first'])} if 'first' in opt else set()
Q=sorted(Q,key=lambda q:(q not in Fs,q[1]-q[0])); up=list(range(N))
def rt(i):
	while up[i]!=i: i=up[i]
	return i
G=[set(x) for x in A]; ok=[]; no=[]
def back(x):
	# whether x comes round to itself
	seen=set(); st=[x]
	while st:
		y=st.pop()
		for m in G[y]:
			m=rt(m)
			if m==x:
				if y!=x: return True
				continue
			if m not in seen: seen.add(m); st.append(m)
	return False
used=set()
for a,b in Q:
	x,y=rt(a),rt(b); keep=(set(G[x]),set(G[y])); up[y]=x; G[x]|=G[y]; new=[]
	for n in set(by[a]+by[b]):
		if n in used: continue
		C,L=CV[n]
		if len({rt(z) for z in C})==1: G[x]|={z for z in L if rt(z)!=x}; new.append(n)
	if back(x): up[y]=y; G[x],G[y]=keep; no.append((a,b)); continue
	used|=set(new); ok.append((a,b))
print('quads',len(Q),'may stand together',len(ok),'not now',sum(b!=a+1 for a,b in ok),'the lists say apart',len(no),no[:40])
mate={}
for a,b in ok: mate[a]=b; mate[b]=a
rows=[]
def put(x,y):
	# x before y, and their mates
	for p in (x,mate.get(x)):
		for q in (y,mate.get(y)):
			if p is not None and q is not None and p!=q and mate.get(p)!=q: rows.append('%d %d'%(p,q))
for a in range(N):
	for b in A[a]:
		if mate.get(a)!=b and (a in mate or b in mate): put(a,b)
for n in used:
	C,L=CV[n]; z=next(iter(C))
	for q in L:
		if q!=z and mate.get(z)!=q: put(z,q)
kn=lambda a,b:b in A[a]
for a,b in ok:
	if kn(a,b): rows.append('%d %d'%(a,b))
	elif kn(b,a): rows.append('%d %d'%(b,a))
open(out,'w').write('\n'.join(sorted(set(rows)))); open(out+'.pairs','w').write('\n'.join('%d %d %d'%(((a,b) if kn(a,b) or not kn(b,a) else (b,a))+(1 if kn(a,b) or kn(b,a) else 0,)) for a,b in ok))
