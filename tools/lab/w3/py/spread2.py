# spread2.py <pieces.wld> <volume> <wx,wy,wz: retail's average> <n> [kinds' indices]: per material, how a walk of its triangles moves the volume's average, in float steps off retail's
import math,sys,random,collections,struct; sys.path.insert(0,'D:/unpasm-source/Output/meshwork/w3m/py'); from volsum import *
b=lambda x:struct.unpack('<i',struct.pack('<f',x))[0]
K=load(sys.argv[1],int(sys.argv[2])); W=[float(x) for x in sys.argv[3].split(',')]; N=int(sys.argv[4]); st=(0.,0.,0.,0); P=[]
import numpy as np
F=np.float32
A=[np.array(T,dtype=F).reshape(-1,3,3) for a,sh,T in K]
def add(s,a): return np.cumsum(np.concatenate([s[None],a.reshape(-1,3)]),axis=0,dtype=F)[-1]
s=np.zeros(3,F)
for a in A: P.append(s); s=add(s,a)
n=sum(len(a) for a in A)*3
# rcpss of the count, taken from the sum our own order gives is not known here: plain division, compared with the same rounding
rcp=lambda r:float(F(round(r*2**(12-math.frexp(r)[1]+1))/2**(12-math.frexp(r)[1]+1)))
R=rcp(float(sys.argv[6]))
off=lambda s:tuple(b(float(F(float(s[c])*R)))-b(W[c]) for c in range(3))
print("now",off(s),"sum",s,"rcp",R); random.seed(3)
for k in (map(int,sys.argv[5].split(',')) if sys.argv[5]!="-" else range(len(K))):
	C=collections.Counter(); m=len(A[k])
	for q in range(N):
		t=list(range(m))
		for z in range(max(2,m//12)): i=random.randrange(m); x=t.pop(i); t.insert(max(0,min(m-1,i+random.randrange(-12,13))),x)
		s=add(P[k],A[k][t])
		for j in range(k+1,len(K)): s=add(s,A[j])
		C[off(s)]+=1
	print(k,K[k][0],m,len(C),'states, hits',C[(0,0,0)],C.most_common(4))
