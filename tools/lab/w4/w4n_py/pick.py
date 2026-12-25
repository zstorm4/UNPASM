# pick.py <world> <out folder> <folder>...: each kind from the folder where fewest of its lists and averages are wrong (the first of equals); folders checked by chk2.sh before
import sys,os,subprocess,collections,struct,shutil; sys.path.insert(0,'D:/unpasm-source/Output/meshwork/w5/py'); import wldsrc
w,out=sys.argv[1:3]; F=sys.argv[3:]; W='D:/unpasm-source/Output/meshwork/w4n/'; R='D:/unpasm-source/Original_Sources/retailxbox.mst'; os.chdir(W)
def rk(m): r=bytearray(m.raw); r[1524:1532]=b'\0'*8; r[152:168]=b'\0'*16; r[173]=r[553]=r[933]=0; return bytes(r)
def kinds(d):
	S=wldsrc.load('%s/%s.wld'%(d,w))[0]; K=collections.defaultdict(list)
	for i,m in enumerate(S.mats): K[rk(m)].append(i)
	Of={}
	for s in wldsrc.load('wl/%s/%s.wld'%(d,w)):
		if not s.name.startswith('vol'): continue
		v=int(s.name[3:].split('_')[0]); n=0; seen=collections.Counter()
		for m in s.mats:
			if m.fl&1: continue
			k=K.get(rk(m)); 
			if k: Of[(v,n)]=k[min(seen[rk(m)],len(k)-1)]; seen[rk(m)]+=1
			n+=1
	return S,Of
Sc={}
for d in F:
	S,Of=kinds(d); C=collections.Counter(); miss=0
	for l in open('wl/%s/%s.tsv'%(d,w)):
		q=l.split('\t'); v=int(q[1]); c=int(q[2].split('.')[0])
		if (v,c) not in Of: miss+=1; continue
		if q[6]=='0' or q[7]=='0': C[Of[(v,c)]]+=1
	a=subprocess.run([W+'b2/lmtools.exe','lmjoint',R,'wl/'+d,w,'-offs'],capture_output=True,text=True).stdout
	for l in a.splitlines():
		if l.startswith('  off '): v,c=map(int,l.split()[1].split('.')); C[Of.get((v,c),-1)]+=1
	Sc[d]=C; print(d,'wrong',sum(C.values()),'lists of no kind',miss,'kinds',len(C))
N=len(S.mats); ch={k:min(F,key=lambda d:Sc[d][k]) for k in range(N)}; os.makedirs(out,exist_ok=True); cur='%s/%s.wld'%(F[0],w); o='%s/%s.wld'%(out,w); shutil.copy(cur,o); shutil.copy('%s/%s.aid'%(F[0],w),out)
for d in F[1:]:
	ks=[k for k in ch if ch[k]==d]
	if ks: r=subprocess.run([sys.executable,'-I','py/mixk.py',o,'%s/%s.wld'%(d,w),','.join(map(str,ks)),o],capture_output=True,text=True); print(d,'kinds',ks,r.stdout.strip(),r.stderr[-300:])
print('left',{k:(S.mats[k].raw[8:24].split(b'\0')[0].decode(),Sc[ch[k]][k],S.mats[k].num//3) for k in ch if Sc[ch[k]][k]})
