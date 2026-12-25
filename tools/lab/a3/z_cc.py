# lists of grdccolos01 whose compiled pattern grdccolos00 has too: the order each .ape writes, against the other's
import sys
sys.path.insert(0,'D:/unpasm-source/Output/meshwork/a3w/work');import wm,struct,collections
src=open('py/artdiff.py').read().replace('\nmain()\n','\n');exec(src)
def lists(n):
	global SZ
	m=wm.load('../ret_raw/%s.ape'%n);P='../a2/s145ape/%s.ape'%n;SZ=sizes(P);S=rd(P);out=[]
	for mi,x in enumerate(m.mats):
		for ci,c in enumerate(x.cl):
			t=wm.tris(m,c);lo=min(min(q) for q in t);idx={}
			pat=tuple(tuple(i-lo for i in q) for q in t);out.append((mi,ci,len(t),lo,pat,c,m))
	return m,S,out
A=lists('grdccolos00');B=lists('grdccolos01')
H=collections.defaultdict(list)
for q in A[2]: H[(q[4],len(q[5].strips))].append(q)
for q in B[2]:
	h=H.get((q[4],len(q[5].strips)))
	if q[0]==3 or q[2]>=12: print('01 m%d c%d faces %d'%q[:3],'shared' if h else 'own',[(p[0],p[1]) for p in h] if h else '')
print('--')
ma,mb=A[0],B[0];x,y=ma.mats[4],mb.mats[3];print(struct.unpack('<3f',x.avg),struct.unpack('<3f',y.avg),x.layers,y.layers)
for c,d in zip(x.cl,y.cl):
	tc,td=wm.tris(ma,c),wm.tris(mb,d);pc=[wm.pos(ma,c.vb,i) for t in tc for i in t];pd=[wm.pos(mb,d.vb,i) for t in td for i in t]
	print(len(tc),'corners equal',sum(a==b for a,b in zip(pc,pd)),'of',len(pc),max(max(abs(a[k]-b[k]) for k in range(3)) for a,b in zip(pc,pd)))
