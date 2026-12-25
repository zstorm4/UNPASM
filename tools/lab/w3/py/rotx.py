# rotx.py <pieces> <vol>: what turning (or swapping with a neighbour) each triangle near a crossing does to the end sum, in sum steps
import sys,math; sys.path.insert(0,'D:/unpasm-source/Output/meshwork/w3m/py'); from volsum import *
K=load(sys.argv[1],int(sys.argv[2])); s=(0.,0.,0.,0); e=[0]*3; X=[]; P=[]
for k,(nm,sh,T) in enumerate(K):
	P.append(s)
	for n,t in enumerate(T):
		for p in t:
			s=run(s,[[p]])
			for c in range(3):
				x=math.frexp(s[c])[1]
				if x!=e[c] and max(x,e[c])>17: X.append((k,n,'xyz'[c],max(x,e[c])-1))
				e[c]=x
E=s; u=[2.0**(math.frexp(E[c])[1]-24) for c in range(3)]
def end(k,T):
	s=run(P[k],T)
	for q in K[k+1:]: s=run(s,q[2])
	return tuple(round((s[c]-E[c])/u[c]) for c in range(3))
for k,n,c,b in X:
	T=K[k][2]; o=[]
	for r in (1,2): V=list(T); V[n]=V[n][r:]+V[n][:r]; o.append(end(k,V))
	V=list(T)
	for j in range(max(0,n-3),min(len(T),n+4)):
		if j!=n: W=list(T); W[n],W[j]=W[j],W[n]; o.append((j-n,end(k,W)))
	print(k,K[k][0],n,c,'2^%d'%b,'turned',o[:2],'swapped',o[2:],flush=True)
