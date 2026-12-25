# exloop.py <folder> <world> <out folder> [seconds a try] [tries]: the first chart off in each volume tells the kind that is wrong; that kind alone laid out in full and mended (walkjoin -charts -exact); kept only if more triangles come to retail's texels
import sys,os,subprocess,re,shutil,collections,csv; sys.path.insert(0,'D:/unpasm-source/Output/meshwork/w5/py'); import wldsrc
W='D:/unpasm-source/Output/meshwork/w4n/'; os.chdir(W); R='D:/unpasm-source/Original_Sources/retailxbox.mst'; d,w,out=sys.argv[1:4]; T=int(sys.argv[4]) if len(sys.argv)>4 else 10; N=int(sys.argv[5]) if len(sys.argv)>5 else 40; B=os.environ.get('BLD','z3')
def rk(m): r=bytearray(m.raw); r[1524:1532]=b'\0'*8; r[152:168]=b'\0'*16; r[173]=r[553]=r[933]=0; return bytes(r)
def state(f):
	os.makedirs('wl/'+f,exist_ok=True); shutil.copy('d7/'+w+'.aid','wl/'+f); subprocess.run([W+'../w1/i11/lmtools.exe','walklists',R,f,'wl/'+f,w,'-wld'],capture_output=True)
	o=subprocess.run([W+'b2/lmtools.exe','lmpack','wl/'+f+'/'+w+'.wld','-check',R,w,'-out','x/ex_%s.csv'%w],capture_output=True,text=True).stdout; tot=int(re.search(r'all volumes: (\d+) of',o)[1])
	S=wldsrc.load(f+'/'+w+'.wld')[0]; K=collections.defaultdict(list); [K[rk(m)].append(i) for i,m in enumerate(S.mats)]; P=wldsrc.load('wl/'+f+'/'+w+'.wld'); seg={}
	for n,s in enumerate(P): seg[n]=s
	C=collections.defaultdict(lambda:collections.defaultdict(list))
	for q in csv.reader(open('x/ex_%s.csv'%w).read().splitlines()[1:]):
		dd=max(abs(float(q[6+i])-float(q[12+i])) if q[12+i] else 999 for i in range(6)); C[int(q[0])][int(q[5])].append((int(q[1]),int(q[2]),int(q[3]),dd))
	first={}
	for v,cs in C.items():
		for c in sorted(cs):
			b=[t for t in cs[c] if t[3]>.6]
			if b:
				ks=[]
				for t in cs[c]:
					s=seg[t[0]]; m=s.mats[t[1]]; ks+=K.get(rk(m),[]) if len(K.get(rk(m),[]))<2 else [K[rk(m)][sum(rk(x)==rk(m) for x in s.mats[:t[1]])] if sum(rk(x)==rk(m) for x in s.mats)==len(K[rk(m)]) else K[rk(m)][0]]
				first[v]=(c,len(cs),sorted(set(ks)),(b[0][0],b[0][1],b[0][2])); break
	return tot,first
cur=out; os.makedirs(cur,exist_ok=True); shutil.copy(d+'/'+w+'.wld',cur); shutil.copy('d7/'+w+'.aid',cur); tot,F=state(cur); print(tot,F,flush=True); tried=collections.Counter()
for n in range(N):
	L=[k for v in sorted(F,key=lambda v:-F[v][1]) for k in F[v][2]]; L=[k for k in dict.fromkeys(L) if tried[k]<3]
	if not L: break
	k=min(L,key=lambda k:tried[k]); tried[k]+=1; o='x/ex_%s.ord'%w
	if os.path.exists(o): os.remove(o)
	a=subprocess.run([W+B+'/lmtools.exe','walkjoin',R,cur,'data','x/wj',w,str(k),'-links','-all','-charts','-exact',str(T*tried[k]),'-seed',str(n+1),'-rounds','1','-order',o],capture_output=True,text=True).stdout
	if not os.path.exists(o): print('kind',k,'no order:',a[-200:].strip()); continue
	t='xl_'+w; subprocess.run([sys.executable,'-I','py/putord.py',cur,w,str(k),o,t],check=True,capture_output=True); n2,F2=state(t); print('kind',k,(re.findall(r'laid out in full, .*',a) or [''])[-1][:110],tot,'->',n2,flush=True)
	y=[sum(int(v) for v in re.findall(r'\d+:(\d+)',l.split('full',1)[1].split('keys off')[0]+l.split('keys off')[-1][6:] if 'tries' in l else l)) for l in a.splitlines() if l.startswith('  laid out in full')]; better=len(y)>1 and y[-1]<y[0]
	print('   score',y,flush=True)
	if n2>tot or better: tot,F=n2,F2; shutil.copy(t+'/'+w+'.wld',cur); tried.clear(); print('  ',F)
print('best',tot)
