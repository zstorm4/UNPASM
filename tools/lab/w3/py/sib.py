# sib.py <our .wld> <sibling .wld> <texture>: triangles of a texture found again in the sibling (moved), and how their orders go together
import sys,collections
sys.path.insert(0,'D:/unpasm-source/Output/meshwork/w5/py')
import wldsrc,struct
def tris(p,tex=None):
	n=0
	for si,s in enumerate(wldsrc.load(p)):
		P=[struct.unpack('<3f',x) for x in s.pos]
		for mi,t in enumerate(s.mats):
			tx=t.raw[8:24].split(b'\0')[0].lower().decode('latin1')
			for q in range(t.first,t.first+t.num,3):
				if tex is None or tx==tex: yield tx,si,mi,(q-t.first)//3,[P[i] for i in s.ix[q:q+3]],[struct.unpack('<2f',s.uv[i][:8]) for i in s.ix[q:q+3]]
def key(T):
	b=min(range(3),key=lambda r:[round(T[r][k]-T[(r+1)%3][k],0) for k in range(3)])
	return b,tuple(round(T[(b+c)%3][k]-T[b][k],0)+0. for c in(1,2) for k in range(3))
if __name__=='__main__':
	a,b,tex=sys.argv[1:4]
	G=collections.defaultdict(list)
	for i,x in enumerate(tris(b,tex)): k=key(x[4]); G[k[1]].append((i,k[0],x))
	V=collections.Counter(); A=list(tris(a,tex))
	for x in A:
		r,k=key(x[4])
		for g in G.get(k,[]): V[tuple(round(x[4][r][c]-g[2][4][g[1]][c]) for c in range(3))]+=1
	print(a[-16:],tex,len(A),'triangles; sibling',sum(map(len,G.values())),'; moves',V.most_common(4))
