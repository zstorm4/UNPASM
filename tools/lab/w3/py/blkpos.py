# blkpos.py <pieces.wld> <volume> <retail's average> <about 1/corners>: the average with each material moved to each other place among the volume's (float steps off)
import math,sys,struct; sys.path.insert(0,'D:/unpasm-source/Output/meshwork/w3m/py'); from volsum import *
b=lambda x:struct.unpack('<i',struct.pack('<f',x))[0]
W=[f32(float(x)) for x in sys.argv[3].split(',')]; r=float(sys.argv[4]); e=12-math.frexp(r)[1]+1
K=load(sys.argv[1],int(sys.argv[2]))
def tot(L):
	st=(0.,0.,0.,0)
	for q in L: st=run(st,q[2])
	return st
s=tot(K)
for d in range(-3,4):
	R=(round(r*2**e)+d)/2**e; print(d,R,tuple(b(f32(s[c]*R))-b(W[c]) for c in range(3)))
R=(round(r*2**e)+(int(sys.argv[5]) if len(sys.argv)>5 else 0))/2**e; off=lambda s:tuple(b(f32(s[c]*R))-b(W[c]) for c in range(3))
print('sum',s,'wanted about',[round(W[c]/R,3) for c in range(3)])
if len(sys.argv)>5:
	for k in range(len(K)):
		o=[]
		for j in range(len(K)):
			if j==k: continue
			L=K[:k]+K[k+1:]; L.insert(j,K[k]); o.append((j,off(tot(L))))
		z=[q for q in o if max(map(abs,q[1]))<=1]; print(k,K[k][0],'near:',z)
