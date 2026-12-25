import sys,struct,math,random; sys.path.insert(0,'D:/unpasm-source/Output/meshwork/w5/py'); import wldsrc
s=wldsrc.load('K3/we09multi09.wld')[0]
def nrm(k,z):
	t=s.mats[k]; P=[struct.unpack('<3f',s.pos[i]) for i in s.ix[t.first+3*z:t.first+3*z+3]]; a=[P[1][c]-P[0][c] for c in range(3)]; b=[P[2][c]-P[0][c] for c in range(3)]; n=[a[1]*b[2]-a[2]*b[1],a[2]*b[0]-a[0]*b[2],a[0]*b[1]-a[1]*b[0]]; l=math.sqrt(sum(x*x for x in n)); return [x/l for x in n]
A=[];B=[]
for l in open('x/su.txt'):
	q=l.rstrip('\n').split('\t')
	if q[0]=='L': k=q[1]
	elif q[0]=='in': (A if k.endswith('.0') else B).extend(nrm(0,z) for z in {int(x) for x in q[1].split()})
random.seed(1); best=(-1,)
def sc(L): return sum(sum(a*b for a,b in zip(n,L))>=0 for n in A)+sum(sum(a*b for a,b in zip(n,L))<0 for n in B)
def un(v): l=math.sqrt(sum(x*x for x in v)); return [x/l for x in v]
for i in range(1500): L=un([random.gauss(0,1) for _ in range(3)]); best=max(best,(sc(L),L))
for i in range(1500): L=un([x+random.gauss(0,.15) for x in best[1]]); best=max(best,(sc(L),L))
print(best,len(A)+len(B))
for k in (36,37): print(k,[round(sum(a*b for a,b in zip(nrm(k,z),best[1])),2) for z in range(s.mats[k].num//3)])
