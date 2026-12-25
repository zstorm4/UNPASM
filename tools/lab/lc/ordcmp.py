# ordcmp.py <our .wld> <designers' .wld> [-v] : pasm's triangle order (kinds by first appearance over the world, then the file's order) in both sources, over triangles paired bit by bit:
# are kinds and lists in the same order; and for each edge-sharing pair in one file order (the lightmapper's links: LightingSolution.cpp 1776), does the order of the two agree.
import sys,struct,collections; import geocmp as G
def seq(T):
	K={}; r=[]; 
	for t in T: K.setdefault((t[0],t[1],t[2],t[5]),len(K)); r.append(K[(t[0],t[1],t[2],t[5])])
	o=sorted(range(len(T)),key=lambda i:(r[i],i)); s=[0]*len(T)
	for n,i in enumerate(o): s[i]=n
	return s,r,len(K)
def rd(p):
	o,T=G.rd(p); a=open(p,'rb').read(); return T
import geocmp
src=open('geocmp.py').read()
if __name__=='__main__':
	A,B=G.rd2(sys.argv[1]),G.rd2(sys.argv[2]); sa,ka,na=seq(A); sb,kb,nb=seq(B); print('kinds ours',na,'designers',nb)
	key=lambda t:tuple(sorted(v[:12] for v in t[3])); D=collections.defaultdict(list)
	for i in sorted(range(len(A)),key=lambda i:sa[i]): D[key(A[i])].append(i)
	m={}
	for j in sorted(range(len(B)),key=lambda j:sb[j]):
		h=D.get(key(B[j]))
		if h:
			q=[i for i in h if A[i][0]==B[j][0]] or h; m[j]=q[0]; h.remove(q[0])
	print('paired',len(m),'of',len(A),len(B)); J=sorted(m,key=lambda j:sb[j]); S=[sa[m[j]] for j in J]; print('steps back in our order along the designers\':',sum(y<x for x,y in zip(S,S[1:])))
	seen=[]; 
	for j in J:
		if not seen or seen[-1][0]!=kb[j]: seen.append([kb[j],B[j][0],collections.Counter()])
		seen[-1][2][ka[m[j]]]+=1
	if '-v' in sys.argv:
		for k in seen: print('  designers kind',k[0],k[1],'ours',dict(k[2]))
	turn=sum(tuple(v[:12] for v in A[m[j]][3])!=tuple(v[:12] for v in B[j][3]) for j in J); print('first corner / turning differs',turn)
	P=lambda v:tuple(round(x*50) for x in struct.unpack_from('<3f',v,0)); E=collections.defaultdict(list)
	for j in J:
		c=[P(v) for v in B[j][3]]
		for k in range(3): E[tuple(sorted((c[k],c[(k+1)%3])))].append(j)
	bad=set(); n=0
	for e,v in E.items():
		for x in range(len(v)):
			for y in range(x):
				p,q=v[x],v[y]; n+=1
				if (sb[p]<sb[q])!=(sa[m[p]]<sa[m[q]]): bad.add((min(p,q),max(p,q)))
	print('edge pairs',n,'in the other order',len(bad))
	for p,q in sorted(bad)[:40]: print('  ',B[p][0],'fl %x/%x'%B[p][1:3],B[q][0],'fl %x/%x'%B[q][1:3],[[round(x,1) for x in struct.unpack_from('<3f',v,0)] for v in B[p][3]])
