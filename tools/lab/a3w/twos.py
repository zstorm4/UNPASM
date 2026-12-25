# twos.py <volume> <mat> : the two lists of an unstripped material: for each face its reverse partner's place, and the corner turn between them
import sys;sys.path.insert(0,'.');import wm
m=wm.load('ret/%s.ape'%sys.argv[1]);x=m.mats[int(sys.argv[2])]
P=lambda c,i:tuple(round(v,3) for v in wm.pos(m,c.vb,i))
F=[[tuple(P(c,i) for i in t) for t in wm.tris(m,c)] for c in x.cl];print(x.layers,[len(f) for f in F],x.shader,x.lms)
idx={}
for j,f in enumerate(F):
	for k,t in enumerate(f): idx.setdefault(tuple(sorted(t)),[]).append((j,k))
for j,f in enumerate(F):
	o=[]
	for k,t in enumerate(f):
		q=[z for z in idx[tuple(sorted(t))] if z!=(j,k)];
		if not q: o.append('-');continue
		z=q[0];u=F[z[0]][z[1]];b=(t[1],t[0],t[2]);r=next((r for r in range(3) if b[r:]+b[:r]==u),None);o.append('%s%d%s'%('AB'[z[0]],z[1],'' if r==0 else 'r%s'%r))
	print('AB'[j],' '.join(o[:60]))
