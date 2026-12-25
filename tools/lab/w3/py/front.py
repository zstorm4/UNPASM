# front.py <C1> <kind> <links> <vol> <index in vol> <coord> <wanted steps>: closures of single items put first (after nothing), legal by the links; what the volume's coordinate does. prints item, size, steps
import sys,collections,struct; sys.path.insert(0,'D:/unpasm-source/Output/meshwork/w3m/py'); from volsum import *
import math
d,k,f,v,ix,c=sys.argv[1:7]; k=int(k); v=int(v); ix=int(ix); c=int(c); B=collections.defaultdict(set)
for l in open(f): a,b=map(int,l.split()); B[b].add(a)
def anc(z):
	s={z}; q=[z]
	while q:
		x=q.pop()
		for y in B[x]:
			if y not in s: s.add(y); q.append(y)
	return s
W=wldsrc.load(d+'/we09multi09.wld')[0]; t=W.mats[k]; I=[[struct.unpack('<3f',W.pos[j]) for j in W.ix[t.first+3*z:t.first+3*z+3]] for z in range(t.num//3)]
K=load('wl/%s/we09multi09.wld'%d,v); st=(0.,0.,0.,0)
for q in K[:ix]: st=run(st,q[2])
U=K[ix][2]
# each piece's item: whole ones by corners, cut ones by lying in the item (plane and bounds), the pieces standing in item order
key=lambda t:tuple(sorted(tuple(round(x,2) for x in p) for p in t)); W1={}
for z,q in enumerate(I): W1.setdefault(key(q),[]).append(z)
own=[W1[key(q)][0] if key(q) in W1 else None for q in U]; print('pieces',len(U),'not whole',own.count(None))
def end(U):
	s=run(st,U)
	for q in K[ix+1:]: s=run(s,q[2])
	return s
e=end(U); u=2.0**(math.frexp(e[c])[1]-24); seen=set()
for z in range(len(I)):
	A=anc(z); P=[n for n,o in enumerate(own) if o in A]; g=tuple(P)
	if not P or g in seen or P==list(range(len(P))): continue
	seen.add(g); V=[U[n] for n in P]+[q for n,q in enumerate(U) if n not in set(P)]; s=end(V); r=round((s[c]-e[c])/u)
	if r: print(z,len(A),len(P),r,end='; ')
print()
