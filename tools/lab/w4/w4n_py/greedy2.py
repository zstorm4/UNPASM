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
have=[]
kinds=[]; N=sum(len(s.mats) for s in wldsrc.load(base+'/'+w+'.wld'))
for k in range(N):
	i=put([k]); 
	if i.get('moved',0)+i.get('turned',0): kinds.append((k,i))
print(len(kinds),'kinds of',N,'would change',flush=True)
left=kinds
ks=[k for k,i in kinds]; have=list(ks); put(have); cur=score(); print('all of the sibling',cur,flush=True)
def bad():
	return {l.split('\t')[3] for l in open('wl/%s/%s.tsv'%(T,w)) if l.split('\t')[6]=='0'}
import struct
tex=[m.raw[8:24].split(b'\0')[0].lower().decode('latin1') for s in wldsrc.load(base+'/'+w+'.wld') for m in s.mats]
for rnd in range(3):
	any=False; b=bad()
	for k in sorted(ks,key=lambda k:(tex[k] not in b,k)):
		new=[x for x in have if x!=k] if k in have else have+[k]; put(new); s=score(); ok=s[0]>cur[0] or s[0]==cur[0] and s[1]>cur[1] or (k not in have and s[:2]==cur[:2])
		print(rnd,k,tex[k],'off' if k in have else 'on',s[:2],'KEPT' if ok else '-',flush=True)
		if ok: have=new; cur=s; any=True
	if not any or cur[0]==int(cur[2]) and cur[1]==int(cur[3]): break
put(have); os.makedirs(out,exist_ok=True); shutil.copy(T+'/'+w+'.wld',out); shutil.copy(T+'/'+w+'.aid',out); print('END',cur,'kinds',have,flush=True)
