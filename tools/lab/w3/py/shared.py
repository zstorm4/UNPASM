# shared.py <whole .wld> <reference .wld> <x,y,z> <radius>: the triangles near a place in both sources: kind, number, corners
import sys,struct,math; sys.path.insert(0,'D:/unpasm-source/Output/meshwork/w5/py'); import wldsrc
c=tuple(map(float,sys.argv[3].split(','))); r=float(sys.argv[4]); K={}
for w,f in enumerate(sys.argv[1:3]):
	n=0
	for si,s in enumerate(wldsrc.load(f)):
		if s.name=='kinds': continue
		for k,t in enumerate(s.mats):
			for z in range(t.num//3):
				n+=1; P=[struct.unpack('<3f',s.pos[i]) for i in s.ix[t.first+3*z:t.first+3*z+3]]; m=[sum(p[q] for p in P)/3 for q in range(3)]
				if math.dist(m,c)<r: K.setdefault(frozenset(tuple(round(x,1) for x in p) for p in P),[[],[]])[w].append(((s.name,k,t.raw[8:24].split(b'\0')[0].decode(),z),n,[round(x,2) for x in m]))
for q,(a,b) in sorted(K.items(),key=lambda e:(e[1][1] or [(0,1e9)])[0][1]): print('ref',[x[0]+(x[1],) for x in b],'| ours',[x[0] for x in a],(a or b)[0][2])
