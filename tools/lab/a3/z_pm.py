# z_pm.py <ape> <seg> <wx> <wy> <wz> [max]: the centre's steps off for the materials' orders (all of them, or drawn), nearest first
import sys, struct, itertools, random, collections, ctypes; import numpy as np
a=sys.argv; seg=int(a[2]); w=np.array([np.float32(float(x)) for x in a[3:6]]); mx=int(a[6]) if len(a)>6 else 5000; sys.argv=[a[0],a[1],a[1]]
src = open('py/artdiff.py').read().replace('\nmain()\n', '\n'); exec(src)
SZ = sizes(a[1]); nm,sk,M,V,I=rd(a[1])[seg]
P=np.array([struct.unpack_from('<3f',v,0) for v in V],np.float32); B=[]
for m in M:
	f,c=struct.unpack_from('<2I',m,1524); B.append(P[I[f:f+c]])
def st(x,y):
	x=x.view(np.int32).astype(np.int64); y=y.view(np.int32).astype(np.int64); return x-y
n=sum(len(b) for b in B)
def run(o): return np.cumsum(np.concatenate([[np.zeros(3,np.float32)]]+[B[i] for i in o]),axis=0,dtype=np.float32)[-1]
s0=run(range(len(B)))
# the factor (rcpss) from the wanted, by the largest axis
import math
def rcp(n):
	import subprocess; return None
R=None
for d in range(-4000,4000):
	r=np.frombuffer(struct.pack('<i',struct.unpack('<i',struct.pack('<f',1.0/n))[0]+d*2048-(struct.unpack('<i',struct.pack('<f',1.0/n))[0]%2048)),np.float32)[0]
	k=np.abs(st((s0*r).astype(np.float32),w)); 
	if R is None or k[1]+k[2]<R[0]: R=(k[1]+k[2],r)
r=R[1]; print('factor*n',float(r)*n,'now',st((s0*r).astype(np.float32),w))
L=len(B); it=itertools.permutations(range(L)) if math.factorial(L)<=mx else (random.Random(1).sample(range(L),L) for _ in range(mx))
out=[]
for o in it: k=st((run(o)*r).astype(np.float32),w); out.append((int(np.abs(k).sum()),k.tolist(),o))
out.sort(key=lambda q:q[0])
for q in out[:25]: print(q)
