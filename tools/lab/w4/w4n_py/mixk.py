# mixk.py <a.wld> <b.wld> <kinds> <out>: a with these kinds' triangles in b's order
import sys,struct,collections; sys.path.insert(0,'D:/unpasm-source/Output/meshwork/w5/py'); import wldsrc
a,b,ks,o=sys.argv[1:5]; A=wldsrc.load(a)[0]; B=wldsrc.load(b)[0]; f=bytearray(open(a,'rb').read()); base=A.voff+188*A.nv
import math
rf=lambda b:tuple(round(z,3)+0. for z in struct.unpack('<%df'%(len(b)//4),b))
va=lambda S,i:rf(S.pos[i])+rf(S.uv[i][:8])
for k in map(int,ks.split(',')):
	t=A.mats[k]; u=B.mats[k]; assert t.num==u.num and t.raw[8:24]==u.raw[8:24]
	D=collections.defaultdict(list)
	for q in range(t.first,t.first+t.num,3):
		ix=A.ix[q:q+3]; v=[va(A,i) for i in ix]; r=min(range(3),key=lambda r:v[r:]+v[:r]); D[tuple(v[r:]+v[:r])].append(ix[r:]+ix[:r])
	for q in range(0,u.num,3):
		ix=B.ix[u.first+q:u.first+q+3]; v=[va(B,i) for i in ix]; r=min(range(3),key=lambda r:v[r:]+v[:r]); g=D[tuple(v[r:]+v[:r])].pop(0); g=g[3-r:]+g[:3-r] if r else g
		assert [va(A,i) for i in g]==v
		struct.pack_into('<3I',f,base+20*(t.first+q),0,0,0) if 0 else [struct.pack_into('<I',f,base+20*(t.first+q+c),g[c]) for c in range(3)]
open(o,'wb').write(f); print('mixed',ks)
