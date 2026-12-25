# sibord.py <our> <sibling> <texture> <dx,dy,dz>: each of our lists' order by the sibling's numbers
import sys; sys.path.insert(0,'py'); from sib import *
a,b,tex,mv=sys.argv[1:5]; mv=[float(x) for x in mv.split(',')]
G={}
for i,x in enumerate(tris(b,tex)):
	r,k=key(x[4]); G.setdefault((k,tuple(round((x[4][r][c]+mv[c])/2) for c in range(3))),[]).append((i,r,x[1],x[2]))
L=collections.OrderedDict()
for x in tris(a,tex):
	r,k=key(x[4]); p=[round(x[4][r][c]/2) for c in range(3)]; g=None
	for d in((0,0,0),(1,0,0),(-1,0,0),(0,1,0),(0,-1,0),(0,0,1),(0,0,-1)):
		g=G.get((k,tuple(p[c]+d[c] for c in range(3))))
		if g: break
	L.setdefault((x[1],x[2]),[]).append((g[0][0],(r-g[0][1])%3,g[0][3]) if g else None)
for k,l in L.items():
	h=[x for x in l if x]
	up=sum(p[0]<q[0] for p,q in zip(h,h[1:])); 
	print(k,len(l),'found',len(h),'rising',up,'of',max(0,len(h)-1),'corner same',sum(x[1]==0 for x in h),'sib mats',dict(collections.Counter(x[2] for x in h)), [x[0] if x else '-' for x in l[:14]])
