import sys; sys.argv=[sys.argv[0]]+sys.argv[1:]; sys.path.insert(0,'D:/unpasm-source/Output/meshwork/w4n/py'); from sib import *
a,b,mi=sys.argv[1],sys.argv[2],int(sys.argv[3])
G=collections.defaultdict(list)
for i,x in enumerate(tris(b)):
	r,k=key(x[4]); G[(x[0],k,tuple(round(x[4][r][c]) for c in range(3)))].append((i,x[2],x[3]))
out=[]
for x in tris(a):
	if x[2]!=mi or x[1]!=(int(sys.argv[4]) if len(sys.argv)>4 else 0): continue
	r,k=key(x[4]); g=G.get((x[0],k,tuple(round(x[4][r][c]) for c in range(3)))); g=[(q[1],q[2]) for q in g] if g else None
	if out and g and out[-1] and out[-1][-1][0]==g[0][0] and out[-1][-1][1]+1==g[0][1]: out[-1][-1]=g[0]
	else: out.append([g[0],g[0]] if g else None)
print(len(out),' '.join('%d:%d-%d'%(o[0][0],o[0][1],o[1][1]) if o else '?' for o in out)[:1800])
