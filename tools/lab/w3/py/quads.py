# quads.py <folder> <world> <kind>: quads as the art writes them, (a b c)(c d a) one after the other: how many of a kind's stand so, and which do not
import sys,struct,collections; sys.path.insert(0,'D:/unpasm-source/Output/meshwork/w5/py'); import wldsrc
d,w,k=sys.argv[1:4]; s=wldsrc.load(d+'/'+w+'.wld')[0]; t=s.mats[int(k)]; N=t.num//3; T=[]
for z in range(N): T.append([tuple(round(c,2) for c in struct.unpack('<3f',s.pos[i])) for i in s.ix[t.first+3*z:t.first+3*z+3]])
E=collections.defaultdict(list)
for z,P in enumerate(T): E[(P[2],P[0])].append(z)
nx={}
for z,P in enumerate(T):
	# partner (c d a): begins at c, ends at a
	c=[y for y in range(N) if y!=z and T[y][0]==P[2] and T[y][2]==P[0]]
	if len(c)==1: nx[z]=c[0]
ad=[z for z in nx if nx[z]==z+1]; no=[(z,nx[z]) for z in nx if nx[z]!=z+1]
print('of',N,'pairs',len(nx),'one after the other',len(ad)); print('not',no[:60])
