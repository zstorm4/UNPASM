import sys;sys.path.insert(0,'D:/unpasm-source/Output/meshwork/a3w/work');import wm
n=sys.argv[1];m=wm.load('../ret_raw/%s.ape'%n);print([(v['n'],v['inf']) for v in m.vbs])
used={}
for mi,x in enumerate(m.mats):
	for c in x.cl:
		s=set(i for t in wm.tris(m,c) for i in t);print('m%d'%mi,x.layers,'vb',c.vb,'idx',min(s),max(s),len(s),'faces',len(wm.tris(m,c)))
		used.setdefault(c.vb,set()).update(s)
for vb,v in enumerate(m.vbs):
	un=[i for i in range(v['n']) if i not in used.get(vb,set())];print('vb',vb,'undrawn verts',un[:4],'..',un[-3:],len(un))
C=[c for c in m.coll];print('coll tris',len(C),'packets',len(set((c[0],c[1]) for c in C)))
import collections
print(collections.Counter((c[2],c[3]) for c in C))
U=[c for c in C if any(i not in used.get(c[4],set()) for i in c[5:8])];print(len(U));print(U[:16])
own={}
for mi,x in enumerate(m.mats):
	for c in x.cl:
		for t in wm.tris(m,c):
			for i in t: own[(c.vb,i)]=mi
L=collections.OrderedDict()
for c in C: L.setdefault((c[0],c[1],c[2],c[3]),[]).append('m%s'%own.get((c[4],c[5]),'U'))
last=None
for k,v in L.items(): print(k,' '.join('%s*%d'%(a,b) for a,b in collections.Counter(v).items()),end=' | ' )
