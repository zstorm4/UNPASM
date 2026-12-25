# glue.py <folder> <world> <kind> <out chain>: the quads the lists let stand together, as rows for walkjoin -chain (what stands before the one stands before the other)
import sys,struct,collections,subprocess,os; sys.path.insert(0,'D:/unpasm-source/Output/meshwork/w5/py'); import wldsrc
os.chdir('D:/unpasm-source/Output/meshwork/w3m'); d,w,k,out=sys.argv[1:5]; s=wldsrc.load(d+'/'+w+'.wld')[0]; t=s.mats[int(k)]; N=t.num//3
T=[[tuple(round(c,2) for c in struct.unpack('<3f',s.pos[i])) for i in s.ix[t.first+3*z:t.first+3*z+3]] for z in range(N)]
subprocess.run([os.getcwd()+'/y33/lmtools.exe','walkjoin','D:/unpasm-source/Original_Sources/retailxbox.mst',d,'data','x/wj',w,k,'-all','-links','-charts','-dump','x/gl.txt','-order','x/_t'],capture_output=True)
A=[set() for _ in range(N)]
for l in open('x/gl.txt'): a,b=map(int,l.split()); A[a].add(b)
E=collections.defaultdict(list)
for z,P in enumerate(T): E[(P[0],P[2])].append(z)
Q=set()
for z,P in enumerate(T):
	c=[y for y in E.get((P[2],P[0]),[]) if y!=z]
	if len(c)==1 and len(E[(P[0],P[2])])==1: Q.add((min(z,c[0]),max(z,c[0])))
if len(sys.argv)>5: X={tuple(sorted(map(int,l.split()))) for l in open(sys.argv[5])}; Q={q for q in Q if q not in X}
Q=sorted(Q,key=lambda q:q[1]-q[0]); up=list(range(N))
def rt(i):
	while up[i]!=i: i=up[i]
	return i
G=[set(x) for x in A]; mem={i:[i] for i in range(N)}; ok=[]; no=[]
def path(a,b):
	# a way from a to b by others
	seen={a}; st=[rt(m) for m in G[a] if rt(m)!=b and rt(m)!=a]
	st=list(set(st)); seen|=set(st)
	while st:
		x=st.pop()
		for m in G[x]:
			m=rt(m)
			if m==b: return True
			if m not in seen: seen.add(m); st.append(m)
	return False
for a,b in Q:
	x,y=rt(a),rt(b)
	if x==y: continue
	if b!=a+1 and (path(x,y) or path(y,x)): no.append((a,b)); continue
	up[y]=x; G[x]|=G[y]; mem[x]+=mem[y]; ok.append((a,b))
print('quads',len(Q),'may stand together',len(ok),'of them not now',sum(b!=a+1 for a,b in ok),'the lists say apart',len(no),no[:40])
rows=[]
for a,b in ok:
	first,sec=(a,b) if b in A[a] or a not in A[b] else (b,a)
	if b in A[a] or a in A[b]: rows.append('%d %d'%(first,sec))
	for m in A[first]:
		if m!=sec and rt(m)!=rt(sec): rows.append('%d %d'%(sec,m))
	for m in range(N):
		if sec in A[m] and m!=first and rt(m)!=rt(first): rows.append('%d %d'%(m,first))
open(out,'w').write('\n'.join(rows)); open(out+'.pairs','w').write('\n'.join('%d %d %d'%((a,b) if b in A[a] or a not in A[b] else (b,a),) if 0 else '%d %d %d'%(((a,b) if b in A[a] or a not in A[b] else (b,a))+((1 if b in A[a] or a in A[b] else 0),)) for a,b in ok))
known=[(a,b) if b in A[a] else (b,a) for a,b in ok if b in A[a] or a in A[b]]; unk=[(a,b) for a,b in ok if not(b in A[a] or a in A[b])]
import math
ce=lambda z:[sum(p[c] for p in T[z])/3 for c in range(3)]
H=collections.Counter()
for a,b in known: p,q=ce(a),ce(b); H[round(math.degrees(math.atan2(q[2]-p[2],q[0]-p[0]))/45)]+=1
print('known direction',len(known),'unknown',len(unk),'of them not now',sum(b!=a+1 for a,b in unk),'way from first to second',sorted(H.items()))
