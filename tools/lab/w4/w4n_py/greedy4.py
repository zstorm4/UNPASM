# greedy3.py <base folder> <world> <sibling> <deg> <dx,dy,dz> <far> <out folder> [state]: every kind in the sibling's order, blocks for its kinds; where a list or a chart is lost, other orders of
# the blocks, the unfound elsewhere, or the kind as it was; judged by the lists right, then by the triangles at retail's texels
import sys,os,subprocess,re,shutil,itertools,json
base,w,sib,far,out=sys.argv[1:6]; deg=mv='-'; W='D:/unpasm-source/Output/meshwork/w4n/'; X=W+'../w1/i11/lmtools.exe'; R='D:/unpasm-source/Original_Sources/retailxbox.mst'; os.chdir(W)
sys.path.insert(0,W+'../w5/py'); import wldsrc
T='g_'+w[-2:]+os.environ.get('TAGX',''); os.makedirs(T,exist_ok=True); os.makedirs('wl/'+T,exist_ok=True); shutil.copy(base+'/'+w+'.aid',T); shutil.copy(base+'/'+w+'.aid','wl/'+T); St='work/st4_%s.json'%w
def score():
	a=subprocess.run([X,'walklists',R,T,'wl/'+T,w,'-wld'],capture_output=True,text=True).stdout; m=re.search(r'(\d+) lists: (\d+) drawn',a)
	c='wl/%s/%s.csv'%(T,w); b=subprocess.run([X,'lmpack','wl/%s/%s.wld'%(T,w),'-check',R,w,'-out',c],capture_output=True,text=True).stdout; n=re.search(r'all volumes: (\d+) of (\d+)',b)
	# (how far each volume's charts go right, in the order they are laid; and whose the first wrong one is)
	global culp; culp=set(); pre=0; stop={}; tx=None
	for l in open(c).read().splitlines()[1:]:
		q=l.split(','); v=q[0]
		if v in stop: continue
		uv=[float(z) for z in q[6:12]]; mt=[float(z) if z else -99 for z in q[12:18]]
		if max(abs(x-y) for x,y in zip(uv,mt))<.6: pre+=1
		else: stop[v]=(int(q[1]),int(q[2]))
	if stop:
		S=wldsrc.load('wl/%s/%s.wld'%(T,w)); culp={S[a].mats[m].raw[8:24].split(b'\0')[0].lower().decode('latin1') for a,m in stop.values()}
	a=subprocess.run([W+'b1/lmtools.exe','lmjoint',R,'wl/'+T,w,'-offs'],capture_output=True,text=True).stdout; g=re.search(r"averages retail's in (\d+) of (\d+)",a)
	global offs; offs={l.split()[2] for l in a.splitlines() if l.startswith('  off ')}
	return int(m[2])+int(g[1]),pre,int(m[1])+int(g[2]),int(n[2]),int(m[2]),int(g[1])
def put(st,verb=False):
	on={k:o for k,o in st.items() if o!='off'}
	e=dict(os.environ,KINDS=','.join(map(str,on)),CHAINS=';'.join('%d:%s'%(k,o) for k,o in on.items()))
	if verb: e['VERB']='1'
	r=subprocess.run([sys.executable,'-I','py/sibput2.py',base+'/'+w+'.wld',sib,deg,mv,T+'/'+w+'.wld',far],env=e,capture_output=True,text=True)
	if r.returncode: print(r.stderr); sys.exit(1)
	return r.stdout,r.stderr
def bad(): return culp|offs|{l.split('\t')[3] for l in open('wl/%s/%s.tsv'%(T,w)) if l.split('\t')[6]=='0'}
tex=[m.raw[8:24].split(b'\0')[0].lower().decode('latin1') for s in wldsrc.load(base+'/'+w+'.wld') for m in s.mats]
put({}); print('base',score(),flush=True) if len(sys.argv)<7 else 0
o,e=put({k:'m' for k in range(len(tex))},True); chains={}
for l in e.splitlines():
	m=re.match(r"  kind (\d+) (\S+) chains (.*)",l)
	if m: chains[int(m[1])]=eval(m[3])
ks=[k for k in chains if chains[k]]; st={k:'m' for k in ks}
if len(sys.argv)>6: st={int(k):v for k,v in json.load(open(sys.argv[6])).items()}; put(st)
cur=score(); print('the sibling, blocks',cur,'kinds',len(ks),'of',len(tex),flush=True); seen=set()
for rnd in range(3):
	any=False
	b=bad()
	for k in [k for k in ks if tex[k] in b]+[k for k in ks if tex[k] not in b]:
		if tex[k] not in b: continue
		if cur[0]==cur[2] and cur[1]==cur[3]: break
		c=sorted(chains[k]); opts=['m','i']+([','.join(map(str,p)) for p in itertools.permutations(c)] if 1<len(c)<=(4 if tex[k] in b else 2) else []); opts=opts+[q+x for q in opts[:2] for x in 'es']+['off']
		if tex[k] not in b and rnd==0 and len(c)==1: opts=['m','off','me','ms']
		tried={st[k]}
		for q in opts:
			if q in tried or (q=='i' and len(c)==1): continue
			new=dict(st); new[k]=q; o,e=put(new); s=score(); tried.add(q); ok=s[0]>cur[0] or s[0]==cur[0] and s[1]>cur[1]
			if ok: print(rnd,k,tex[k],st[k],'->',q,cur[:2],'->',s[:2],s[4:],flush=True); st=new; cur=s; any=True; json.dump(st,open(St,'w')); b=bad()
			if tex[k] not in b: break
	print('round',rnd,cur,'left',sorted(b),flush=True)
	if not any or cur[0]==cur[2] and cur[1]==cur[3]: break
put(st); os.makedirs(out,exist_ok=True); shutil.copy(T+'/'+w+'.wld',out); shutil.copy(T+'/'+w+'.aid',out); print('END',cur,'off',[k for k in st if st[k]=='off'],flush=True)
