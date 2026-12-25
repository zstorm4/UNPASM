# undrot.py <in df> <world> <kind> <out df>: an undrawn kind's triangles begun at another corner where that brings its compiled pieces nearer retail's (bw1's walklists -v: "cannot come" and "should be")
import sys,re,subprocess,os,struct,math,shutil; sys.path.insert(0,'D:/unpasm-source/Output/meshwork/w5/py'); import wldsrc
W='D:/unpasm-source/Output/meshwork/w4n/'; os.chdir(W); R='D:/unpasm-source/Original_Sources/retailxbox.mst'; i,w,k,o=sys.argv[1:5]; k=int(k); os.makedirs('x/rd',exist_ok=True); os.makedirs('x/rr',exist_ok=True)
L=open(i,newline='').read().split('\n'); ki=[n for n,l in enumerate(L) if l.startswith('#! walk kind')][k]+1; cr=L[ki].endswith('\r'); it=[]
for q in L[ki].rstrip('\r').split(' ')[3:]:
	m=re.match(r'(.*\.)(\d+)([a-z]?)\+(\d+)$',q); it+=['%s%d%s'%(m[1],int(m[2])+z,m[3]) for z in range(int(m[4]))] if m else [q]
def rot(q,r):
	if q[0]=='P': c=q[1:].split(','); return 'P'+','.join(c[r:]+c[:r])
	m=re.match(r'(.*\d)([a-c]?)$',q); return m[1]+'abc'[('abc'.index(m[2]) if m[2] else 0)+r-3 if (('abc'.index(m[2]) if m[2] else 0)+r)>2 else ('abc'.index(m[2]) if m[2] else 0)+r]
def test(T):
	M=list(L); M[ki]='#! walk tris '+' '.join(T)+('\r' if cr else ''); open('x/rd/'+w+'.txt','w',newline='').write('\n'.join(M)); e=dict(os.environ,UNPASM_STORE=W.replace('/','\\')+'x\\rd')
	subprocess.run([W+'bw1/lmtools.exe','worlds',R,'x/rr',w,'--recover'],capture_output=True,env=e); a=subprocess.run([W+'bw1/lmtools.exe','walklists',R,'x/rr','x/rr',w,'-v'],capture_output=True,text=True).stdout; b=[l for l in a.splitlines() if 'undrawn vol' in l]; n=sum('should be' in l for l in b)+5*sum('cannot come' in l for l in b); P=[]
	for l in b: P+=[tuple(map(float,x)) for x in re.findall(r'\(([-\d.]+),([-\d.]+),([-\d.]+)\)',l.split('packet')[0])]
	return n,[P[z:z+3] for z in range(0,len(P)-2,3)]
b,P=test(it); print('start',b,flush=True); s=wldsrc.load('x/rr/'+w+'.wld')[0]; m=s.mats[k]; T=[[struct.unpack('<3f',s.pos[j]) for j in s.ix[m.first+3*n:m.first+3*n+3]] for n in range(m.num//3)]
sub=lambda a,b:[a[i]-b[i] for i in range(3)]; crs=lambda a,b:[a[1]*b[2]-a[2]*b[1],a[2]*b[0]-a[0]*b[2],a[0]*b[1]-a[1]*b[0]]; dot=lambda a,b:sum(x*y for x,y in zip(a,b))
def inside(t,p):
	n=crs(sub(t[1],t[0]),sub(t[2],t[0])); l=math.sqrt(dot(n,n)) or 1; n=[x/l for x in n]
	return abs(dot(sub(p,t[0]),n))<.1 and all(dot(crs(sub(t[(e+1)%3],t[e]),sub(p,t[e])),n)/(math.dist(t[(e+1)%3],t[e]) or 1)>-.1 for e in range(3))
C=[n for n in range(len(T)) if any(all(inside(T[n],p) for p in q) for q in P)]; print('candidates',C)
for n in C:
	for r in (1,2):
		U=list(it); U[n]=rot(it[n],r); c,_=test(U)
		if c<b: it2=U; b=c; print('item',n,'from corner',r,'->',b,flush=True); best=U
		else: continue
		it_new=best
		if r==2 or True: keep=best
	if 'keep' in dir() and keep is not None: it=keep; keep=None
	if b==0: break
test(it); shutil.copy('x/rd/'+w+'.txt',o); print('best',b)
