# spotdiff.py <ours whole> <reference pieces> <place r>... : every pair of the same kind near a place whose order differs, and every triangle whose first corner differs, against the reference
import sys,struct,math; sys.path.insert(0,'D:/unpasm-source/Output/meshwork/w5/py'); import wldsrc
def L(s,t): return [[struct.unpack('<3f',s.pos[i]) for i in s.ix[t.first+3*z:t.first+3*z+3]] for z in range(t.num//3)]
s=wldsrc.load(sys.argv[1])[0]; key=lambda P:frozenset(tuple(round(x,1) for x in p) for p in P); R={}; n=0
for q in wldsrc.load(sys.argv[2]):
	if q.name=='kinds': continue
	for m in q.mats:
		for P in L(q,m): R.setdefault(key(P),(n,P)); n+=1
for a in sys.argv[3:]:
	c,r=a.split(':'); c=tuple(map(float,c.split(','))); r=float(r); print('==',a)
	for k,t in enumerate(s.mats):
		N=[]
		for z,P in enumerate(L(s,t)):
			m=[sum(p[q] for p in P)/3 for q in range(3)]
			if math.dist(m,c)<r: N.append((z,P,R.get(key(P))))
		if not N: continue
		tu=[(z,next((i for i in range(3) if math.dist(P[0],g[1][i])<.1),None)) for z,P,g in N if g]; fl=[(a_[0],b_[0]) for i,a_ in enumerate(N) for b_ in N[i+1:] if a_[2] and b_[2] and a_[2][0]>b_[2][0]]
		print(' kind',k,t.raw[8:24].split(b'\0')[0].decode(),len(N),'cut here',[z for z,P,g in N if not g],'turned',[x for x in tu if x[1]],'other order',fl)
