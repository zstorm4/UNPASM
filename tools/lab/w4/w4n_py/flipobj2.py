# flipobj.py <folder> <world> <kind> <out folder>: a two-sided kind's connected objects turned one after another as long as walkjoin's cost (lists and charts) falls
import sys,struct,re,subprocess,shutil,os,collections; sys.path.insert(0,'D:/unpasm-source/Output/meshwork/w5/py'); import wldsrc
W='D:/unpasm-source/Output/meshwork/w4n/'; os.chdir(W); R='D:/unpasm-source/Original_Sources/retailxbox.mst'; d,w,k,out=sys.argv[1:5]; B=os.environ.get('BLD','z3'); t='tf%d'%os.getpid(); os.makedirs(t,exist_ok=True); shutil.copy('d7/'+w+'.aid',t)
s=wldsrc.load(d+'/'+w+'.wld')[0]; m=s.mats[int(k)]; N=m.num//3; P=[[tuple(round(x,2) for x in struct.unpack('<3f',s.pos[i])) for i in s.ix[m.first+3*n:m.first+3*n+3]] for n in range(N)]
par=list(range(N))
def fd(a):
	while par[a]!=a: a=par[a]
	return a
g=collections.defaultdict(list)
for n in range(N):
	for e in range(3): g[tuple(sorted((P[n][e],P[n][(e+1)%3])))].append(n)
for v in g.values():
	for a in v[1:]: par[fd(a)]=fd(v[0])
O=collections.defaultdict(list); [O[fd(n)].append(n) for n in range(N)]; O=sorted(O.values()); print(len(O),'objects',[len(o) for o in O])
def cost(F):
	a=[k]+(['flip='+','.join(map(str,sorted(F)))] if F else []); subprocess.run([sys.executable,'-I','py/twofix.py',d+'/'+w+'.wld',t+'/'+w+'.wld',':'.join(a)],check=True,capture_output=True)
	o=subprocess.run([W+B+'/lmtools.exe','walkjoin',R,t,'data','x/wj',w,k,'-links','-all','-charts','-exact','2'],capture_output=True,text=True).stdout; c=re.findall(r'^  cost (\d+)',o,re.M) or re.findall(r'; cost (\d+):',o); L=re.findall(r'(\d+) against each',o); x=[l for l in o.splitlines() if 'laid out in full:' in l]; x=x[0] if x else ''; q=re.findall(r'tries, .*: (.*)',o); y=sum(int(v) for v in re.findall(r'\d+:(\d+)',q[-1] if q else x)); return 100000*(int(c[-1])+10*int(L[-1] if L else 0))+y
F=set(); b=cost(F); print('start',b)
for o in O:
	G=F^set(o); c=cost(G)
	if c<b: F,b=G,c; print('turned',o[:12],len(o),'->',b,flush=True)
	if b==0: break
cost(F); os.makedirs(out,exist_ok=True); shutil.copy(t+'/'+w+'.wld',out); shutil.copy('d7/'+w+'.aid',out); shutil.rmtree(t); print('best',b)
