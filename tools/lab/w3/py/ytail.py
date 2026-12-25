# ytail.py <pieces> <vol>: per material the range of each running sum, and how shuffles of it move the end sum (steps)
import sys,random,collections,math; sys.path.insert(0,'D:/unpasm-source/Output/meshwork/w3m/py'); from volsum import *
K=load(sys.argv[1],int(sys.argv[2])); P=[]; st=(0.,0.,0.,0)
for nm,sh,T in K: P.append(st); st=run(st,T)
u=[2.0**(math.frexp(st[c])[1]-24) for c in range(3)]; random.seed(4); print('end',st,u)
for k in range(int(sys.argv[3]),len(K)):
	lo=[1e9]*3; hi=[-1e9]*3; s=P[k]
	for t in K[k][2]:
		for p in t:
			s=(f32(s[0]+p[0]),f32(s[1]+p[1]),f32(s[2]+p[2]),0)
			for c in range(3): lo[c]=min(lo[c],s[c]); hi[c]=max(hi[c],s[c])
	C=[collections.Counter() for c in range(3)]
	for n in range(60):
		t=list(K[k][2]); random.shuffle(t); s=run(P[k],t)
		for q in range(k+1,len(K)): s=run(s,K[q][2])
		for c in range(3): C[c][int(round((s[c]-st[c])/u[c]))]+=1
	print(k,K[k][0],K[k][1],len(K[k][2]),'y',round(lo[1]),round(hi[1]),*['xyz'[c]+str(sorted(C[c].items(),key=lambda q:-q[1])[:5]) for c in range(3)],flush=True)
