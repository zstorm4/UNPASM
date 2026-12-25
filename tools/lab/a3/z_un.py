import sys, struct; seg,mt=int(sys.argv[2]),int(sys.argv[3]); sys.argv.append(sys.argv[1]); 
src = open('py/artdiff.py').read().replace('\nmain()\n', '\n'); exec(src)
SZ = sizes(sys.argv[1]); nm,sk,M,V,I=rd(sys.argv[1])[seg]
f,n=struct.unpack_from('<2I',M[mt],1524); a=I[f:f+n]
P=[struct.unpack_from('<3f',v,0) for v in V]
for k in range(0,n,3): print(k//3,a[k:k+3],[tuple(round(c,4) for c in P[i]) for i in a[k:k+3]])
