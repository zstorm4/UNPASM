# the solved order of <from mesh> material 0 as (ring, column), turned to <to mesh>'s start
import sys
A,Af,B,tol=sys.argv[1],sys.argv[2],sys.argv[3],float(sys.argv[4])
code=open('z_dome2.py').read().replace("import sys\n","",1)
def load(n,t):
	G={'sys':sys};sys.argv=['x',n,'0',str(t)];exec(code.replace("print(","(lambda *a:None)("),G);return G
a=load(A,tol);b=load(B,tol);wm=a['wm']
src=open('py/artdiff.py').read().replace('\nmain()\n','\n');exec(src);SZ=sizes(Af);S=rd(Af);import struct
seq=None
for (nm,sk,M,V,I) in S:
	for m_ in M:
		f,n=struct.unpack_from('<2I',m_,1524)
		if n//3!=len(a['tr']): continue
		pos=[struct.unpack_from('<3f',v,0) for v in V];allp=list(a['rep']);near={}
		def at(i):
			if i not in near: near[i]=a['at'][a['rep'][min(allp,key=lambda q:sum((q[k]-pos[i][k])**2 for k in range(3)))]]
			return near[i]
		seq=[tuple(at(i) for i in I[f+q:f+q+3]) for q in range(0,n,3)];break
N=a['N'];sa=a['at'][a['rep'][a['P'][a['idx'][0]]]][1];sb=b['at'][b['rep'][b['P'][b['idx'][0]]]][1];d=sb-sa;print('start',sa,sb)
rot=a['rot'];F={}
for q in b['tr']:
	k=tuple(b['at'][b['rep'][b['P'][i]]] for i in q);F.setdefault(rot(k),[]).append((k,q))
out=[]
for t in seq:
	u=tuple((r,(c+d)%N if r>=0 else 0) for r,c in t);k,q=F[rot(u)].pop(0);j=k.index(u[0]);out.append((q[j],q[(j+1)%3],q[(j+2)%3]))
seen=[];S_=set()
for q in out:
	for v in q:
		if v not in S_: S_.add(v);seen.append(v)
g=a['g'];s=[0.0]*3
for q in out:
	for v in q: p=b['P'][v];s=[g(s[k]+p[k]) for k in range(3)]
inv=g(1.0/(3*len(out)));print('first uses in order',seen==sorted(seen),'average',[g(v*inv)==w for v,w in zip(s,b['want'])],[g(v*inv) for v in s],b['want'])
open('try_%s.txt'%B,'w').write('%s %d: %s\n'%(B,b['c'].list[1],' '.join('%d,%d,%d'%q for q in out)))
