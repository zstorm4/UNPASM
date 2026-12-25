# refrows.py <ours whole> <kind> <reference pieces> : rows (ours' numbers in the reference's order, volume by volume) for walkjoin -chain
import sys,struct; sys.path.insert(0,'D:/unpasm-source/Output/meshwork/w5/py'); import wldsrc
def L(s,t): return [[struct.unpack('<3f',s.pos[i]) for i in s.ix[t.first+3*z:t.first+3*z+3]] for z in range(t.num//3)]
s=wldsrc.load(sys.argv[1])[0]; k=int(sys.argv[2]); t=s.mats[k]; key=lambda P:frozenset(tuple(round(x,1) for x in p) for p in P); A={}
for z,P in enumerate(L(s,t)): A.setdefault(key(P),[]).append(z)
nm=t.raw[8:24].split(b'\0')[0]
for q in wldsrc.load(sys.argv[3]):
	if q.name=='kinds': continue
	for m in q.mats:
		if m.raw[8:24].split(b'\0')[0]!=nm: continue
		r=[A[key(P)][0] for P in L(q,m) if len(A.get(key(P),()))==1]
		if len(r)>1: print(' '.join(map(str,dict.fromkeys(r))))
