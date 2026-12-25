import sys,collections; sys.path.insert(0,'D:/unpasm-source/Output/meshwork/w5c/py'); from sib import *
a,b=sys.argv[1:3]; mv=[float(x) for x in sys.argv[4].split(',')]; import math; A=math.radians(float(sys.argv[3])); co,si=math.cos(A),math.sin(A)
move=lambda p:(p[0]*co+p[2]*si+mv[0],p[1]+mv[1],-p[0]*si+p[2]*co+mv[2])
q=lambda P:frozenset(tuple(round(c/2) for c in p) for p in P)
S=collections.defaultdict(list)
for i,x in enumerate(tris(b)): S[q([move(p) for p in x[4]])].append((i,x[0]))
C=collections.Counter(); T=collections.Counter()
for x in tris(a):
	T[x[0]]+=1; h=S.get(q(x[4]))
	if h: C[(x[0],h[0][1])]+=1
print([(k,v,T[k[0]]) for k,v in C.most_common(40)])
