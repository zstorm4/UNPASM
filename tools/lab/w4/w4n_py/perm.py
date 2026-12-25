# perm.py <pieces a> <pieces b> <segment> <materials,...>: b's order as numbers of a's triangles, a line a material
import sys; sys.path.insert(0,'D:/unpasm-source/Output/meshwork/w5/py'); import wldsrc
a,b=([s for s in wldsrc.load(p) if s.name==sys.argv[3]][0] for p in sys.argv[1:3])
for m in map(int,sys.argv[4].split(',')):
	f=lambda s:[tuple(s.pos[j]+s.uv[j][:8] for j in s.ix[q:q+3]) for q in range(s.mats[m].first,s.mats[m].first+s.mats[m].num,3)]
	rot=lambda t:min(t[r:]+t[:r] for r in range(3)); D={}
	for n,t in enumerate(f(a)): D.setdefault(rot(t),[]).append(n)
	print(m,*[D[rot(t)].pop(0) for t in f(b)])
