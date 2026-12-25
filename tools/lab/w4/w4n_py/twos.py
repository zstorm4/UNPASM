# twos.py <folder> <world> <out folder> <kind,...>: two-sided kinds: each compiled list is its fronts in the source's order and then its backs in theirs; one order that all lists allow, near the one now
import sys,struct,math,collections,subprocess,re,os,shutil,heapq; sys.path.insert(0,'D:/unpasm-source/Output/meshwork/w5/py'); import wldsrc
d,w,out,ks=sys.argv[1:5]; W='D:/unpasm-source/Output/meshwork/w4n/'; os.chdir(W); R='D:/unpasm-source/Original_Sources/retailxbox.mst'; ks=[int(k) for k in ks.split(',')]
log=subprocess.run([W+'../w1/i11/lmtools.exe','walklists',R,d,'wl/'+d,w,'-wld','-v'],capture_output=True,text=True).stdout; shutil.copy(d+'/'+w+'.aid','wl/'+d)
subprocess.run([W+'b7/lmtools.exe','lmjoint',R,'wl/'+d,w,'-listof','x/lo_%s.txt'%w],capture_output=True); wrong=collections.defaultdict(list)
for l in log.splitlines():
	m=re.match(r'\s+\S+ (\d+\.\d+) \S+ two-sided \d: source order of the compiled list (.*)',l)
	if m: wrong[m[1]].append([int(x.rstrip('r')) for x in m[2].split()])
WR={q[1]+'.'+q[2] for q in (l.split('\t') for l in open('wl/%s/%s.tsv'%(d,w))) if q[6]=='0'}
A=wldsrc.load(d+'/'+w+'.wld')[0]; P=wldsrc.load('wl/'+d+'/'+w+'.wld'); f=bytearray(open(d+'/'+w+'.wld','rb').read()); base=A.voff+188*A.nv
L=collections.defaultdict(list)
for l in open('x/lo_%s.txt'%w): s,m,i,k=l.split(); L[k].append((int(s),int(m),int(i)))
F=lambda s,ix:[struct.unpack('<3f',s.pos[j]) for j in ix]; sub=lambda a,b:[a[i]-b[i] for i in range(3)]; crs=lambda a,b:[a[1]*b[2]-a[2]*b[1],a[2]*b[0]-a[0]*b[2],a[0]*b[1]-a[1]*b[0]]; dot=lambda a,b:sum(x*y for x,y in zip(a,b)); nr=lambda T:crs(sub(T[1],T[0]),sub(T[2],T[0]))
def inside(T,p):
	n=nr(T); l=math.sqrt(dot(n,n)) or 1; n=[x/l for x in n]
	return abs(dot(sub(p,T[0]),n))<.02 and all(dot(crs(sub(T[(i+1)%3],T[i]),sub(p,T[i])),n)/(math.dist(T[(i+1)%3],T[i]) or 1)>-.03 for i in range(3))
for k in ks:
	t=A.mats[k]; N=t.num//3; T=[F(A,A.ix[t.first+3*n:t.first+3*n+3]) for n in range(N)]; ch=[]; cn=[]; tex=t.raw[8:24]
	for key,E in L.items():
		s=P[E[0][0]]; m=s.mats[E[0][1]]
		if m.raw[8:24]!=tex: continue
		E.sort(); I=[]; us=set()
		for si,mi,i in E:
			q=F(P[si],P[si].ix[P[si].mats[mi].first+3*i:P[si].mats[mi].first+3*i+3]); c=[(n,dot(nr(T[n]),nr(q))>0) for n in range(N) if all(inside(T[n],p) for p in q)]; ex=[x for x in c if sorted(T[x[0]])==sorted(q) and x not in us]; c=ex or [x for x in c if x not in us] or c; I.append(c[0] if c else None); us.update(ex[:1])
		if sum(x is not None for x in I)<.9*len(I): continue
		o=list(range(len(I))); short='.'.join(key.split('.')[:2])
		for p in wrong.get(short,[]) if key in WR else []:
			if len(p)==len(I) and not p==o: o=p; wrong[short].remove(p); print('  kind',k,'list',key,len(I),'put'); break
		for side in(True,False):
			c=[]; [c.append(I[z][0]) for z in o if I[z] is not None and I[z][1]==side and (not c or c[-1]!=I[z][0])]; ch.append(c); cn.append(key+('f' if side else 'b'))
	To=collections.defaultdict(set); In=collections.Counter()
	for c in ch:
		for a,b in zip(c,c[1:]):
			if b not in To[a]: To[a].add(b); In[b]+=1
	H=[n for n in range(N) if In[n]==0]; heapq.heapify(H); O=[]; left=set(range(N)); bad=0
	while left:
		if H: a=heapq.heappop(H)
		else:
			a=min(left,key=lambda n:(In[n],n)); bad+=1; q=[a]; seen=set()
			# (a circle, to be seen)
			while q[-1] not in seen: seen.add(q[-1]); q.append(next(x for x in left if q[-1] in To[x]))
			cy=q[q.index(q[-1]):][::-1]; print('   circle',cy,[[kk for kk,c in zip(cn,ch) if any(x==(u,v) for x in zip(c,c[1:]))] for u,v in zip(cy,cy[1:])])
		if a not in left: continue
		left.discard(a); O.append(a)
		for b in To[a]:
			In[b]-=1
			if In[b]==0 and b in left: heapq.heappush(H,b)
	print('kind',k,N,'chains',len(ch),'moved',sum(x!=y for x,y in enumerate(O)),'circles',bad)
	for n,z in enumerate(O):
		for e in range(3): struct.pack_into('<I',f,base+20*(t.first+3*n+e),A.ix[t.first+3*z+e])
os.makedirs(out,exist_ok=True); open(out+'/'+w+'.wld','wb').write(f); shutil.copy(d+'/'+w+'.aid',out)
