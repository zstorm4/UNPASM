# dups.py <whole .wld>...: triangles that stand twice (same corners, texture), by kinds
import sys,collections; sys.path.insert(0,'D:/unpasm-source/Output/meshwork/w4n/py'); from sib import *
for p in sys.argv[1:]:
	D=collections.defaultdict(list)
	for x in tris(p): D[(x[0],tuple(sorted(tuple(round(c,2) for c in q) for q in x[4])))].append((x[2],x[3]))
	C=collections.Counter(tuple(sorted({k for k,_ in v})) for v in D.values() if len(v)>1)
	fl=[hex(m.fl) for m in wldsrc.load(p)[0].mats]; print(p,[(k,n,[fl[i] for i in k]) for k,n in C.items()])
