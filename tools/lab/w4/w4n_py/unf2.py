import sys; sys.path.insert(0,'D:/unpasm-source/Output/meshwork/w4n/py'); from sib import *
a,b,k=sys.argv[1],sys.argv[2],int(sys.argv[3]); rd=lambda p:tuple(round(c,1) for c in p)
KB={tuple(sorted(map(rd,x[4]))) for x in tris(b)}
uk=lambda U:tuple(round((U[(c+1)%3][z]-U[c][z])*50) for c in range(3) for z in range(2))
B=collections.defaultdict(list)
for i,x in enumerate(tris(b)):
	for r in range(3): B[(x[0],uk(x[5][r:]+x[5][:r]))].append((i,x[1],r))
for n,x in enumerate(y for y in tris(a) if y[2]==k):
	if tuple(sorted(map(rd,x[4]))) not in KB: print(n,x[0],[rd(p) for p in x[4]],'uv like',[(g[1],g[0]) for g in B[(x[0],uk(x[5]))][:6]])
