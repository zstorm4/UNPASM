# kindmove.py <folder> <vol> <kind name> <n> : how a volume's sum moves (x,y,z steps of the end sum) when one material's runs of triangles move about, near and far
import sys,random,collections,math; sys.path.insert(0,'D:/unpasm-source/Output/meshwork/w3m/py'); from volsum import *
K=load('wl/%s/we09multi09.wld'%sys.argv[1],int(sys.argv[2])); P=[]; st=(0.,0.,0.,0)
for nm,sh,T in K: P.append(st); st=run(st,T)
u=[2.0**(math.frexp(st[c])[1]-24) for c in range(3)]; random.seed(4)
for k in [i for i,q in enumerate(K) if q[0]==sys.argv[3]]:
	C=collections.Counter()
	for n in range(int(sys.argv[4])):
		t=list(K[k][2]); m=len(t)
		for q in range(3): a=random.randrange(m); l=random.randrange(1,max(2,m//6)); r=t[a:a+l]; del t[a:a+l]; b=random.randrange(len(t)+1); t[b:b]=r
		s=run(P[k],t)
		for q in range(k+1,len(K)): s=run(s,K[q][2])
		C[tuple(int(round((s[c]-st[c])/u[c])) for c in range(3))]+=1
	print(k,K[k][0],len(K[k][2]),C.most_common(8),flush=True)
