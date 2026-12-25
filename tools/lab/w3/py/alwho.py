# alwho.py <whole> <vd lines>: whose corners the vertices with another alpha were cut between
import sys,re,struct,math,collections; sys.path.insert(0,'D:/unpasm-source/Output/meshwork/w5/py'); import wldsrc
s=wldsrc.load(sys.argv[1])[0]; R={}; O={}
for l in open(sys.argv[2]):
	m=re.match(r'(\w+) \d+ VB \d+ a(\d+) .*?(Norm=.*)',l); (R if m[1]=='retail' else O).setdefault(m[3],[]).append(int(m[2]))
D=[(k,R[k],O[k]) for k in R if k in O and sorted(R[k])!=sorted(O[k])]; print(len(D),'vertices with another alpha'); C=collections.Counter()
for k,r,o in D:
	p=tuple(map(float,re.search(r'Pos=\(([^)]*)\)',k)[1].split(','))); hit=None
	for kk,t in enumerate(s.mats):
		for z in range(t.num//3):
			ix=s.ix[t.first+3*z:t.first+3*z+3]; P=[struct.unpack('<3f',s.pos[i]) for i in ix]
			for e in range(3):
				a,b=P[e],P[(e+1)%3]; d=[b[c]-a[c] for c in range(3)]; L=sum(x*x for x in d) or 1; w=[p[c]-a[c] for c in range(3)]; u=sum(x*y for x,y in zip(w,d))/L
				if .0005<u<.9995 and math.dist(p,[a[c]+u*d[c] for c in range(3)])<.02:
					C[(kk,t.raw[8:24].split(b'\0')[0].decode(),r[0],o[0],tuple(sorted(round(s.rgba[ix[x]][3]*255,2) for x in (e,(e+1)%3))))]+=1; hit=1
	if not hit: C[('?',r[0],o[0],p)]+=1
for c,n in C.most_common(60): print(c,n)
