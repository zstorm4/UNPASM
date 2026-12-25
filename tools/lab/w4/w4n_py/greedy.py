# greedy.py <base folder> <world> <sibling> <deg> <dx,dy,dz> <far> <out folder>: kind by kind the sibling's order, kept where no list and no texel is lost
import sys,os,subprocess,re,shutil
base,w,sib,deg,mv,far,out=sys.argv[1:8]; W='D:/unpasm-source/Output/meshwork/w4n/'; X=W+'../w1/i11/lmtools.exe'; R='D:/unpasm-source/Original_Sources/retailxbox.mst'; os.chdir(W)
sys.path.insert(0,W+'../w5/py'); import wldsrc
T='g_'+w[-2:]; os.makedirs(T,exist_ok=True); os.makedirs('wl/'+T,exist_ok=True); shutil.copy(base+'/'+w+'.aid',T)
def score():
	a=subprocess.run([X,'walklists',R,T,'wl/'+T,w,'-wld'],capture_output=True,text=True).stdout; m=re.search(r'(\d+) lists: (\d+) drawn',a)
	b=subprocess.run([X,'lmpack','wl/%s/%s.wld'%(T,w),'-check',R,w],capture_output=True,text=True).stdout; n=re.search(r'all volumes: (\d+) of (\d+)',b)
	return int(m[2]),int(n[1]),m[1],n[2]
def put(k):
	r=subprocess.run([sys.executable,'-I','py/sibput.py',base+'/'+w+'.wld',sib,deg,mv,T+'/'+w+'.wld',far],env=dict(os.environ,KINDS=','.join(map(str,k))),capture_output=True,text=True); 
	if r.returncode: print(r.stderr); sys.exit(1)
	return eval(r.stdout[r.stdout.index('{'):])
put([]); cur=score(); print('base',cur,flush=True); have=[]; full=put(range(1000)); 
kinds=[]; N=sum(len(s.mats) for s in wldsrc.load(base+'/'+w+'.wld'))
for k in range(N):
	i=put([k]); 
	if i.get('moved',0)+i.get('turned',0): kinds.append((k,i))
print(len(kinds),'kinds of',N,'would change',flush=True)
left=kinds
for rnd in range(2):
	nxt=[]
	for k,i in left:
		put(have+[k]); s=score(); ok=s[0]>=cur[0] and s[1]>=cur[1]
		print(rnd,k,dict(i),s[:2],'KEPT' if ok else '-',flush=True)
		if ok: have.append(k); cur=s
		else: nxt.append((k,i))
	left=nxt
	if not left: break
put(have); os.makedirs(out,exist_ok=True); shutil.copy(T+'/'+w+'.wld',out); shutil.copy(T+'/'+w+'.aid',out); print('END',cur,'kinds',have,flush=True)
