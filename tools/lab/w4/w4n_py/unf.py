import sys; sys.path.insert(0,'D:/unpasm-source/Output/meshwork/w4n/py'); from sib import *
a,b,mi=sys.argv[1],sys.argv[2],int(sys.argv[3]); tex=None
A=[x for x in tris(a) if x[2]==mi]; tex=A[0][0]; B=[x for x in tris(b,tex)]
rd=lambda p:tuple(round(c,1) for c in p)
KB={}
for i,x in enumerate(B): KB[tuple(sorted(map(rd,x[4])))]=i
KA={tuple(sorted(map(rd,x[4]))) for x in A}
vb=collections.defaultdict(list)
for i,x in enumerate(B):
	for p in x[4]: vb[rd(p)].append(i)
sk=B and collections.Counter(B[KB[k]][2] for k in KA if k in KB).most_common(1)[0][0]
lack=[i for i,x in enumerate(B) if x[2]==sk and tuple(sorted(map(rd,x[4]))) not in KA]
print('sib kind',sk,'has',sum(x[2]==sk for x in B),'lacked by us (in-kind numbers):',[B[i][3] for i in lack][:200])
for n,x in enumerate(A):
	k=tuple(sorted(map(rd,x[4])))
	if k not in KB: print(n,[('c%d'%sum(1 for i in vb[rd(p)] )) if rd(p) in vb else 'new' for p in x[4]],[rd(p) for p in x[4]])
