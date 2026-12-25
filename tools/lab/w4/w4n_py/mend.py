# mend.py <folder> <world> <out folder> <seconds a kind> <rounds> [kinds,...]: walkjoin -mend over the kinds, each on from the last, until every average (materials' and volumes') that can be reached is retail's
import sys,os,subprocess,re,shutil,random; sys.path.insert(0,'D:/unpasm-source/Output/meshwork/w5/py'); import wldsrc
W='D:/unpasm-source/Output/meshwork/w4n/'; os.chdir(W); R='D:/unpasm-source/Original_Sources/retailxbox.mst'; d,w,out,T,N=sys.argv[1:6]; B=os.environ.get('BLD','z6'); X=os.environ.get('OPT','').split()
os.makedirs(out,exist_ok=True)
if d!=out: shutil.copy(d+'/'+w+'.wld',out); shutil.copy('d7/'+w+'.aid',out)
os.makedirs('wl/'+out,exist_ok=True); shutil.copy('d7/'+w+'.aid','wl/'+out); subprocess.run([W+'../w1/i11/lmtools.exe','walklists',R,out,'wl/'+out,w,'-wld'],capture_output=True)
S=wldsrc.load(out+'/'+w+'.wld')[0]; KS=[int(k) for k in sys.argv[6].split(',')] if len(sys.argv)>6 else [i for i,m in enumerate(S.mats) if not m.fl&1 and m.num>3]; dead=set()
def run(k,t,seed):
	o='x/md_%s_%s'%(w,out)
	if os.path.exists(o): os.remove(o)
	a=subprocess.run([W+B+'/lmtools.exe','walkjoin',R,out,'data','x/wj',w,str(k),'-links','-all','-charts','-mend',str(t),'-seed',str(seed),'-order',o,'-wl','wl/'+out]+X,capture_output=True,text=True).stdout
	g=re.search(r'goals: (.*)',a); g=dict((x.split(':')[0],int(x.split(':')[1])) for x in g[1].split()) if g else {}; m=re.search(r'mended: (\d+) tries, (\d+) taken, (\d+) of',a); return g,m,o,a
for r in range(int(N)):
	todo=False
	for k in KS:
		if k in dead: continue
		g,m,o,a=run(k,0 if r==0 and T!='0' else int(T),r*100+k)
		if not [x for x in g if g[x]>0]:
			if r==0: dead.add(k) if not any(x.startswith('volume') for x in g) else None
			continue
		if r==0: g,m,o,a=run(k,int(T),k)
		todo=True
		if m is None: print('kind',k,'?',a[-150:]); continue
		L=re.findall(r'left: (.*)',a); b=[x for x in g if g[x]>0]
		if L:
			subprocess.run([sys.executable,'-I','py/putord.py',out,w,str(k),o,'x/md_d_'+out],check=True,capture_output=True); shutil.copy('x/md_d_'+out+'/'+w+'.wld',out)
		print('round',r,'kind',k,'goals open',' '.join(b),'->',(L[-1].strip() or 'none') if L else 'same','tries',m[1],'taken',m[2],flush=True)
	if not todo: break
