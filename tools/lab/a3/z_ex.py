# z_ex.py <ape> <seg> <wx> <wy> <wz>: per material: running float sum and exact sum, the running range, against the wanted
import sys, struct; a=sys.argv; seg=int(a[2]); w=[float(x) for x in a[3:6]]; sys.argv=[a[0],a[1],a[1]]
src = open('py/artdiff.py').read().replace('\nmain()\n', '\n'); exec(src)
SZ = sizes(a[1]); nm,sk,M,V,I=rd(a[1])[seg]
g=lambda x: struct.unpack('<f',struct.pack('<f',x))[0]
P=[struct.unpack_from('<3f',v,0) for v in V]; s=[0.0]*3; e=[0.0]*3; n=0
for j,m in enumerate(M):
	f,c=struct.unpack_from('<2I',m,1524); lo=s[:]; hi=s[:]
	for i in I[f:f+c]:
		for k in range(3): s[k]=g(s[k]+P[i][k]); e[k]+=P[i][k]; lo[k]=min(lo[k],s[k]); hi[k]=max(hi[k],s[k])
	n+=c; print('m%d'%j,c//3,'sum',['%.8g'%x for x in s],'err',['%.3g'%(s[k]-e[k]) for k in range(3)],'range',['%.4g..%.4g'%(lo[k],hi[k]) for k in range(3)])
print('want',['%.8g'%(x*n) for x in w],'err',['%.3g'%(w[k]*n-e[k]) for k in range(3)])
