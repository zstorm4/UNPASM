import sys,random; sys.path.insert(0,'D:/unpasm-source/Output/meshwork/w3m/py'); from volsum import *
import collections
v=int(sys.argv[2]); K=load(sys.argv[1],v); st=(0.,0.,0.,0); P=[]
for nm,sh,T in K: P.append(st); st=run(st,T)
u=[float(x) for x in sys.argv[3].split(',')]; w=[float(x) for x in sys.argv[4].split(',')]; print('wanted',[(w[c]-st[c])/u[c] for c in range(3)]); random.seed(2)
for k in range(len(K)):
	C=collections.Counter()
	for n in range(int(sys.argv[5])):
		t=list(K[k][2]); m=len(t)
		# a few runs moved a little way
		for q in range(max(2,m//12)): i=random.randrange(m); x=t.pop(i); t.insert(max(0,min(m-1,i+random.randrange(-12,13))),x)
		s=run(P[k],t)
		for q in range(k+1,len(K)): s=run(s,K[q][2])
		C[tuple(int(round((s[c]-st[c])/u[c])) for c in range(3))]+=1
	print(k,K[k][0],len(K[k][2]),C.most_common(5))
